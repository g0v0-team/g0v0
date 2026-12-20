// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Rooms;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard;
using osu.Game.Overlays.InterfaceStyle;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Rulesets;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// The glass-styled main menu (main lobby and the "start playing" panel).
    /// Only screens which have been adapted for the glass interface use this layout;
    /// all navigation still goes through the same screens as the classic menu.
    /// </summary>
    public partial class GlassMainMenu : CompositeDrawable
    {
        private const float top_panel_height = 88;
        private const float user_panel_width = 510;
        private const float top_right_panel_width = 430;
        private const float ticker_height = 34;
        private const float ticker_width = 440;

        public Action? OnSolo { get; set; }
        public Action? OnMultiplayer { get; set; }
        public Action? OnPlaylists { get; set; }
        public Action? OnRankedPlay { get; set; }
        public Action<Room>? OnDailyChallenge { get; set; }
        public Action? OnSettings { get; set; }
        public Action? OnBeatmapListing { get; set; }
        public Action? OnExit { get; set; }
        public Action? OnLogin { get; set; }
        public Action<bool>? OnHubVisibilityChanged { get; set; }

        private InterfaceStyleManager interfaceStyles = null!;
        private IBindable<GlassAccent> liveAccent = null!;
        private GlassAccentColours accentColours;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private LocalUserStatisticsProvider statisticsProvider { get; set; } = null!;

        [Resolved]
        private MusicController musicController { get; set; } = null!;

        [Resolved]
        private IBindable<WorkingBeatmap> beatmap { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private MetadataClient metadataClient { get; set; } = null!;

        [Resolved]
        private INotificationOverlay notifications { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private BeatmapListingOverlay? beatmapListing { get; set; }

        [Resolved(canBeNull: true)]
        private ChatOverlay? chatOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private DashboardOverlay? dashboardOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private NewsOverlay? newsOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private UserProfileOverlay? userProfileOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private NowPlayingOverlay? nowPlayingOverlay { get; set; }

        private Container hubLayer = null!;
        private Container hubGrid = null!;

        private UpdateableAvatar userAvatar = null!;
        private CoverBackground userCover = null!;
        private GlassMarquee usernameText = null!;
        private OsuSpriteText rankValueText = null!;
        private OsuSpriteText ppText = null!;
        private OsuSpriteText levelText = null!;
        private Box levelProgressFill = null!;

        private OsuSpriteText clockTimeText = null!;
        private GlassMarquee clockDateText = null!;
        private int lastClockSecond = -1;

        private MarqueeContainer tickerTitleText = null!;
        private OsuSpriteText tickerTimeText = null!;
        private Box tickerProgressFill = null!;
        private Box tickerPreviewMarker = null!;
        private GlassIconButton tickerLoopButton = null!;
        private GlassIconButton tickerPauseButton = null!;
        private int lastTickerSecond = -1;

        private GlassIconButton notificationButton = null!;
        private OsuSpriteText accentCycleText = null!;
        private GlassBlockButton playButton = null!;
        private GlassNewsRail newsRail = null!;
        private Container chromeActions = null!;
        private Drawable previousArrow = null!;
        private Drawable nextArrow = null!;
        private GlassHubCard[] hubCards = null!;
        private int focusedCard = -1;
        private bool returnToHub;
        private GetNewsRequest? newsRequest;
        private GetRoomRequest? dailyRequest;

        private GlassHubCard dailyChallengeCard = null!;

        private Room? dailyChallengeRoom;

        private bool hubOpen;

        public GlassMainMenu()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load(InterfaceStyleManager interfaceStyles)
        {
            this.interfaceStyles = interfaceStyles;
            accentColours = GlassTheme.GetAccent(interfaceStyles.Accent.Value);

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new GlassBackgroundWash(),
                    buildHubLayer(),
                    buildChromeLayer(),
                },
            };

            api.LocalUser.BindValueChanged(_ => refreshUser(), true);
            ruleset.BindValueChanged(_ => refreshUser());
            statisticsProvider.StatisticsUpdated += onStatisticsUpdated;

            beatmap.BindValueChanged(e => updateTrackMetadata(e.NewValue), true);
            metadataClient.DailyChallengeInfo.BindValueChanged(onDailyChallengeInfoChanged, true);

            notifications.UnreadCount.BindValueChanged(e => notificationButton.SetNotificationDot(e.NewValue > 0), true);
            liveAccent = interfaceStyles.Accent.GetBoundCopy();
            liveAccent.BindValueChanged(e => updateAccent(e.NewValue), true);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            refreshUser();
            updateClock(true);

            if (newsOverlay != null)
            {
                newsRequest = new GetNewsRequest();
                newsRequest.Success += response => Schedule(() => newsRail.SetPosts(response.NewsPosts.Take(3).ToArray()));
                api.Queue(newsRequest);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (isDisposing)
            {
                newsRequest?.Cancel();
                dailyRequest?.Cancel();
                statisticsProvider.StatisticsUpdated -= onStatisticsUpdated;
            }
        }

        private void onStatisticsUpdated(UserStatisticsUpdate update) => refreshUser();

        private Container buildChromeLayer()
        {
            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    buildUserPanel(),
                    buildTicker(),
                    buildTopRightPanel(),
                    chromeActions = buildChromeActionButtons(),
                    previousArrow = buildEdgeArrow(false),
                    nextArrow = buildEdgeArrow(true),
                    buildNewsRail(),
                    buildPlayButton(),
                },
            };
        }

        private Drawable buildUserPanel()
        {
            var panel = new GlassPanel
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(-24, -12),
                Size = new Vector2(user_panel_width, top_panel_height),
                PanelRadius = GlassMetrics.RADIUS_LARGE,
                ContentPadding = new MarginPadding(0),
                ShowShadow = true,
                Shear = GlassTheme.PANEL_SHEAR,
            };

            panel.Content.Shear = GlassTheme.SHEAR;
            panel.Content.Add(new OsuClickableContainer
            {
                RelativeSizeAxes = Axes.Both,
                Action = onUserAreaClicked,
                Children = new Drawable[]
                {
                    userCover = new CoverBackground { RelativeSizeAxes = Axes.Both, Alpha = 0.18f },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(44, 4),
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 1),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = UserInterfaceStrings.GlassPlayerRank,
                                Font = GlassTheme.Font(11, FontWeight.Bold),
                                Colour = GlassTheme.INK_MUTED,
                                Shadow = false,
                            },
                            rankValueText = new OsuSpriteText
                            {
                                Font = GlassTheme.Font(22, FontWeight.Bold),
                                Colour = accentColours.Dark,
                                Shadow = false,
                                Text = @"—",
                            },
                        },
                    },
                    new Container
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Position = new Vector2(148, 6),
                        Size = new Vector2(80, 76),
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4Extensions.FromHex(@"E4F1FA"),
                            },
                            userAvatar = new UpdateableAvatar(api.LocalUser.Value, isInteractive: false, showGuestOnNull: true)
                            {
                                RelativeSizeAxes = Axes.Both,
                            },
                        },
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Position = new Vector2(246, 12),
                        Width = 218,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 4),
                        Children = new Drawable[]
                        {
                            usernameText = new GlassMarquee
                            {
                                TextSize = 18,
                            },
                            new FillFlowContainer
                            {
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(14, 0),
                                Children = new Drawable[]
                                {
                                    ppText = new OsuSpriteText
                                    {
                                        Font = GlassTheme.Font(14, FontWeight.Medium),
                                        Colour = GlassTheme.INK_MUTED,
                                        Shadow = false,
                                    },
                                    levelText = new OsuSpriteText
                                    {
                                        Font = GlassTheme.Font(14, FontWeight.Medium),
                                        Colour = GlassTheme.INK_MUTED,
                                        Shadow = false,
                                    },
                                },
                            },
                            new Container
                            {
                                Size = new Vector2(210, 3),
                                Anchor = Anchor.TopLeft,
                                Origin = Anchor.TopLeft,
                                Children = new Drawable[]
                                {
                                    new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = GlassTheme.INK.Opacity(0.14f),
                                    },
                                    levelProgressFill = new Box
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Height = 3,
                                        Width = 0,
                                        Colour = GlassTheme.WARNING,
                                    },
                                },
                            },
                        },
                    },
                },
            });

            return panel;
        }

        private Drawable buildTicker()
        {
            var panel = new GlassPanel
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(-24, 80),
                Size = new Vector2(ticker_width, ticker_height),
                PanelRadius = GlassMetrics.RADIUS_SMALL,
                ContentPadding = new MarginPadding(0),
                ShowShadow = true,
                Shear = GlassTheme.PANEL_SHEAR,
            };

            panel.Content.Shear = GlassTheme.SHEAR;
            panel.Content.Add(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 46, Right = 10, Top = 4, Bottom = 4 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 16),
                            new Dimension(),
                            new Dimension(GridSizeMode.Absolute, 92),
                            new Dimension(GridSizeMode.Absolute, 30),
                            new Dimension(GridSizeMode.Absolute, 30),
                        },
                        RowDimensions = new[]
                        {
                            new Dimension(),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Child = new SpriteIcon
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Size = new Vector2(14),
                                        Icon = FontAwesome.Solid.Music,
                                        Colour = accentColours.Dark,
                                    },
                                },
                                 new Container
                                 {
                                     RelativeSizeAxes = Axes.Both,
                                     Masking = true,
                                     Padding = new MarginPadding { Horizontal = 8 },
                                     Child = tickerTitleText = new MarqueeContainer
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        RelativeSizeAxes = Axes.X,
                                         CreateContent = () => new OsuSpriteText(),
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Horizontal = 8 },
                                    Child = tickerTimeText = new OsuSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                         Font = GlassTheme.NumericFont(12),
                                        Colour = GlassTheme.INK_MUTED,
                                        Shadow = false,
                                        Text = string.Empty,
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                     Child = tickerLoopButton = new GlassIconButton
                                    {
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                        Size = new Vector2(30, 26),
                                        TooltipText = UserInterfaceStrings.GlassMenuLoop,
                                        Action = toggleTrackLoop,
                                         Icon = FontAwesome.Solid.Redo,
                                         IconSize = 15,
                                         ButtonRadius = 4,
                                         IconColour = GlassTheme.INK_SECONDARY,
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                     Child = tickerPauseButton = new GlassIconButton
                                    {
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                        Size = new Vector2(30, 26),
                                        TooltipText = UserInterfaceStrings.GlassMenuPause,
                                        Action = toggleTrackPause,
                                         Icon = FontAwesome.Solid.Pause,
                                         IconSize = 14,
                                         ButtonRadius = 4,
                                    },
                                },
                            },
                        },
                    },
                    new Container
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 2,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = GlassTheme.INK.Opacity(0.12f),
                        },
                    },
                    tickerProgressFill = new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 2,
                        Width = 0,
                        Colour = accentColours.Dark,
                    },
                    tickerPreviewMarker = new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativePositionAxes = Axes.X,
                        Width = 2,
                        Height = 7,
                        Alpha = 0,
                        Colour = GlassTheme.CYAN,
                    },
                },
            });

            return panel;
        }

        private Drawable buildTopRightPanel()
        {
            var panel = new GlassPanel
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Position = new Vector2(0, -12),
                Size = new Vector2(top_right_panel_width, top_panel_height),
                PanelRadius = GlassMetrics.RADIUS_LARGE,
                ContentPadding = new MarginPadding(0),
                ShowShadow = true,
                SurfaceColour = ColourInfo.GradientHorizontal(GlassTheme.SURFACE_BOTTOM, GlassTheme.SURFACE_TOP),
                Shear = GlassTheme.PANEL_SHEAR,
            };

            var clockContainer = new Container
            {
                Size = new Vector2(96, 42),
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Children = new Drawable[]
                {
                    clockTimeText = new OsuSpriteText
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Font = GlassTheme.NumericFont(20, FontWeight.Bold),
                        Colour = GlassTheme.INK,
                        Shadow = false,
                        Text = string.Empty,
                    },
                    clockDateText = new GlassMarquee
                    {
                        Anchor = Anchor.BottomRight,
                        Origin = Anchor.BottomRight,
                        TextSize = 11,
                        Weight = FontWeight.SemiBold,
                        TextColour = GlassTheme.INK_FAINT,
                        NonOverflowingContentAnchor = Anchor.TopRight,
                        Text = string.Empty,
                    },
                },
            };

            notificationButton = new GlassIconButton
            {
                Icon = FontAwesome.Solid.Bell,
                Size = new Vector2(44),
                IconSize = 20,
                TooltipText = UserInterfaceStrings.GlassMenuNotifications,
                Action = toggleNotifications,
            };

            panel.Content.Shear = GlassTheme.SHEAR;
            panel.Content.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = 24, Right = 16, Top = 10, Bottom = 8 },
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, 100),
                    new Dimension(GridSizeMode.Absolute, 11),
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(GridSizeMode.Absolute, 11),
                    new Dimension(GridSizeMode.Absolute, 44),
                },
                RowDimensions = new[]
                {
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Right = 10 },
                            Child = clockContainer,
                        },
                        wrapCentred(createDivider()),
                        wrapCentred(new GlassIconButton
                        {
                            Icon = FontAwesome.Solid.UserFriends,
                            Size = new Vector2(44),
                            IconSize = 20,
                            TooltipText = UserInterfaceStrings.GlassMenuFriends,
                            Action = showFriends,
                        }),
                        wrapCentred(new GlassIconButton
                        {
                            Icon = OsuIcon.Chat,
                            Size = new Vector2(44),
                            IconSize = 20,
                            TooltipText = UserInterfaceStrings.GlassMenuChat,
                            Action = toggleChat,
                        }),
                        wrapCentred(notificationButton),
                        wrapCentred(new GlassIconButton
                        {
                            Icon = FontAwesome.Solid.CloudDownloadAlt,
                            TooltipText = beatmapListing?.Title ?? string.Empty,
                            Action = () => OnBeatmapListing?.Invoke(),
                        }),
                        wrapCentred(new GlassIconButton
                        {
                            Icon = FontAwesome.Solid.Cog,
                            Size = new Vector2(44),
                            IconSize = 20,
                            TooltipText = UserInterfaceStrings.GlassMenuSettings,
                            Action = () => OnSettings?.Invoke(),
                        }),
                        wrapCentred(createDivider()),
                        wrapCentred(new GlassIconButton
                        {
                            Icon = FontAwesome.Solid.SignOutAlt,
                            Size = new Vector2(44),
                            IconSize = 20,
                            IconColour = GlassTheme.INK_MUTED,
                            HoverIconColour = GlassTheme.DANGER_LIGHT,
                            TooltipText = UserInterfaceStrings.GlassMenuExit,
                            Action = () => OnExit?.Invoke(),
                        }),
                    },
                },
            });

            return panel;
        }

        private static Drawable wrapCentred(Drawable drawable)
        {
            drawable.Anchor = Anchor.Centre;
            drawable.Origin = Anchor.Centre;

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Child = drawable,
            };
        }

        private static Drawable createDivider() => new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(1, 26),
            Margin = new MarginPadding { Horizontal = 5 },
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = GlassTheme.INK.Opacity(0.16f),
            },
        };

        private Container buildChromeActionButtons()
        {
            var container = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new GlassChromeButton
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Position = new Vector2(-104, 86),
                        Icon = FontAwesome.Solid.Expand,
                        TooltipText = UserInterfaceStrings.GlassMenuFullscreen,
                        Action = () => host.Window?.CycleMode(),
                    },
                    new GlassChromeButton
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Position = new Vector2(-36, 86),
                        Icon = OsuIcon.ArrowCycle,
                        TooltipText = UserInterfaceStrings.GlassMenuAccentCycle,
                        Action = cycleAccent,
                        OverlayText = accentCycleText = new OsuSpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Font = GlassTheme.Font(10, FontWeight.Bold),
                            Colour = GlassTheme.INK,
                            Shadow = false,
                        },
                    },
                },
            };

            return container;
        }

        private Drawable buildEdgeArrow(bool right)
        {
            return new GlassEdgeArrow
            {
                Anchor = right ? Anchor.TopRight : Anchor.TopLeft,
                Origin = right ? Anchor.TopRight : Anchor.TopLeft,
                Position = right ? new Vector2(-16, 312) : new Vector2(16, 312),
                Icon = right ? FontAwesome.Solid.ChevronRight : FontAwesome.Solid.ChevronLeft,
                TooltipText = right ? UserInterfaceStrings.GlassMenuNextBackground : UserInterfaceStrings.GlassMenuPreviousBackground,
                Action = () =>
                {
                    if (right)
                        musicController.NextTrack();
                    else
                        musicController.PreviousTrack();
                },
            };
        }

        private Drawable buildNewsRail()
        {
            return newsRail = new GlassNewsRail
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Position = new Vector2(24, -132),
                OpenPost = post =>
                {
                    if (post != null)
                        newsOverlay?.ShowArticle(post.Slug);
                    else
                        newsOverlay?.ShowFrontPage();
                },
            };
        }

        private Drawable buildPlayButton()
        {
            return playButton = new GlassBlockButton(UserInterfaceStrings.GlassMenuStart)
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Position = new Vector2(-44, -18),
                Action = toggleHub,
            };
        }

        private Container buildHubLayer()
        {
            GlassHubCard soloCard = new GlassHubCard(UserInterfaceStrings.GlassHubSolo, GlassAccent.Blue, 32)
            {
                Icon = FontAwesome.Solid.Play,
                Position = new Vector2(0, 0),
                Size = new Vector2(578, 271),
                TextPadding = new MarginPadding { Left = 28, Top = 22 },
                Action = () => navigateFromHub(OnSolo),
            };

            GlassHubCard multiplayerCard = new GlassHubCard(UserInterfaceStrings.GlassHubMultiplayer, GlassAccent.Purple, 32)
            {
                Icon = FontAwesome.Solid.UserFriends,
                Position = new Vector2(590, 0),
                Size = new Vector2(410, 271),
                TextPadding = new MarginPadding { Left = 28, Top = 22 },
                Action = () => navigateFromHub(OnMultiplayer),
            };

            GlassHubCard playlistsCard = new GlassHubCard(UserInterfaceStrings.GlassHubPlaylists, GlassAccent.Amber, 21)
            {
                Position = new Vector2(0, 283),
                Size = new Vector2(325, 80),
                TextPadding = new MarginPadding { Left = 22, Top = 16 },
                Icon = FontAwesome.Solid.List,
                Action = () => navigateFromHub(OnPlaylists),
            };

            GlassHubCard rankedCard = new GlassHubCard(UserInterfaceStrings.GlassHubRanked, GlassAccent.Pink, 21)
            {
                Icon = FontAwesome.Solid.Trophy,
                Position = new Vector2(0, 376),
                Size = new Vector2(325, 80),
                TextPadding = new MarginPadding { Left = 22, Top = 16 },
                Action = () => navigateFromHub(OnRankedPlay),
            };

            dailyChallengeCard = new GlassHubCard(UserInterfaceStrings.GlassHubDailyChallenge, GlassAccent.Green, 24)
            {
                Position = new Vector2(337, 283),
                Size = new Vector2(663, 173),
                TextPadding = new MarginPadding { Left = 24, Top = 18 },
                BadgeText = UserInterfaceStrings.GlassHubDailyUnfinished,
                BadgeVisible = false,
                Icon = FontAwesome.Solid.Calendar,
                Enabled = { Value = false },
                Action = () =>
                {
                    if (dailyChallengeRoom != null)
                        navigateFromHub(() => OnDailyChallenge?.Invoke(dailyChallengeRoom));
                },
            };

            hubGrid = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(1000, 456),
                Alpha = 0,
                Children = hubCards = new[]
                {
                    soloCard,
                    multiplayerCard,
                    playlistsCard,
                    rankedCard,
                    dailyChallengeCard,
                },
            };

            hubLayer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
                Children = new Drawable[]
                {
                    new OsuClickableContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Action = () => setHubOpen(false),
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4Extensions.FromHex(@"EBF4FC").Opacity(0.45f),
                        },
                    },
                    hubGrid,
                },
            };

            return hubLayer;
        }

        private void navigateFromHub(Action? action)
        {
            if (action == null)
                return;

            returnToHub = true;
            setHubOpen(false);
            action.Invoke();
        }

        private void toggleHub()
        {
            setHubOpen(!hubOpen);
        }

        private void setHubOpen(bool open, bool instant = false)
        {
            if (hubOpen == open)
                return;

            hubOpen = open;
            OnHubVisibilityChanged?.Invoke(open);
            hubLayer.ClearTransforms();
            hubGrid.ClearTransforms();
            setFocusedCard(-1);

            if (open)
            {
                hubLayer.Show();
                hubLayer.FadeIn(instant ? 0 : 250, Easing.OutSine);
                if (hubGrid.Alpha == 0 || instant)
                    hubGrid.MoveToX(instant ? 0 : 80);
                hubGrid.MoveToX(0, instant ? 0 : 350, Easing.OutQuint).FadeIn(instant ? 0 : 350, Easing.OutQuint);
            }
            else
            {
                hubLayer.FadeOut(instant ? 0 : 200, Easing.OutQuint);
                hubGrid.MoveToX(80, instant ? 0 : 200, Easing.InSine).FadeOut(instant ? 0 : 200);
            }

            float chromeAlpha = open ? 0 : 1;
            double duration = instant ? 0 : 200;
            playButton.FadeTo(chromeAlpha, duration).ScaleTo(open ? 0.92f : 1, duration, Easing.OutQuint);
            newsRail.FadeTo(chromeAlpha, duration).MoveToX(open ? 64 : 24, duration, Easing.OutQuint);
            chromeActions.FadeTo(chromeAlpha, duration).MoveToY(open ? -6 : 0, duration, Easing.OutQuint);
            previousArrow.FadeTo(chromeAlpha, duration);
            nextArrow.FadeTo(chromeAlpha, duration);
            playButton.Enabled.Value = !open;
            newsRail.Enabled.Value = !open;
            foreach (var button in chromeActions.Children.OfType<GlassChromeButton>())
                button.Enabled.Value = !open;
            ((GlassEdgeArrow)previousArrow).Enabled.Value = ((GlassEdgeArrow)nextArrow).Enabled.Value = !open;
        }

        /// <summary>
        /// Toggles the "start playing" panel.
        /// </summary>
        public void ToggleHub() => toggleHub();

        public bool HubOpen => hubOpen;

        /// <summary>
        /// Returns the menu to the lobby view, e.g. after returning from another screen.
        /// </summary>
        public void RestoreAfterNavigation()
        {
            setHubOpen(returnToHub, true);
            returnToHub = false;
        }

        public bool CloseHub()
        {
            if (!hubOpen)
                return false;

            setHubOpen(false);
            return true;
        }

        public void MoveHubFocus(int direction)
        {
            int index = focusedCard < 0 && direction < 0 ? 0 : focusedCard;
            do
                index = (index + direction + hubCards.Length) % hubCards.Length;
            while (!hubCards[index].Enabled.Value);

            setFocusedCard(index);
        }

        public void ActivateSelection()
        {
            if (!hubOpen)
                playButton.TriggerClickWithSound();
            else if (focusedCard >= 0 && hubCards[focusedCard].Enabled.Value)
                hubCards[focusedCard].TriggerClickWithSound();
            else
                MoveHubFocus(1);
        }

        private void setFocusedCard(int index)
        {
            if (focusedCard >= 0)
                hubCards[focusedCard].SetKeyboardFocus(false);
            focusedCard = index;
            if (focusedCard >= 0)
                hubCards[focusedCard].SetKeyboardFocus(true);
        }

        private void onUserAreaClicked()
        {
            if (api.IsLoggedIn && api.LocalUser.Value != null)
                userProfileOverlay?.ShowUser(api.LocalUser.Value);
            else
                OnLogin?.Invoke();
        }

        private void refreshUser()
        {
            if (userAvatar == null || usernameText == null)
                return;

            bool loggedIn = api.IsLoggedIn && api.LocalUser.Value != null;
            userAvatar.User = loggedIn ? api.LocalUser.Value : null;
            userCover.Model = userAvatar.User;

            if (!loggedIn)
            {
                usernameText.Text = UserInterfaceStrings.GlassPlayerGuest;
                rankValueText.Text = @"—";
                ppText.Hide();
                levelText.Hide();
                levelProgressFill.Width = 0;
                return;
            }

            UserStatistics? stats = ruleset.Value != null ? statisticsProvider.GetStatisticsFor(ruleset.Value) : null;

            usernameText.Text = api.LocalUser.Value!.Username;
            rankValueText.Text = stats?.GlobalRank is int rank ? $@"#{rank:N0}" : @"—";

            if (stats != null)
            {
                ppText.Text = UserInterfaceStrings.GlassPlayerPP(stats.PP ?? 0);
                levelText.Text = UserInterfaceStrings.GlassPlayerLevel(stats.Level.Current);
                ppText.Show();
                levelText.Show();
                levelProgressFill.Width = Math.Clamp(stats.Level.Progress / 100f, 0f, 1f);
            }
            else
            {
                ppText.Hide();
                levelText.Hide();
                levelProgressFill.Width = 0;
            }
        }

        private void updateTrackMetadata(WorkingBeatmap? workingBeatmap)
        {
            if (tickerTitleText == null)
                return;

            var metadata = workingBeatmap?.Metadata;

            if (metadata == null)
            {
                tickerTitleText.CreateContent = () => new OsuSpriteText();
                return;
            }

            string title = string.IsNullOrEmpty(metadata.TitleUnicode) ? metadata.Title : metadata.TitleUnicode;
            string artist = string.IsNullOrEmpty(metadata.ArtistUnicode) ? metadata.Artist : metadata.ArtistUnicode;
            tickerTitleText.CreateContent = () => new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
                Children = new Drawable[]
                {
                    new OsuSpriteText { Text = title, Font = GlassTheme.Font(14, FontWeight.Bold), Colour = GlassTheme.INK, Shadow = false },
                    new OsuSpriteText { Text = $@"· {artist}", Font = GlassTheme.Font(13), Colour = GlassTheme.INK_FAINT, Shadow = false },
                },
            };
            hubCards[0].SetArtwork(workingBeatmap?.BeatmapInfo);
            lastTickerSecond = -1;
        }

        private void toggleTrackLoop()
        {
            var track = musicController.CurrentTrack;
            track.Looping = !track.Looping;
        }

        private void toggleTrackPause()
        {
            musicController.TogglePause();
        }

        private void toggleNotifications()
        {
            if (notifications is NotificationOverlay overlay)
                overlay.ToggleVisibility();
        }

        private void toggleChat()
        {
            chatOverlay?.ToggleVisibility();
        }

        private void showFriends()
        {
            if (dashboardOverlay == null)
                return;

            dashboardOverlay.Header.Current.Value = DashboardOverlayTabs.Friends;
            dashboardOverlay.ToggleVisibility();
        }

        private void cycleAccent() => interfaceStyles.CycleAccent();

        private void updateAccent(GlassAccent accent)
        {
            accentColours = GlassTheme.GetAccent(accent);
            accentCycleText.Text = $@"{(int)accent + 1}/5";
            rankValueText.Colour = accentColours.Dark;
            tickerProgressFill.Colour = accentColours.Dark;
            playButton.SetAccent(accent);
            newsRail.SetAccent(accent);
        }

        private void onDailyChallengeInfoChanged(ValueChangedEvent<DailyChallengeInfo?> e)
        {
            if (dailyChallengeCard == null)
                return;

            dailyRequest?.Cancel();
            dailyChallengeRoom = null;
            dailyChallengeCard.Enabled.Value = false;
            dailyChallengeCard.SetBadgeVisible(false);
            dailyChallengeCard.SetArtwork(null);

            if (e.NewValue == null)
                return;

            var request = dailyRequest = new GetRoomRequest(e.NewValue.Value.RoomID);
            request.Success += room => Schedule(() =>
            {
                if (dailyRequest != request)
                    return;

                dailyChallengeRoom = room;
                dailyChallengeCard.SetBadgeVisible(api.IsLoggedIn && room.UserScore?.PlaylistItemAttempts?.Any(a => a.Passed) != true);
                dailyChallengeCard.SetArtwork(room.Playlist.FirstOrDefault()?.Beatmap);
                dailyChallengeCard.Enabled.Value = true;
            });
            api.Queue(request);
        }

        private void updateClock(bool force = false)
        {
            if (clockTimeText == null)
                return;

            var now = DateTimeOffset.Now;

            if (!force && now.Second == lastClockSecond)
                return;

            lastClockSecond = now.Second;
            clockTimeText.Text = new LocalisableString(new LocalisedDate(now, DateFormatStyle.Time));
            clockDateText.Text = new LocalisableString(new LocalisedDate(now, DateFormatStyle.LongDate));
        }

        private void updateTrackDisplay()
        {
            if (tickerTimeText == null)
                return;

            var track = musicController.CurrentTrack;
            if (track.IsLoaded && track.Length > 0)
            {
                double current = Math.Clamp(track.CurrentTime, 0, track.Length);
                tickerProgressFill.Width = (float)(current / track.Length);
                double previewTime = beatmap.Value.Metadata.PreviewTime;
                tickerPreviewMarker.Alpha = previewTime >= 0 && previewTime <= track.Length ? 1 : 0;
                tickerPreviewMarker.X = (float)Math.Clamp(previewTime / track.Length, 0, 1);

                int second = (int)(current / 1000);
                int total = (int)(track.Length / 1000);

                if (second != lastTickerSecond)
                {
                    lastTickerSecond = second;
                    tickerTimeText.Text = $@"{formatTime(second)} / {formatTime(total)}";
                }
            }
            else
            {
                tickerProgressFill.Width = 0;
                tickerPreviewMarker.Alpha = 0;

                if (lastTickerSecond != -1)
                {
                    lastTickerSecond = -1;
                    tickerTimeText.Text = string.Empty;
                }
            }

            tickerLoopButton.Active = track.Looping;
            tickerPauseButton.Icon = musicController.IsPlaying ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play;
            tickerPauseButton.TooltipText = musicController.IsPlaying ? UserInterfaceStrings.GlassMenuPause : UserInterfaceStrings.GlassMenuPlay;
        }

        private static string formatTime(int totalSeconds) => $@"{totalSeconds / 60}:{totalSeconds % 60:00}";

        protected override void Update()
        {
            base.Update();

            updateClock();
            updateTrackDisplay();
        }

        private partial class GlassChromeButton : OsuClickableContainer
        {
            public IconUsage Icon { get; set; }

            public Drawable? OverlayText { get; set; }

            private SpriteIcon icon = null!;
            private Box hoverOverlay = null!;
            private Container iconContainer = null!;

            public GlassChromeButton()
            {
                Size = new Vector2(60, 44);
                Shear = GlassTheme.PANEL_SHEAR;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 8,
                        BorderThickness = 1,
                        BorderColour = GlassTheme.BORDER,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Shadow,
                            Radius = 8,
                            Offset = new Vector2(0, 2),
                            Colour = GlassTheme.SHADOW_SOFT,
                        },
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientVertical(GlassTheme.SURFACE_TOP, GlassTheme.SURFACE_MID),
                            },
                            hoverOverlay = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = GlassTheme.HOVER,
                                Alpha = 0,
                            },
                        },
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Shear = GlassTheme.SHEAR,
                        Child = iconContainer = new Container
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            AutoSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                icon = new SpriteIcon
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Size = new Vector2(22),
                                    Icon = Icon,
                                    Colour = GlassTheme.INK,
                                },
                            },
                        },
                    },
                };

                if (OverlayText != null)
                {
                    icon.Size = new Vector2(34);
                    icon.Alpha = 0.22f;
                    iconContainer.Add(OverlayText);
                }
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverOverlay.FadeTo(1, 150, Easing.OutQuint);
                this.ScaleTo(1.04f, 150, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                base.OnHoverLost(e);
                hoverOverlay.FadeTo(0, 150, Easing.OutQuint);
                this.ScaleTo(1, 150, Easing.OutQuint);
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                this.ScaleTo(0.96f, 100, Easing.OutQuint);
                return base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseUpEvent e)
            {
                this.ScaleTo(1, 180, Easing.OutQuint);
                base.OnMouseUp(e);
            }
        }

        private partial class GlassEdgeArrow : OsuClickableContainer
        {
            public IconUsage Icon { get; set; }

            private SpriteIcon icon = null!;

            public GlassEdgeArrow()
            {
                Size = new Vector2(48, 96);
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Child = icon = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(26),
                    Icon = Icon,
                    Colour = Color4.White,
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                icon.ScaleTo(1.15f, 150, Easing.OutQuint);
                icon.FadeColour(GlassTheme.CYAN_LIGHT, 150, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                base.OnHoverLost(e);
                icon.ScaleTo(1, 150, Easing.OutQuint);
                icon.FadeColour(Color4.White, 150, Easing.OutQuint);
            }
        }

        private partial class GlassHubCard : OsuClickableContainer
        {
            public LocalisableString Title { get; }
            public GlassAccent Accent { get; }
            public float TitleSize { get; }

            public MarginPadding TextPadding { get; set; } = new MarginPadding(20);
            public IconUsage Icon { get; init; }
            public LocalisableString BadgeText { get; set; } = string.Empty;
            public bool BadgeVisible { get; set; } = true;

            private Box hoverFlash = null!;
            private Container surface = null!;
            private Container artwork = null!;
            private UpdateableBeatmapBackgroundSprite cover = null!;
            private IBeatmapInfo? artworkBeatmap;
            private bool keyboardFocused;
            private GlassChip? badge;

            public GlassHubCard(LocalisableString title, GlassAccent accent, float titleSize)
            {
                Title = title;
                Accent = accent;
                TitleSize = titleSize;
                Shear = GlassTheme.PANEL_SHEAR;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var colours = GlassTheme.GetAccent(Accent);

                Children = new Drawable[]
                {
                    surface = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 8,
                        BorderThickness = 1,
                        BorderColour = GlassTheme.BORDER,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Shadow,
                            Radius = 12,
                            Offset = new Vector2(0, 4),
                            Colour = GlassTheme.SHADOW,
                        },
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(Color4.White.Opacity(0.94f), Color4Extensions.FromHex(@"E4F1FA").Opacity(0.90f)),
                            },
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(Color4.Transparent, colours.Base.Opacity(0.26f)),
                            },
                            new Box
                            {
                                Anchor = Anchor.BottomCentre,
                                Origin = Anchor.BottomCentre,
                                RelativeSizeAxes = Axes.Both,
                                Height = 0.45f,
                                Colour = ColourInfo.GradientVertical(Color4.Transparent, Color4.White.Opacity(0.22f)),
                            },
                            artwork = new Container
                            {
                                Anchor = Anchor.BottomRight,
                                Origin = Anchor.BottomRight,
                                RelativeSizeAxes = Axes.Both,
                                Size = new Vector2(0.75f, 0.88f),
                                Shear = GlassTheme.SHEAR,
                                Children = new Drawable[]
                                {
                                    new SpriteIcon
                                    {
                                        Icon = Icon,
                                        Anchor = Anchor.BottomRight,
                                        Origin = Anchor.BottomRight,
                                        Size = new Vector2(140, 0.9f),
                                        RelativeSizeAxes = Axes.Y,
                                        FillMode = FillMode.Fit,
                                        Colour = colours.Dark.Opacity(0.22f),
                                    },
                                    cover = new UpdateableBeatmapBackgroundSprite
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Beatmap = { Value = artworkBeatmap },
                                        Colour = ColourInfo.GradientHorizontal(Color4.White.Opacity(0), Color4.White.Opacity(0.68f)),
                                    },
                                },
                            },
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Shear = GlassTheme.SHEAR,
                                Padding = TextPadding,
                                Child = new GlassMarquee
                                {
                                    Anchor = Anchor.TopLeft,
                                    Origin = Anchor.TopLeft,
                                    TextSize = TitleSize,
                                    Text = Title,
                                },
                            },
                            hoverFlash = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                                Blending = BlendingParameters.Additive,
                                Alpha = 0,
                            },
                        },
                    },
                };

                if (!LocalisableString.IsNullOrEmpty(BadgeText))
                {
                    Add(badge = new GlassChip
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(14, 0),
                        Text = BadgeText,
                        Style = GlassChipStyle.Danger,
                        Alpha = BadgeVisible ? 1 : 0,
                    });
                }
            }

            public void SetBadgeVisible(bool visible)
            {
                BadgeVisible = visible;

                if (badge != null)
                    badge.FadeTo(visible ? 1 : 0, 150, Easing.OutQuint);
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                Enabled.BindValueChanged(e => this.FadeTo(e.NewValue ? 1 : 0.5f, 200, Easing.OutQuint), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateFeedback();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                base.OnHoverLost(e);
                updateFeedback();
            }

            public void SetArtwork(IBeatmapInfo? value)
            {
                artworkBeatmap = value;
                if (cover != null)
                    cover.Beatmap.Value = value;
            }

            public void SetKeyboardFocus(bool focused)
            {
                keyboardFocused = focused;
                updateFeedback();
            }

            private void updateFeedback()
            {
                bool highlighted = Enabled.Value && (IsHovered || keyboardFocused);
                hoverFlash.FadeTo(highlighted ? 0.07f : 0, 150, Easing.OutQuint);
                surface.BorderColour = highlighted ? GlassTheme.CYAN : GlassTheme.BORDER;
                surface.BorderThickness = keyboardFocused ? 3 : 1;
                artwork.ScaleTo(highlighted ? 1.04f : 1, 350, Easing.OutQuint);
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                if (Enabled.Value)
                    this.ScaleTo(0.992f, 100, Easing.OutQuint);

                return base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseUpEvent e)
            {
                this.ScaleTo(1, 200, Easing.OutQuint);
                base.OnMouseUp(e);
            }
        }

        private partial class GlassBlockButton : OsuClickableContainer
        {
            private GlassAccent accent;
            private readonly LocalisableString text;

            private Container surface = null!;
            private Box background = null!;
            private GlassMarquee label = null!;
            private Box hoverOverlay = null!;
            private Box shine = null!;
            private bool previousHovered;

            public GlassBlockButton(LocalisableString text)
            {
                this.text = text;

                Size = new Vector2(260, 96);
                Shear = GlassTheme.PANEL_SHEAR;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var colours = GlassTheme.GetAccent(accent);

                Children = new Drawable[]
                {
                    surface = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 10,
                        BorderThickness = 2,
                        BorderColour = colours.Light,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Shadow,
                            Radius = 14,
                            Offset = new Vector2(0, 4),
                            Colour = GlassTheme.SHADOW,
                        },
                        Children = new Drawable[]
                        {
                            background = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = GlassTheme.AccentGradient(accent),
                            },
                            hoverOverlay = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                                Alpha = 0,
                            },
                            shine = new Box
                            {
                                RelativeSizeAxes = Axes.Y,
                                RelativePositionAxes = Axes.X,
                                Width = 80,
                                X = -0.5f,
                                Colour = ColourInfo.GradientHorizontal(Color4.White.Opacity(0), Color4.White.Opacity(0.3f)),
                                Blending = BlendingParameters.Additive,
                                Alpha = 0,
                            },
                        },
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Shear = GlassTheme.SHEAR,
                        Padding = new MarginPadding { Horizontal = 24 },
                        Child = label = new GlassMarquee
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            TextSize = 20,
                            NonOverflowingContentAnchor = Anchor.TopCentre,
                            Text = text,
                        },
                    },
                };
                SetAccent(accent);
            }

            public void SetAccent(GlassAccent value)
            {
                accent = value;
                if (background == null)
                    return;

                var colours = GlassTheme.GetAccent(accent);
                surface.BorderColour = colours.Light;
                background.Colour = GlassTheme.AccentGradient(accent);
                label.Colour = colours.OnAccent;
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverOverlay.FadeTo(0.14f, 150, Easing.OutQuint);
                this.ScaleTo(1.015f, 180, Easing.OutQuint);

                if (!previousHovered)
                {
                    shine.FinishTransforms();
                    shine.Alpha = 1;
                    shine.MoveToX(-0.5f, 0).Then().MoveToX(1.3f, 480, Easing.OutQuint).Then().FadeOut(120, Easing.OutQuint);
                }

                previousHovered = true;
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                base.OnHoverLost(e);
                previousHovered = false;
                hoverOverlay.FadeTo(0, 150, Easing.OutQuint);
                this.ScaleTo(1, 180, Easing.OutQuint);
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                this.ScaleTo(0.98f, 100, Easing.OutQuint);
                return base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseUpEvent e)
            {
                this.ScaleTo(1, 200, Easing.OutQuint);
                base.OnMouseUp(e);
            }
        }

        private partial class GlassNewsRail : OsuClickableContainer
        {
            private GlassAccent accent;
            private Box hoverOverlay = null!;
            private Box tint = null!;
            private FillFlowContainer pageIndicators = null!;
            private OsuSpriteText date = null!;
            private GlassMarquee headline = null!;
            private APINewsPost[] posts = [];
            private int page;

            public Action<APINewsPost?>? OpenPost { get; init; }

            public GlassNewsRail()
            {
                Size = new Vector2(344, 118);
                Shear = GlassTheme.PANEL_SHEAR;
                Action = () => OpenPost?.Invoke(posts.ElementAtOrDefault(page));
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var colours = GlassTheme.GetAccent(accent);

                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = GlassMetrics.RADIUS_PANEL,
                        BorderThickness = 1,
                        BorderColour = GlassTheme.BORDER,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Shadow,
                            Radius = 12,
                            Offset = new Vector2(0, 4),
                            Colour = GlassTheme.SHADOW,
                        },
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = GlassTheme.SurfaceGradient,
                            },
                            tint = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(Color4.Transparent, colours.Light.Opacity(0.22f)),
                            },
                            hoverOverlay = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                                Blending = BlendingParameters.Additive,
                                Alpha = 0,
                            },
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Shear = GlassTheme.SHEAR,
                                Padding = new MarginPadding { Left = 30, Right = 54, Top = 14, Bottom = 12 },
                                Children = new Drawable[]
                                {
                                    date = new OsuSpriteText
                                    {
                                        Anchor = Anchor.TopLeft,
                                        Origin = Anchor.TopLeft,
                                        Font = GlassTheme.Font(12, FontWeight.SemiBold),
                                        Colour = GlassTheme.INK_FAINT,
                                        Shadow = false,
                                        Text = UserInterfaceStrings.GlassMenuNews,
                                    },
                                    headline = new GlassMarquee
                                    {
                                        Anchor = Anchor.TopLeft,
                                        Origin = Anchor.TopLeft,
                                        Position = new Vector2(0, 22),
                                        RelativeSizeAxes = Axes.X,
                                        TextSize = 16,
                                        Text = UserInterfaceStrings.GlassMenuNewsHeadline,
                                    },
                                    pageIndicators = new FillFlowContainer
                                    {
                                        Anchor = Anchor.BottomLeft,
                                        Origin = Anchor.BottomLeft,
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(4, 0),
                                    },
                                },
                            },
                        },
                    },
                };
            }

            public void SetPosts(APINewsPost[] value)
            {
                if (value.Length == 0)
                    return;

                posts = value;
                showPage();
                if (posts.Length > 1)
                {
                    Scheduler.AddDelayed(() =>
                    {
                        if (IsHovered || !Enabled.Value)
                            return;

                        page = (page + 1) % posts.Length;
                        showPage();
                    }, 7000, true);
                }
            }

            private void showPage()
            {
                var post = posts[page];
                date.Text = LocalisableString.Interpolate($@"{UserInterfaceStrings.GlassMenuNews} · {new LocalisedDate(post.PublishedAt, DateFormatStyle.ShortDate)}");
                headline.Text = post.Title;
                headline.FadeInFromZero(200, Easing.OutQuint);
                updateIndicators();
            }

            private void updateIndicators()
            {
                pageIndicators.Children = posts.Length < 2 ? Array.Empty<Drawable>() : posts.Select((_, index) => new Box
                {
                    Size = new Vector2(index == page ? 18 : 6, 3),
                    Colour = index == page ? GlassTheme.GetAccent(accent).Dark : GlassTheme.BORDER_STRONG,
                }).ToArray();
            }

            public void SetAccent(GlassAccent value)
            {
                accent = value;
                if (tint == null)
                    return;

                var colours = GlassTheme.GetAccent(accent);
                tint.Colour = ColourInfo.GradientHorizontal(Color4.Transparent, colours.Light.Opacity(0.22f));
                updateIndicators();
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverOverlay.FadeTo(0.12f, 150, Easing.OutQuint);
                this.ScaleTo(1.01f, 180, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                base.OnHoverLost(e);
                hoverOverlay.FadeTo(0, 150, Easing.OutQuint);
                this.ScaleTo(1, 180, Easing.OutQuint);
            }
        }
    }
}
