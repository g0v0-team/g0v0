// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Lines;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Audio;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Overlays.InterfaceStyle;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Scoring;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Play
{
    public abstract partial class GameplayMenuOverlay : OverlayContainer, IKeyBindingHandler<GlobalAction>
    {
        protected const int TRANSITION_DURATION = 200;

        private const int button_height = 80;
        private const float background_alpha = 0.75f;

        protected override bool BlockScrollInput => false;

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => true;

        public Action? OnResume { get; init; }
        public Action? OnRetry { get; init; }
        public Action? OnQuit { get; init; }

        /// <summary>
        /// Action that is invoked when <see cref="GlobalAction.Back"/> is triggered.
        /// </summary>
        protected virtual Action BackAction => () =>
        {
            // We prefer triggering the button click as it will animate...
            // but sometimes buttons aren't present (see FailOverlay's constructor as an example).
            if (Buttons.Any())
                Buttons.Last().TriggerClick();
            else
                OnQuit?.Invoke();
        };

        /// <summary>
        /// Action that is invoked when <see cref="GlobalAction.Select"/> is triggered.
        /// </summary>
        protected virtual Action SelectAction => () => InternalButtons.Selected?.TriggerClick();

        public abstract LocalisableString Header { get; }

        public Container FooterContent { get; private set; } = null!;

        protected SelectionCycleFillFlowContainer<DialogButton> InternalButtons = null!;
        public IReadOnlyList<DialogButton> Buttons => InternalButtons;

        private TextFlowContainer playInfoText = null!;

        /// <summary>
        /// The legacy version of this screen, shown instead of the standard one when the legacy pause screen is enabled.
        /// </summary>
        private LegacyGameplayMenu? legacyMenu;

        protected LegacyGameplayMenu? LegacyMenu => legacyEnabled.Value ? legacyMenu : null;
        private readonly BindableBool legacyEnabled = new BindableBool();
        private Container modernContent = null!;

        /// <summary>
        /// Whether this screen is shown after failing, which version uses to drop its continue button.
        /// </summary>
        protected virtual bool IsFailScreen => false;

        /// <summary>
        /// Saves the failed score so that it can be played back from the legacy fail screen.
        /// </summary>
        protected virtual Func<Task<ScoreInfo>>? LegacySaveReplay => null;

        [Resolved]
        private GlobalActionContainer globalAction { get; set; } = null!;

        protected GameplayMenuOverlay()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [Resolved(canBeNull: true)]
        private InterfaceStyleManager? interfaceStyles { get; set; }

        private bool useGlass;
        private GlassPanel? glassPanel;
        private Container? glassVeil;
        private Container? failureGraph;

        protected bool UsesGlassContent => useGlass;

        [BackgroundDependencyLoader]
        private void load(OsuColour colours, GameHost? host, OsuConfigManager? config)
        {
            config?.BindWith(OsuSetting.LegacyGameplayScreens, legacyEnabled);
            useGlass = interfaceStyles?.IsGlass == true && (this is PauseOverlay || IsFailScreen);

            Children = new Drawable[]
            {
                pauseLoop = new SkinnableSound(new SampleInfo("Gameplay/pause-loop"))
                {
                    Looping = true,
                    Volume = { Value = 0 }
                },
                // the legacy screen reuses the standard one's buttons and actions without showing them.
                modernContent = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Alpha = 0,
                    Child = useGlass ? createGlassContent() : createClassicContent(colours),
                },
            };

            Add(legacyMenu = new LegacyGameplayMenu(IsFailScreen,
                OnResume == null ? null : () => actAndHide(OnResume),
                OnRetry == null ? null : () => actAndHide(OnRetry),
                OnQuit == null ? null : () => actAndHide(OnQuit),
                LegacySaveReplay)
            {
                Alpha = 0,
            });

            if (useGlass)
            {
                if (OnResume != null)
                    addGlassButton(GameplayMenuOverlayStrings.Continue, FontAwesome.Solid.Play, true, () => OnResume.Invoke());

                if (OnRetry != null)
                    addGlassButton(GameplayMenuOverlayStrings.Retry, FontAwesome.Solid.Redo, OnResume == null, () => OnRetry.Invoke());

                if (OnQuit != null)
                    addGlassButton(GameplayMenuOverlayStrings.Quit, FontAwesome.Solid.SignOutAlt, false, () => OnQuit.Invoke());
            }
            else
            {
                if (OnResume != null)
                    AddButton(GameplayMenuOverlayStrings.Continue, colours.Green, () => OnResume.Invoke());

                if (OnRetry != null)
                    AddButton(GameplayMenuOverlayStrings.Retry, colours.YellowDark, () => OnRetry.Invoke());

                if (OnQuit != null)
                    AddButton(GameplayMenuOverlayStrings.Quit, new Color4(170, 27, 39, 255), () => OnQuit.Invoke());
            }

            State.ValueChanged += _ => InternalButtons.Deselect();

            updateInfoText();

            if (host != null)
                windowActive.BindTo(host.IsActive);
        }

        private Drawable createClassicContent(OsuColour colours)
        {
            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Black, Alpha = background_alpha },
                    createClassicLayout(colours),
                },
            };
        }

        private Drawable createClassicLayout(OsuColour colours)
        {
            return new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = Header,
                            Font = OsuFont.GetFont(typeface: Typeface.Figtree, size: 48, weight: FontWeight.SemiBold),
                            Spacing = new Vector2(5),
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            Colour = colours.Yellow,
                        },
                    },
                    new Drawable[]
                    {
                        InternalButtons = new SelectionCycleFillFlowContainer<DialogButton>
                        {
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            RelativeSizeAxes = Axes.X,
                            Padding = new MarginPadding { Horizontal = 50 },
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(2),
                            Masking = true,
                        },
                    },
                    new Drawable[]
                    {
                        playInfoText = new OsuTextFlowContainer(cp => cp.Font = OsuFont.GetFont(size: 18))
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            TextAnchor = Anchor.Centre,
                            AutoSizeAxes = Axes.Both,
                        }
                    },
                    new Drawable[]
                    {
                        FooterContent = new Container
                        {
                            AutoSizeAxes = Axes.Y,
                            RelativeSizeAxes = Axes.X,
                        },
                    }
                }
            };
        }

        private Drawable createGlassContent()
        {
            var title = new OsuSpriteText
            {
                Text = Header,
                Font = GlassTheme.Font(30, FontWeight.Bold),
                Colour = IsFailScreen ? GlassTheme.DANGER_DARK : GlassTheme.INK,
                Shadow = false,
            };

            LocalisableString subtitle = string.Empty;
            var beatmapInfo = gameplayState?.Beatmap.BeatmapInfo;

            if (beatmapInfo != null)
                subtitle = LocalisableString.Interpolate($@"{new RomanisableString(beatmapInfo.Metadata.TitleUnicode, beatmapInfo.Metadata.Title)} · {beatmapInfo.DifficultyName}");

            var panel = glassPanel = new GlassPanel
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = IsFailScreen ? new Vector2(720, 460) : new Vector2(680, 420),
                PanelRadius = GlassMetrics.RADIUS_LARGE,
                ContentPadding = new MarginPadding(0),
                ShowShadow = true,
                Shear = GlassTheme.PANEL_SHEAR,
                SurfaceColour = IsFailScreen ? ColourInfo.GradientHorizontal(GlassTheme.SURFACE_TOP, GlassTheme.FAIL_SURFACE) : GlassTheme.SurfaceGradient,
            };

            panel.Content.Shear = GlassTheme.SHEAR;
            panel.Content.AddRange(new Drawable[]
            {
                IsFailScreen ? new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 5,
                    Colour = ColourInfo.GradientHorizontal(GlassTheme.DANGER, GlassTheme.DANGER.Opacity(0)),
                } : Empty(),
                new Container
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    RelativeSizeAxes = Axes.Y,
                    Width = 340,
                    Masking = true,
                    Child = new UpdateableBeatmapBackgroundSprite
                    {
                        RelativeSizeAxes = Axes.Both,
                        BackgroundLoadDelay = 0,
                        Beatmap = { Value = beatmapInfo },
                        Colour = ColourInfo.GradientHorizontal(GlassTheme.WHITE.Opacity(0), GlassTheme.WHITE.Opacity(0.65f)),
                    },
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Top = 34, Left = 72, Right = 40, Bottom = 30 },
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 4),
                            Children = new Drawable[]
                            {
                                title,
                                new GlassMarquee
                                {
                                    Text = subtitle,
                                    Weight = FontWeight.SemiBold,
                                    TextColour = GlassTheme.INK_SECONDARY,
                                },
                            },
                        },
                        IsFailScreen ? failureGraph = new Container
                        {
                            Position = new Vector2(0, 87),
                            Size = new Vector2(320, 72),
                            CornerRadius = GlassMetrics.RADIUS_SMALL,
                            Masking = true,
                        } : Empty(),
                        InternalButtons = new SelectionCycleFillFlowContainer<DialogButton>
                        {
                            AutoSizeAxes = Axes.Y,
                            Width = 300,
                            Position = new Vector2(0, IsFailScreen ? 180 : 92),
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 12),
                        },
                        playInfoText = new OsuTextFlowContainer(cp => cp.Font = GlassTheme.Font(13, FontWeight.SemiBold))
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Position = new Vector2(16, 0),
                            TextAnchor = Anchor.BottomLeft,
                            AutoSizeAxes = Axes.Both,
                            Colour = GlassTheme.INK_SECONDARY,
                        },
                        FooterContent = new Container
                        {
                            Y = 313,
                            Width = 300,
                            AutoSizeAxes = Axes.Y,
                        },
                    },
                },
            });

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    glassVeil = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            new Box { RelativeSizeAxes = Axes.Both, Colour = IsFailScreen ? GlassTheme.DANGER_DARK : GlassTheme.INK, Alpha = 0.32f },
                            new GlassBackgroundWash { WashAlpha = 0.75f },
                        },
                    },
                    panel,
                },
            };
        }

        private void addGlassButton(LocalisableString text, IconUsage icon, bool primary, Action? action)
        {
            var button = new GlassDialogButton
            {
                Text = text,
                Icon = icon,
                Primary = primary,
                RetryPrimary = IsFailScreen && primary,
                Dangerous = icon.Equals(FontAwesome.Solid.SignOutAlt),
                Height = IsFailScreen ? (primary ? 58 : 50) : (primary ? 62 : 56),
                Action = delegate
                {
                    action?.Invoke();
                    Hide();
                },
            };

            InternalButtons.Add(button);
        }

        private int retries;

        public int Retries
        {
            set
            {
                if (value == retries)
                    return;

                retries = value;

                if (IsLoaded)
                    updateInfoText();
            }
        }

        protected override void PopIn()
        {
            ClearTransforms();

            if (LegacyMenu != null)
            {
                modernContent.FadeOut();
                LegacyMenu.FadeIn();
                this.FadeIn();
                LegacyMenu.Appear();
            }
            else
            {
                legacyMenu?.Disappear();
                legacyMenu?.FadeOut();
                modernContent.FadeIn();
                if (glassPanel != null && glassVeil != null)
                {
                    this.FadeIn();
                    glassVeil.FadeInFromZero(250, Easing.OutSine);
                    glassPanel.ClearTransforms();
                    glassPanel.MoveToY(IsFailScreen ? -24 : 16).ScaleTo(IsFailScreen ? 1 : 0.97f).FadeOut();
                    glassPanel.Delay(50).FadeIn(350, Easing.OutQuint).ScaleTo(1, 350, Easing.OutQuint);
                    if (IsFailScreen)
                        glassPanel.Delay(50).MoveToY(4, 210, Easing.OutQuint).Then().MoveToY(0, 140, Easing.OutQuint);
                    else
                        glassPanel.Delay(50).MoveToY(0, 350, Easing.OutQuint);
                }
                else
                    this.FadeIn(TRANSITION_DURATION, Easing.In);
            }

            updateInfoText();
            updateFailureGraph();

            startPauseLoop();
        }

        protected override void PopOut()
        {
            ClearTransforms();

            if (LegacyMenu != null)
            {
                modernContent.FadeOut();
                LegacyMenu.Disappear();
                this.Delay(800).FadeOut();
            }
            else
            {
                this.FadeOut(TRANSITION_DURATION, Easing.In)
                    .Finally(_ =>
                    {
                        if (State.Value == Visibility.Hidden)
                            modernContent.FadeOut();
                    });
            }

            stopPauseLoop();
        }

        private void actAndHide(Action action)
        {
            action.Invoke();
            Hide();
        }

        protected void AddButton(LocalisableString text, Color4 colour, Action? action)
        {
            var button = new Button
            {
                Text = text,
                ButtonColour = colour,
                Origin = Anchor.TopCentre,
                Anchor = Anchor.TopCentre,
                Height = button_height,
                Action = delegate
                {
                    action?.Invoke();
                    Hide();
                }
            };

            InternalButtons.Add(button);
        }

        public virtual bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (LegacyMenu != null)
            {
                switch (e.Action)
                {
                    case GlobalAction.SelectPrevious:
                        LegacyMenu.PressKey(-1);
                        return true;

                    case GlobalAction.SelectNext:
                        LegacyMenu.PressKey(1);
                        return true;

                    case GlobalAction.Select:
                        LegacyMenu.PressKey(0);
                        return true;
                }
            }

            switch (e.Action)
            {
                case GlobalAction.SelectPrevious:
                    InternalButtons.SelectPrevious();
                    return true;

                case GlobalAction.SelectNext:
                    InternalButtons.SelectNext();
                    return true;

                case GlobalAction.Back:
                    BackAction.Invoke();
                    return true;

                case GlobalAction.Select:
                    SelectAction.Invoke();
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        [Resolved]
        private IGameplayClock? gameplayClock { get; set; }

        [Resolved]
        private GameplayState? gameplayState { get; set; }

        private void updateInfoText()
        {
            playInfoText.Clear();
            if (useGlass)
            {
                if (gameplayClock != null && gameplayState != null)
                {
                    (_, double end) = gameplayState.Beatmap.CalculatePlayableBounds();
                    playInfoText.AddText(GameplayMenuOverlayStrings.SongProgress);
                    playInfoText.AddText($@"{formatTime(Math.Clamp(gameplayClock.CurrentTime, 0, Math.Max(0, end)))} / {formatTime(end)}", cp => cp.Font = GlassTheme.NumericFont(13, FontWeight.Bold));
                    playInfoText.AddText(@"    ·    ");
                }

                playInfoText.AddText(GameplayMenuOverlayStrings.RetryCount);
                playInfoText.AddText(retries.ToString(), cp => cp.Font = GlassTheme.NumericFont(13, FontWeight.Bold));
                return;
            }

            playInfoText.AddText(GameplayMenuOverlayStrings.RetryCount);
            playInfoText.AddText(retries.ToString(), cp => cp.Font = cp.Font.With(weight: FontWeight.Bold));

            if (getSongProgress() is int progress)
            {
                playInfoText.NewLine();
                playInfoText.AddText(GameplayMenuOverlayStrings.SongProgress);
                playInfoText.AddText($"{progress}%", cp => cp.Font = cp.Font.With(weight: FontWeight.Bold));
            }

            if (gameplayState != null)
            {
                playInfoText.NewLine();
                playInfoText.AddText(BeatmapsetsStrings.ShowScoreboardHeadersAccuracy);
                playInfoText.AddText(": ");
                playInfoText.AddText(gameplayState!.ScoreProcessor.Accuracy.Value.FormatAccuracy(), cp => cp.Font = cp.Font.With(weight: FontWeight.Bold));
            }
        }

        private void updateFailureGraph()
        {
            if (failureGraph == null || gameplayState == null)
                return;

            var snapshot = new ScoreInfo();
            gameplayState.HealthProcessor.PopulateScore(snapshot);
            var points = snapshot.HealthGraph.Where(p => double.IsFinite(p.Time) && double.IsFinite(p.Health)).ToArray();
            if (points.Length < 2)
                return;

            (double start, double end) = gameplayState.Beatmap.CalculatePlayableBounds();
            if (end <= start)
                return;

            var line = new SmoothPath { PathRadius = 1.8f, Colour = GlassTheme.DANGER };
            Vector2 endPoint = default;

            foreach (HealthValue point in points)
            {
                endPoint = new Vector2(4 + 312 * (float)Math.Clamp((point.Time - start) / (end - start), 0, 1),
                    4 + 64 * (1 - (float)Math.Clamp(point.Health, 0, 1)));
                line.AddVertex(endPoint);
            }

            line.OriginPosition = line.PositionInBoundingBox(Vector2.Zero);
            failureGraph.Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = GlassTheme.INK.Opacity(0.05f) },
                new Box { X = endPoint.X, Width = 1, RelativeSizeAxes = Axes.Y, Colour = GlassTheme.DANGER.Opacity(0.5f) },
                line,
                new Circle { Position = endPoint, Origin = Anchor.Centre, Size = new Vector2(8), Colour = GlassTheme.DANGER_DARK },
            };
        }

        private static string formatTime(double milliseconds)
        {
            int seconds = (int)Math.Max(0, milliseconds / 1000);
            return $@"{seconds / 60}:{seconds % 60:00}";
        }

        private int? getSongProgress()
        {
            if (gameplayClock == null || gameplayState == null)
                return null;

            (double firstHitTime, double lastHitTime) = gameplayState.Beatmap.CalculatePlayableBounds();

            double playableLength = (lastHitTime - firstHitTime);

            if (playableLength == 0)
                return 0;

            return (int)Math.Clamp(((gameplayClock.CurrentTime - firstHitTime) / playableLength) * 100, 0, 100);
        }

        private partial class Button : DialogButton
        {
            // required to ensure keyboard navigation always starts from an extremity (unless the cursor is moved)
            protected override bool OnHover(HoverEvent e) => true;

            protected override bool OnMouseMove(MouseMoveEvent e)
            {
                State = SelectionState.Selected;
                return base.OnMouseMove(e);
            }
        }

        protected override bool Handle(UIEvent e)
        {
            switch (e)
            {
                case ScrollEvent:
                    if (ReceivePositionalInputAt(e.ScreenSpaceMousePosition))
                        return globalAction.TriggerEvent(e);

                    break;
            }

            return base.Handle(e);
        }

        #region Pause loop sound handling

        public override bool IsPresent => base.IsPresent || pauseLoop.IsPlaying;

        private SkinnableSound pauseLoop = null!;

        private readonly IBindable<bool> windowActive = new Bindable<bool>(true);

        private float targetVolume => windowActive.Value && State.Value == Visibility.Visible ? 1.0f : 0;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            legacyEnabled.BindValueChanged(_ =>
            {
                InternalButtons.Deselect();

                if (State.Value == Visibility.Visible)
                {
                    ClearTransforms();
                    modernContent.FadeTo(legacyEnabled.Value ? 0 : 1);
                    legacyMenu!.FadeTo(legacyEnabled.Value ? 1 : 0);

                    // Cancel a pending dismissal from the previous presentation without changing pause state.
                    this.FadeIn();
                    if (legacyEnabled.Value)
                        legacyMenu?.Appear();
                    else
                        legacyMenu?.Disappear();
                }
                else
                {
                    modernContent.FadeOut();
                    legacyMenu!.Disappear();
                    legacyMenu.FadeOut();
                    ClearTransforms();
                    this.FadeOut();
                }
            });

            // Schedule required because host.IsActive doesn't seem to always run on the update thread.
            windowActive.BindValueChanged(_ => Schedule(() => pauseLoop.VolumeTo(targetVolume, 1000, Easing.Out)));
        }

        public void StopAllSamples()
        {
            if (!IsLoaded)
                return;

            pauseLoop.Stop();
        }

        private void startPauseLoop()
        {
            pauseLoop.VolumeTo(targetVolume, TRANSITION_DURATION, Easing.InQuint);
            pauseLoop.Play();
        }

        private void stopPauseLoop()
        {
            pauseLoop.VolumeTo(targetVolume, TRANSITION_DURATION, Easing.OutQuad).Finally(_ => pauseLoop.Stop());
        }

        #endregion
    }
}
