// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard;
using osu.Game.Overlays.InterfaceStyle;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Volume;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Users;
using osu.Game.Utils;
using osuTK;
using Web = osu.Game.Resources.Localisation.Web;

namespace osu.Game.Screens.Select
{
    [Cached]
    internal partial class GlassSongSelect : ScreenWithBeatmapBackground, IHandlePresentBeatmap, IKeyBindingHandler<GlobalAction>
    {
        public override LocalisableString Title => UserInterfaceStrings.GlassHubSolo;
        public override bool HideOverlaysOnEnter => true;
        public override bool? AllowGlobalTrackControl => true;
        protected override UserActivity InitialActivity => new UserActivity.ChoosingBeatmap();

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private LeaderboardManager leaderboard { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private BeatmapSetOverlay? beatmapOverlay { get; set; }

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private MusicController music { get; set; } = null!;

        [Resolved]
        private SettingsOverlay? settings { get; set; }

        [Resolved]
        private ChatOverlay? chat { get; set; }

        [Resolved]
        private DashboardOverlay? dashboard { get; set; }

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        private readonly Bindable<Guid> selectedId = new Bindable<Guid>();
        private readonly BindableBool filterByMods = new BindableBool();
        private IBindableList<BeatmapSetInfo> library = null!;
        private IBindable<bool> showConverts = null!;
        private BeatmapInfo[][] groups = [];
        private Guid? expandedSet;
        private ListView list = null!;
        private OsuTextBox search = null!;
        private OsuSpriteText count = null!;
        private GlassMarquee title = null!;
        private GlassMarquee artist = null!;
        private GlassMarquee difficulty = null!;
        private GlassMarquee metadata = null!;
        private GlassChip status = null!;
        private UpdateableBeatmapBackgroundSprite cover = null!;
        private FillFlowContainer scores = null!;
        private Container body = null!;
        private Container detailColumn = null!;
        private GlassButton play = null!;
        private GlassIconButton detailsButton = null!;
        private GlassIconButton favouriteButton = null!;
        private readonly BindableList<int> favourites = new BindableList<int>();
        private PostBeatmapFavouriteRequest? favouriteRequest;
        private UserModSelectOverlay modOverlay = null!;
        private GlassDropdown<RulesetInfo> modes = null!;
        private GlassDropdown<Filter.SortMode> sort = null!;
        private GlassDropdown<BeatmapLeaderboardScope> scope = null!;
        private CancellationTokenSource? filterCancellation;
        private ScheduledDelegate? pendingLeaderboard;
        private IReadOnlyList<Mod>? previousMods;
        private bool starting;
        private bool entered;
        private bool previousLooping;
        private Guid previousPreview;
        private GlassMarquee emptyMessage = null!;
        private GlassIconButton notificationButton = null!;
        private IBindable<int>? unreadCount;
        private OsuSpriteText clock = null!;
        private GlassMarquee date = null!;
        private DateTimeOffset lastClockUpdate;
        private DateTime displayedDate;

        [BackgroundDependencyLoader]
        private void load(BeatmapStore store, RulesetStore rulesets, CancellationToken? cancellationToken)
        {
            library = store.GetBeatmapSets(cancellationToken);
            ((IBindableList<int>)favourites).BindTo(api.LocalUserState.FavouriteBeatmapSets);
            showConverts = config.GetBindable<bool>(OsuSetting.ShowConvertedBeatmaps);
            SetFooterContent(ScreenFooterContent.None);

            var searchPanel = new GlassPanel
            {
                Depth = -1,
                RelativeSizeAxes = Axes.Both,
                ClipContent = false,
                Shear = GlassTheme.PANEL_SHEAR,
                ContentPadding = new MarginPadding { Horizontal = 16, Vertical = 10 },
            };
            searchPanel.Content.Shear = GlassTheme.SHEAR;
            searchPanel.Content.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = [new Dimension(), new Dimension(GridSizeMode.Absolute, 34)],
                ColumnDimensions = [new Dimension(GridSizeMode.Absolute, 44), new Dimension(), new Dimension(GridSizeMode.Absolute, 108)],
                Content = (Drawable[][])
                [
                    [icon(FontAwesome.Solid.ChevronLeft, CommonStrings.Back, this.Exit), search = new GlassSearchTextBox
                    {
                        Name = "Beatmap search",
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        FontSize = 15,
                        PlaceholderText = Web.HomeStrings.SearchPlaceholder,
                    }, new GlassButton { RelativeSizeAxes = Axes.X, Height = 36, Text = SongSelectStrings.Random, Style = GlassButtonStyle.Secondary, Action = random }],
                    [count = new OsuSpriteText { Font = GlassTheme.NumericFont(12), Colour = GlassTheme.INK_SECONDARY, Anchor = Anchor.Centre, Origin = Anchor.Centre },
                        modes = new GlassDropdown<RulesetInfo> { RelativeSizeAxes = Axes.X, Width = 0.94f, Items = rulesets.AvailableRulesets },
                        sort = new GlassDropdown<Filter.SortMode> { Name = "Beatmap sorting", RelativeSizeAxes = Axes.X, Items = Enum.GetValues<Filter.SortMode>() }],
                ],
            });

            var song = new GlassPanel
            {
                RelativeSizeAxes = Axes.Both,
                Shear = GlassTheme.PANEL_SHEAR,
                ShowBlade = true,
                ContentPadding = new MarginPadding { Left = 34, Right = 38, Vertical = 18 },
            };
            song.Content.Shear = GlassTheme.SHEAR;
            song.Content.AddRange(new Drawable[]
            {
                cover = new UpdateableBeatmapBackgroundSprite
                {
                    RelativeSizeAxes = Axes.Both,
                    Width = 0.6f,
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Colour = ColourInfo.GradientHorizontal(Colour4.Transparent, GlassTheme.WHITE.Opacity(0.55f)),
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.84f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children =
                    [
                        status = new GlassChip { Style = GlassChipStyle.Accent },
                        title = new GlassMarquee { TextSize = 30 },
                        artist = new GlassMarquee { TextSize = 17, TextColour = GlassTheme.INK_SECONDARY },
                        difficulty = new GlassMarquee { TextSize = 16, TextColour = GlassTheme.CYAN_DARK },
                        metadata = new GlassMarquee { TextSize = 13, TextColour = GlassTheme.INK_SECONDARY },
                    ],
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Children =
                    [
                        favouriteButton = icon(FontAwesome.Regular.Heart, ResultsScreenStrings.RateBeatmapPanelFavourite, toggleFavourite),
                        detailsButton = icon(FontAwesome.Solid.InfoCircle, SongSelectStrings.Details, () =>
                        {
                            if (Beatmap.Value.BeatmapInfo.OnlineID > 0)
                                beatmapOverlay?.FetchAndShowBeatmap(Beatmap.Value.BeatmapInfo.OnlineID);
                        }),
                    ],
                },
            });

            var ranking = new GlassRail
            {
                Title = SongSelectStrings.Ranking,
                Skewed = true,
                ClipContent = false,
                HeaderAction = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5, 0),
                    Children =
                    [
                        icon(FontAwesome.Solid.Filter, UserInterfaceStrings.SelectedMods, () => filterByMods.Toggle()).With(button =>
                        {
                            button.Size = new Vector2(30);
                            button.IconSize = 14;
                            filterByMods.BindValueChanged(e => button.Active = e.NewValue);
                        }),
                        scope = new GlassDropdown<BeatmapLeaderboardScope> { Width = 130, Items = Enum.GetValues<BeatmapLeaderboardScope>() },
                    ],
                },
                ContentPadding = new MarginPadding { Left = 28, Right = 24, Top = 14, Bottom = 16 },
            };
            ranking.Content.Add(new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = scores = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical, Spacing = new Vector2(0, 4) },
            });

            var filters = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Depth = -1,
                Padding = new MarginPadding { Right = 16, Bottom = 8 },
                Child = searchPanel,
            };

            InternalChildren =
            [
                new GlassBackgroundWash(),
                new ScrollAdjustsVolume(),
                body = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Left = 28, Right = 26, Top = 14, Bottom = 20 },
                    Children =
                    [
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Bottom = 82 },
                            ColumnDimensions = [new Dimension(GridSizeMode.Relative, 0.50f), new Dimension(GridSizeMode.Absolute, 22), new Dimension()],
                            Content = (Drawable[][])
                            [
                                [new GridContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    RowDimensions = [new Dimension(GridSizeMode.Absolute, 98), new Dimension()],
                                    Content = (Drawable[][])[[filters], [new Container
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Children =
                                        [
                                            list = new ListView(),
                                            emptyMessage = new GlassMarquee
                                            {
                                                Anchor = Anchor.Centre,
                                                Origin = Anchor.Centre,
                                                Width = 0.8f,
                                                NonOverflowingContentAnchor = Anchor.TopCentre,
                                                Text = SongSelectStrings.NoMatchingBeatmaps,
                                                TextSize = 20,
                                                Alpha = 0,
                                            },
                                        ],
                                    }]],
                                }, Empty(), detailColumn = new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Top = 76 },
                                    Child = new GridContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        RowDimensions = [new Dimension(GridSizeMode.Absolute, 192), new Dimension(GridSizeMode.Absolute, 10), new Dimension()],
                                        Content = (Drawable[][])[[song], [Empty()], [ranking]],
                                    },
                                }],
                            ],
                        },
                        createTopBar(),
                        new FillFlowContainer
                        {
                            Anchor = Anchor.BottomRight,
                            Origin = Anchor.BottomRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(12, 0),
                            Children =
                            [
                                new ModDisplay { Current = Mods, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                                new GlassButton { Width = 128, Height = 54, Text = SongSelectStrings.Mods, Icon = FontAwesome.Solid.SlidersH, Style = GlassButtonStyle.Secondary, Action = () => modOverlay.ToggleVisibility() },
                                play = new GlassButton { Width = 194, Height = 54, Text = UserInterfaceStrings.GlassMenuStart, Icon = FontAwesome.Solid.Play, Accent = GlassAccent.Green, Skewed = true, Action = () => start() },
                            ],
                        },
                    ],
                },
                modOverlay = new UserModSelectOverlay { ShowPresets = true },
            ];
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            modes.Current.BindTo(Ruleset);
            sort.Current.BindTo(config.GetBindable<Filter.SortMode>(OsuSetting.SongSelectSortingMode));
            scope.Current.Value = api.IsLoggedIn ? BeatmapLeaderboardScope.Global : BeatmapLeaderboardScope.Local;
            modOverlay.Beatmap.BindTo(Beatmap);
            modOverlay.Ruleset.BindTo(Ruleset);
            modOverlay.SelectedMods.BindTo(Mods);
            modOverlay.ActiveMods.BindTo(Mods);
            Beatmap.BindValueChanged(_ => updateSelection(), true);
            Ruleset.BindValueChanged(_ => queueFilter());
            scope.Current.BindValueChanged(_ => updateLeaderboard());
            filterByMods.BindValueChanged(_ => updateLeaderboard());
            search.Current.BindValueChanged(_ => queueFilter());
            sort.Current.BindValueChanged(_ => queueFilter());
            showConverts.BindValueChanged(_ => queueFilter());
            Mods.BindValueChanged(_ => queueFilter());
            library.BindCollectionChanged((_, _) => queueFilter());
            leaderboard.Scores.BindValueChanged(e => updateScores(e.NewValue), true);
            favourites.BindCollectionChanged((_, _) => updateFavourite());
            unreadCount = notifications?.UnreadCount.GetBoundCopy();
            unreadCount?.BindValueChanged(e => notificationButton.SetNotificationDot(e.NewValue > 0), true);
        }

        private Drawable createTopBar()
        {
            notificationButton = icon(FontAwesome.Solid.Bell, UserInterfaceStrings.GlassMenuNotifications,
                () => (notifications as NotificationOverlay)?.ToggleVisibility());

            var time = new FillFlowContainer
            {
                Width = 112,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Children =
                [
                    clock = new OsuSpriteText { Font = GlassTheme.NumericFont(20), Colour = GlassTheme.INK, Shadow = false },
                    date = new GlassMarquee { TextSize = 11, TextColour = GlassTheme.INK_SECONDARY },
                ],
            };

            var panel = new GlassPanel
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Size = new Vector2(340, 60),
                Shear = GlassTheme.PANEL_SHEAR,
                ContentPadding = new MarginPadding { Horizontal = 16 },
            };
            panel.Content.Shear = GlassTheme.SHEAR;
            panel.Content.Add(new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
                Children =
                [
                    time,
                    icon(FontAwesome.Solid.UserFriends, UserInterfaceStrings.GlassMenuFriends, () =>
                    {
                        if (dashboard == null)
                            return;

                        dashboard.Header.Current.Value = DashboardOverlayTabs.Friends;
                        dashboard.Show();
                    }),
                    icon(OsuIcon.Chat, UserInterfaceStrings.GlassMenuChat, () => chat?.ToggleVisibility()),
                    notificationButton,
                    icon(FontAwesome.Solid.Cog, UserInterfaceStrings.GlassMenuSettings, () => settings?.ToggleVisibility()),
                ],
            });
            return panel;
        }

        protected override void Update()
        {
            base.Update();

            var now = DateTimeOffset.Now;
            if (now - lastClockUpdate < TimeSpan.FromSeconds(1))
                return;

            lastClockUpdate = now;
            clock.Text = new LocalisableString(new LocalisedDate(now, DateFormatStyle.Time));
            if (now.Date != displayedDate)
            {
                displayedDate = now.Date;
                date.Text = new LocalisableString(new LocalisedDate(now, DateFormatStyle.LongDate));
            }
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            entered = true;
            previousLooping = music.CurrentTrack.Looping;
            body.MoveToX(20).FadeOut().MoveToX(0, 340, Easing.OutQuint).FadeIn(260, Easing.OutQuint);
            detailColumn.MoveToX(36).FadeOut().Delay(45).MoveToX(0, 350, Easing.OutQuint).FadeIn(300, Easing.OutQuint);
            queueFilter();
            updateSelection();
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            entered = true;
            previousLooping = music.CurrentTrack.Looping;
            previousPreview = Guid.Empty;
            if (previousMods != null)
                Mods.Value = previousMods;

            previousMods = null;
            starting = false;
            body.FadeIn(250, Easing.OutQuint);
            queueFilter();
            updateSelection();
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            entered = false;
            pendingLeaderboard?.Cancel();
            filterCancellation?.Cancel();
            music.CurrentTrack.Looping = previousLooping;
            body.FadeOut(240, Easing.OutQuint);
            base.OnSuspending(e);
        }

        public override bool OnBackButton()
        {
            if (modOverlay.State.Value != Visibility.Visible)
                return false;

            modOverlay.Hide();
            return true;
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            entered = false;
            pendingLeaderboard?.Cancel();
            filterCancellation?.Cancel();
            music.CurrentTrack.Looping = previousLooping;
            body.FadeOut(200, Easing.OutQuint);
            return base.OnExiting(e);
        }

        private void queueFilter() => Scheduler.AddOnce(filter);

        private async void filter()
        {
            if (!entered)
                return;

            filterCancellation?.Cancel();
            filterCancellation?.Dispose();
            var token = (filterCancellation = new CancellationTokenSource()).Token;
            var criteria = new FilterCriteria
            {
                Ruleset = Ruleset.Value,
                AllowConvertedBeatmaps = showConverts.Value,
                Sort = sort.Current.Value,
                Mods = Mods.Value,
                RulesetCriteria = Ruleset.Value.CreateInstance().CreateRulesetFilterCriteria(),
            };
            FilterQueryParser.ApplyQueries(criteria, search.Text);
            var items = library.Where(s => !s.Protected && !s.DeletePending).SelectMany(s => s.Beatmaps).Select(b => new CarouselItem(b)).ToArray();

            try
            {
                var matched = await new BeatmapCarouselFilterMatching(() => criteria).Run(items, token).ConfigureAwait(false);
                var ordered = await new BeatmapCarouselFilterSorting(() => criteria).Run(matched, token).ConfigureAwait(false);
                var filtered = ordered.Select(i => (BeatmapInfo)i.Model).GroupBy(b => b.BeatmapSet!.ID).Select(g => g.OrderBy(b => b.StarRating).ToArray()).ToArray();
                Schedule(() =>
                {
                    if (token.IsCancellationRequested || !entered)
                        return;

                    groups = filtered;
                    count.Text = groups.Length.ToString("N0");
                    emptyMessage.Alpha = groups.Length == 0 ? 1 : 0;
                    var selection = groups.SelectMany(g => g).FirstOrDefault(b => b.ID == Beatmap.Value.BeatmapInfo.ID);
                    if (selection == null)
                    {
                        var first = groups.FirstOrDefault()?.FirstOrDefault();
                        if (first != null)
                            select(first, expand: true);
                    }
                    else
                        expandedSet ??= selection.BeatmapSet?.ID;

                    updateSelection();
                    refreshRows(scrollToSelection: true);
                });
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void refreshRows(bool scrollToSelection = false)
        {
            list.RowData.Clear();
            list.RowData.AddRange(groups.SelectMany(g => g[0].BeatmapSet!.ID == expandedSet
                ? new[] { new Row(g[0], true, g.Length, true) }.Concat(g.Select(b => new Row(b, false, 0, false)))
                : [new Row(g[0], true, g.Length, false)]));

            if (scrollToSelection)
            {
                int index = list.RowData.ToList().FindIndex(r => !r.IsSet && r.Beatmap.ID == selectedId.Value || r.IsSet && r.Beatmap.BeatmapSet?.ID == expandedSet);
                list.Reveal(Math.Max(0, index));
            }
        }

        private void activateRow(Row row)
        {
            if (!row.IsSet)
            {
                select(row.Beatmap, expand: false);
                return;
            }

            var set = row.Beatmap.BeatmapSet!.ID;
            expandedSet = expandedSet == set ? null : set;
            if (expandedSet != null && Beatmap.Value.BeatmapSetInfo?.ID != set)
                select(row.Beatmap, expand: false);
            refreshRows();
        }

        private void select(BeatmapInfo beatmap, bool expand)
        {
            if (expand)
                expandedSet = beatmap.BeatmapSet?.ID;

            if (Beatmap.Value.BeatmapInfo.ID != beatmap.ID)
                Beatmap.Value = beatmaps.GetWorkingBeatmap(beatmap);
        }

        private void updateSelection()
        {
            var selected = Beatmap.Value.BeatmapInfo;
            bool valid = !Beatmap.IsDefault && groups.Any(g => g.Any(b => b.ID == selected.ID));
            selectedId.Value = valid ? selected.ID : Guid.Empty;
            play.Enabled.Value = valid;
            detailsButton.Enabled.Value = valid && selected.OnlineID > 0;
            updateFavourite();
            cover.Beatmap.Value = valid ? selected : null;
            status.Text = valid ? selected.Status.GetLocalisableDescription() : string.Empty;
            title.Text = valid ? new RomanisableString(selected.Metadata.TitleUnicode, selected.Metadata.Title) : string.Empty;
            artist.Text = valid ? new RomanisableString(selected.Metadata.ArtistUnicode, selected.Metadata.Artist) : string.Empty;
            difficulty.Text = valid ? selected.DifficultyName : string.Empty;
            metadata.Text = valid ? $@"{selected.Metadata.Author.Username}   ·   {selected.BPM:0.#} BPM   ·   ★ {selected.StarRating:0.00}" : string.Empty;
            if (entered && this.IsCurrentScreen())
            {
                ApplyToBackground(b =>
                {
                    b.Beatmap = Beatmap.Value;
                    b.IgnoreUserSettings.Value = true;
                    b.DimWhenUserSettingsIgnored.Value = 0.12f;
                    b.BlurAmount.Value = 12;
                });
                if (valid && previousPreview != selected.ID)
                {
                    Beatmap.Value.PrepareTrackForPreview(true);
                    if (!music.IsPlaying)
                        music.Play();
                    previousPreview = selected.ID;
                }
                updateLeaderboard();
            }
        }

        private void updateFavourite()
        {
            var set = Beatmap.Value.BeatmapInfo.BeatmapSet;
            bool favourited = set != null && favourites.Contains(set.OnlineID);
            favouriteButton.Enabled.Value = selectedId.Value != Guid.Empty && api.IsLoggedIn && set is { OnlineID: > 0 } && favouriteRequest == null;
            favouriteButton.Active = favourited;
            favouriteButton.Icon = favourited ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
        }

        private void toggleFavourite()
        {
            if (!favouriteButton.Enabled.Value || Beatmap.Value.BeatmapInfo.BeatmapSet is not { OnlineID: > 0 } set)
                return;

            var request = favouriteRequest = new PostBeatmapFavouriteRequest(set.OnlineID,
                favouriteButton.Active ? BeatmapFavouriteAction.UnFavourite : BeatmapFavouriteAction.Favourite);
            request.Success += () => Schedule(() =>
            {
                api.LocalUserState.UpdateFavouriteBeatmapSets();
                favouriteRequest = null;
                updateFavourite();
            });
            request.Failure += _ => Schedule(() =>
            {
                favouriteRequest = null;
                updateFavourite();
                favouriteButton.FlashColour(GlassTheme.DANGER_LIGHT, 350);
            });
            updateFavourite();
            api.Queue(request);
        }

        private void updateLeaderboard()
        {
            pendingLeaderboard?.Cancel();
            if (!entered || !this.IsCurrentScreen())
                return;

            if (leaderboard.CurrentCriteria?.Beatmap?.ID != selectedId.Value)
                scores.Clear();

            pendingLeaderboard = Scheduler.AddDelayed(() => leaderboard.FetchWithCriteria(new LeaderboardCriteria(
                selectedId.Value == Guid.Empty ? null : Beatmap.Value.BeatmapInfo, Ruleset.Value,
                scope.Current.Value, filterByMods.Value ? Mods.Value.ToArray() : null)), 180);
        }

        private void updateScores(LeaderboardScores? result)
        {
            scores.Clear();
            if (result == null || leaderboard.CurrentCriteria?.Beatmap?.ID != selectedId.Value)
                return;

            if (result.TopScores.Count == 0 && result.UserScore == null)
            {
                LocalisableString message = result.FailState switch
                {
                    LeaderboardFailState.NotLoggedIn => LeaderboardStrings.PleaseSignInToViewOnlineLeaderboards,
                    LeaderboardFailState.BeatmapUnavailable => LeaderboardStrings.LeaderboardsAreNotAvailableForThisBeatmap,
                    LeaderboardFailState.RulesetUnavailable => LeaderboardStrings.LeaderboardsAreNotAvailableForThisRuleset,
                    LeaderboardFailState.NoTeam => LeaderboardStrings.NoTeam,
                    LeaderboardFailState.NetworkFailure => LeaderboardStrings.CouldntFetchScores,
                    _ => LeaderboardStrings.NoRecordsYet,
                };
                scores.Add(new GlassMarquee { Text = message, TextColour = GlassTheme.INK_SECONDARY });
                return;
            }

            foreach (var (score, index) in result.TopScores.Take(5).Select((s, i) => (s, i)))
                scores.Add(scoreRow(score, $@"#{index + 1}", false));

            if (result.UserScore is { } best)
                scores.Add(scoreRow(best, ResultsScreenStrings.PersonalBest, true));
        }

        private Drawable scoreRow(ScoreInfo score, LocalisableString position, bool personalBest)
        {
            var row = new GlassButton { RelativeSizeAxes = Axes.X, Height = 37, Style = personalBest ? GlassButtonStyle.Secondary : GlassButtonStyle.Ghost, Action = () => game?.PresentScore(score) };
            row.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Horizontal = 8 },
                ColumnDimensions = [new Dimension(GridSizeMode.Absolute, personalBest ? 94 : 38), new Dimension(GridSizeMode.Absolute, 38), new Dimension(), new Dimension(GridSizeMode.Absolute, 88), new Dimension(GridSizeMode.Absolute, 102)],
                Content = (Drawable[][])
                [
                    [new GlassMarquee { Text = position, TextSize = 11, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft }, new GlassChip { Text = score.Rank.ToString(), Style = GlassChipStyle.Accent, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new GlassMarquee { Text = score.User.Username, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft }, numeric(score.Accuracy.FormatAccuracy()), numeric($@"{score.TotalScore:N0}")],
                ],
            });
            return row;
        }

        private static OsuSpriteText numeric(LocalisableString text) => new OsuSpriteText
        {
            Text = text,
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            Font = GlassTheme.NumericFont(13),
            Colour = GlassTheme.INK,
            Shadow = false,
        };

        private static GlassIconButton icon(IconUsage glyph, LocalisableString tooltip, Action action) => new GlassIconButton
        {
            Icon = glyph,
            TooltipText = tooltip,
            Action = action,
        };

        private void random()
        {
            if (groups.Length == 0)
                return;

            var group = groups[osu.Framework.Utils.RNG.Next(groups.Length)];
            select(group[osu.Framework.Utils.RNG.Next(group.Length)], expand: true);
            refreshRows(scrollToSelection: true);
        }

        private void moveSelection(int offset)
        {
            var visible = list.RowData.Where(r => !r.IsSet || !r.Expanded).ToArray();
            if (visible.Length == 0)
                return;

            int index = Array.FindIndex(visible, r => r.Beatmap.ID == selectedId.Value);
            var next = visible[Math.Clamp(index + offset, 0, visible.Length - 1)];
            select(next.Beatmap, expand: true);
            refreshRows(scrollToSelection: true);
        }

        private void start()
        {
            if (starting || !play.Enabled.Value || !this.IsCurrentScreen())
                return;

            var working = beatmaps.GetWorkingBeatmap(Beatmap.Value.BeatmapInfo, true);
            var selected = working.BeatmapInfo;
            if (working is DummyWorkingBeatmap || selected.Hidden || selected.BeatmapSet is not { Protected: false, DeletePending: false }
                || !selected.AllowGameplayWithRuleset(Ruleset.Value, showConverts.Value))
                return;

            Beatmap.Value = working;
            previousMods = Mods.Value.Select(m => m.DeepClone()).ToArray();
            if (GetContainingInputManager()?.CurrentState.Keyboard.ControlPressed == true && Ruleset.Value.CreateInstance().GetAutoplayMod() is { } autoplay)
            {
                var updated = Mods.Value.Where(m => m.GetType() != autoplay.GetType()).Append(autoplay).ToArray();
                if (!ModUtils.CheckCompatibleSet(updated, out var invalid))
                    updated = updated.Except(invalid).Where(m => m != autoplay).Append(autoplay).ToArray();
                Mods.Value = updated;
            }

            starting = true;
            this.Push(new PlayerLoader(() => SoloSongSelect.CreateSoloPlayer(Mods.Value)));
        }

        public void PresentBeatmap(WorkingBeatmap beatmap, RulesetInfo ruleset)
        {
            Ruleset.Value = ruleset;
            search.Text = string.Empty;
            expandedSet = beatmap.BeatmapSetInfo?.ID;
            Beatmap.Value = beatmap;
            queueFilter();
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (modOverlay.State.Value == Visibility.Visible || !this.IsCurrentScreen())
                return false;

            switch (e.Action)
            {
                case GlobalAction.Back when !e.Repeat:
                    this.Exit();
                    return true;

                case GlobalAction.SelectNext:
                    moveSelection(1);
                    return true;

                case GlobalAction.SelectPrevious:
                    moveSelection(-1);
                    return true;

                case GlobalAction.Select when !e.Repeat:
                    start();
                    return true;

                case GlobalAction.SelectNextRandom when !e.Repeat:
                    random();
                    return true;

                case GlobalAction.ToggleModSelection when !e.Repeat:
                    modOverlay.Show();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing)
            {
                filterCancellation?.Cancel();
                filterCancellation?.Dispose();
                favouriteRequest?.Cancel();
            }

            base.Dispose(isDisposing);
        }

        internal record Row(BeatmapInfo Beatmap, bool IsSet, int DifficultyCount, bool Expanded);

        private partial class ListView : VirtualisedListContainer<Row, SongRow>
        {
            public ListView()
                : base(66, 18)
            {
                RelativeSizeAxes = Axes.Both;
            }

            protected override ScrollContainer<Drawable> CreateScrollContainer() => new OsuScrollContainer();

            public void Reveal(int index) => Scroll.ScrollTo(index * 66, false);
        }

        private partial class SongRow : PoolableDrawable, IHasCurrentValue<Row>
        {
            private readonly BindableWithCurrent<Row> current = new BindableWithCurrent<Row>();
            private readonly Bindable<Guid> selected = new Bindable<Guid>();
            private Container surface = null!;
            private GlassMarquee title = null!;
            private GlassMarquee subtitle = null!;
            private OsuSpriteText tag = null!;
            private UpdateableBeatmapBackgroundSprite artwork = null!;
            private Box tint = null!;

            public Bindable<Row> Current { get => current.Current; set => current.Current = value; }

            [Resolved]
            private GlassSongSelect screen { get; set; } = null!;

            [BackgroundDependencyLoader]
            private void load()
            {
                RelativeSizeAxes = Axes.X;
                Height = 66;
                InternalChild = surface = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.95f,
                    Height = 60,
                    Masking = true,
                    CornerRadius = 8,
                    BorderThickness = 1,
                    Shear = GlassTheme.PANEL_SHEAR,
                    Children =
                    [
                        tint = new Box { RelativeSizeAxes = Axes.Both },
                        artwork = new UpdateableBeatmapBackgroundSprite
                        {
                            RelativeSizeAxes = Axes.Both,
                            Width = 0.5f,
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Shear = GlassTheme.SHEAR,
                            Colour = ColourInfo.GradientHorizontal(Colour4.Transparent, GlassTheme.WHITE.Opacity(0.5f)),
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Left = 28, Right = 20 },
                            Shear = GlassTheme.SHEAR,
                            Children =
                            [
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Width = 0.77f,
                                    AutoSizeAxes = Axes.Y,
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Direction = FillDirection.Vertical,
                                    Children = [title = new GlassMarquee { TextSize = 17 }, subtitle = new GlassMarquee { TextSize = 12, TextColour = GlassTheme.INK_SECONDARY }],
                                },
                                tag = numeric(string.Empty),
                            ],
                        },
                    ],
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                current.BindValueChanged(e => updateModel(e.NewValue), true);
                selected.BindTo(screen.selectedId);
                selected.BindValueChanged(_ => updateFeedback());
            }

            private void updateModel(Row? row)
            {
                if (row == null)
                    return;

                var map = row.Beatmap;
                title.Text = row.IsSet ? new RomanisableString(map.Metadata.TitleUnicode, map.Metadata.Title) : map.DifficultyName;
                subtitle.Text = row.IsSet ? new RomanisableString(map.Metadata.ArtistUnicode, map.Metadata.Artist) : map.Metadata.Author.Username;
                tag.Text = row.IsSet ? $@"{row.DifficultyCount} {(row.Expanded ? "▾" : "▸")}" : $@"★ {map.StarRating:0.00}";
                artwork.Beatmap.Value = row.IsSet ? map : null;
                updateFeedback();
                surface.FinishTransforms();
            }

            private void updateFeedback()
            {
                if (current.Value is not { } row)
                    return;

                bool isSelected = row.Beatmap.ID == selected.Value && (!row.IsSet || !row.Expanded);
                float inset = row.IsSet ? 0 : 18;
                float hoverOffset = row.IsSet ? 12 : 8;
                surface.BorderColour = isSelected || IsHovered ? GlassTheme.CYAN : GlassTheme.BORDER;
                surface.BorderThickness = isSelected ? 2 : 1;
                surface.MoveToX(inset + (IsHovered ? hoverOffset : 0), 250, Easing.OutQuint);
                tint.Colour = isSelected ? ColourInfo.GradientHorizontal(GlassTheme.SURFACE_TOP, GlassTheme.CYAN_LIGHT) : GlassTheme.SurfaceGradient;
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateFeedback();
                return true;
            }

            protected override void OnHoverLost(HoverLostEvent e) => updateFeedback();

            protected override bool OnClick(ClickEvent e)
            {
                if (current.Value is not { } row)
                    return false;

                screen.activateRow(row);
                return true;
            }

            protected override bool OnDoubleClick(DoubleClickEvent e)
            {
                if (current.Value is not { IsSet: false })
                    return false;

                screen.start();
                return true;
            }
        }
    }
}
