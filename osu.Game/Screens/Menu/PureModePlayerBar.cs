// Copyright (c) GooGuTeam & MATRIX-feather. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// The playback bar shown at the bottom of the main menu while pure mode is active.
    /// </summary>
    public partial class PureModePlayerBar : CompositeDrawable
    {
        private const float button_height = PureModeBarButton.HEIGHT;
        private const float progress_button_width = 132;
        private const float button_spacing = 4;
        private const float bar_bottom_margin = 24;
        private const float horizontal_reserve = 32;
        private const float reveal_zone_height = 32;
        private const double reveal_grace_period = 300;
        private const float hidden_offset = button_height + bar_bottom_margin + 8;

        private const float progress_height = 5;
        private const float progress_height_hover = 7;
        private const float progress_hidden_offset = 4;
        private const float idle_progress_alpha = 0.5f;

        private double? pointerAwaySince;

        private FillFlowContainer buttonsFlow = null!;

        private InputManager? inputManager;

        private readonly BindableBool shuffle = new BindableBool(true);

        private double? lastSeekGameTime;
        private double? lastSeekAudioTargetTime;

        private int lastCurrentSecond = -1;
        private int lastTotalSecond = -1;
        private bool lastTrackRunning;

        [Resolved]
        private MusicController musicController { get; set; } = null!;

        [Resolved]
        private Bindable<WorkingBeatmap> beatmap { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private NowPlayingOverlay? nowPlayingOverlay { get; set; }

        /// <summary>
        /// Whether the bar is currently active (pure mode is entered).
        /// </summary>
        public bool Active { get; private set; }

        /// <summary>
        /// Whether the bar stays visible regardless of the pointer position.
        /// When false, the bar is only revealed while the pointer is in the bottom reveal zone or over the bar.
        /// </summary>
        public bool Pinned { get; private set; } = true;

        /// <summary>
        /// Whether the bar is currently visible on screen.
        /// </summary>
        public bool BarVisible { get; private set; }

        internal PureModeBarButton ShuffleButton { get; private set; } = null!;

        internal PureModeBarButton PreviousButton { get; private set; } = null!;

        internal PureModeBarButton PlayButton { get; private set; } = null!;

        internal PureModeBarButton NextButton { get; private set; } = null!;

        internal PureModeBarButton PlaylistButton { get; private set; } = null!;

        internal PureModeBarButton PinButton { get; private set; } = null!;

        internal ProgressBar SeekBar { get; private set; } = null!;

        public PureModePlayerBar()
        {
            RelativeSizeAxes = Axes.Both;
        }

        public override bool HandlePositionalInput => false;

        public override bool PropagatePositionalInputSubTree => Active && base.PropagatePositionalInputSubTree;

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                SeekBar = new SeekableProgressBar
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    Height = progress_height,
                    Y = progress_hidden_offset,
                    Alpha = 0,
                    OnSeek = onSeek,
                    OnCommit = onCommit,
                },
                buttonsFlow = new FillFlowContainer
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(button_spacing, 0),
                    Margin = new MarginPadding { Bottom = bar_bottom_margin },
                    Alpha = 0,
                    Y = hidden_offset,
                    Children = new Drawable[]
                    {
                        ShuffleButton = new PureModeBarButton(FontAwesome.Solid.Random, PureModeStrings.Shuffle, () => shuffle.Toggle()),
                        PreviousButton = new PureModeBarButton(FontAwesome.Solid.StepBackward, GlobalActionKeyBindingStrings.MusicPrev, () => musicController.PreviousTrack()),
                        PlayButton = new PureModeBarButton(FontAwesome.Solid.Play, GlobalActionKeyBindingStrings.MusicPlay, () => musicController.TogglePause(), progress_button_width, showLabel: true),
                        NextButton = new PureModeBarButton(FontAwesome.Solid.StepForward, GlobalActionKeyBindingStrings.MusicNext, () => musicController.NextTrack()),
                        PlaylistButton = new PureModeBarButton(FontAwesome.Solid.Bars, PureModeStrings.SongList, toggleNowPlaying),
                        PinButton = new PureModeBarButton(FontAwesome.Solid.Thumbtack, PureModeStrings.Pin, togglePinned)
                        {
                            Margin = new MarginPadding { Left = 10 },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            inputManager = GetContainingInputManager();

            shuffle.BindTo(musicController.Shuffle);
            shuffle.BindValueChanged(s => ShuffleButton.IsActive = s.NewValue, true);
            PinButton.IsActive = Pinned;

            beatmap.BindDisabledChanged(_ => Scheduler.AddOnce(updateEnabledStates));
            musicController.AllowTrackControl.BindValueChanged(_ => Scheduler.AddOnce(updateEnabledStates), true);
        }

        /// <summary>
        /// Shows the bar and starts accepting input. Called when pure mode is entered.
        /// </summary>
        public void Activate()
        {
            if (Active) return;

            Active = true;
            Pinned = true;
            PinButton.IsActive = true;
            pointerAwaySince = null;
            BarVisible = true;

            buttonsFlow.FadeIn(200, Easing.OutQuint);
            buttonsFlow.MoveToY(0, 300, Easing.OutQuint);
            SeekBar.FadeTo(idle_progress_alpha, 200, Easing.OutQuint);
            SeekBar.MoveToY(0, 300, Easing.OutQuint);
        }

        /// <summary>
        /// Hides the bar and stops accepting input. Called when pure mode is left.
        /// </summary>
        public void Deactivate()
        {
            if (!Active) return;

            Active = false;
            Pinned = true;
            PinButton.IsActive = true;
            pointerAwaySince = null;
            BarVisible = false;

            buttonsFlow.MoveToY(hidden_offset, 250, Easing.OutCubic);
            buttonsFlow.FadeOut(200, Easing.OutQuint);
            SeekBar.MoveToY(progress_hidden_offset, 300, Easing.OutQuint);
            SeekBar.FadeOut(200, Easing.OutQuint);
        }

        private void updateEnabledStates()
        {
            bool beatmapDisabled = beatmap.Disabled;
            bool trackControlDisabled = !musicController.AllowTrackControl.Value;

            PreviousButton.Enabled.Value = !beatmapDisabled && !trackControlDisabled;
            NextButton.Enabled.Value = !beatmapDisabled && !trackControlDisabled;
            PlaylistButton.Enabled.Value = !beatmapDisabled && !trackControlDisabled;
            PlayButton.Enabled.Value = !trackControlDisabled;
        }

        private void toggleNowPlaying()
        {
            nowPlayingOverlay?.ToggleVisibility();
        }

        private void togglePinned()
        {
            Pinned = !Pinned;
            PinButton.IsActive = Pinned;
            pointerAwaySince = null;
            updatePointerReveal();
        }

        private void setBarVisible(bool visible)
        {
            if (BarVisible == visible) return;

            BarVisible = visible;

            if (visible)
            {
                buttonsFlow.FadeIn(200, Easing.OutQuint);
                buttonsFlow.MoveToY(0, 300, Easing.OutQuint);
                SeekBar.MoveToY(0, 300, Easing.OutQuint);
            }
            else
            {
                buttonsFlow.MoveToY(hidden_offset, 250, Easing.OutCubic);
                buttonsFlow.FadeOut(200, Easing.OutQuint);
                SeekBar.MoveToY(progress_hidden_offset, 300, Easing.OutQuint);
            }
        }

        protected override void Update()
        {
            base.Update();

            if (!IsLoaded)
                return;

            float targetScale = DrawWidth > 0 ? Math.Clamp((DrawWidth - horizontal_reserve) / Math.Max(1, buttonsFlow.DrawWidth), 0.5f, 1f) : 1f;

            if (Math.Abs(buttonsFlow.Scale.X - targetScale) > 0.001f)
                buttonsFlow.Scale = new Vector2(targetScale);

            if (!Active)
                return;

            updatePlaybackDisplay();
            updatePointerReveal();
        }

        private void updatePlaybackDisplay()
        {
            var track = musicController.CurrentTrack;

            if (SeekBar.Seeking)
                return;

            if (!track.IsDummyDevice)
            {
                SeekBar.EndTime = track.Length;
                SeekBar.CurrentTime = track.CurrentTime;
                updatePlayPauseIcon(track.IsRunning);
                updateTimeText(track.CurrentTime, track.Length);
            }
            else
            {
                SeekBar.CurrentTime = 0;
                SeekBar.EndTime = 1;
                updatePlayPauseIcon(false);
                updateTimeText(0, 0);
            }
        }

        private void updatePlayPauseIcon(bool running)
        {
            if (lastTrackRunning == running)
                return;

            lastTrackRunning = running;
            PlayButton.Icon = running ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play;
        }

        private void updateTimeText(double currentMilliseconds, double totalMilliseconds)
        {
            int currentSecond = (int)Math.Floor(currentMilliseconds / 1000);
            int totalSecond = (int)Math.Floor(totalMilliseconds / 1000);

            if (currentSecond == lastCurrentSecond && totalSecond == lastTotalSecond)
                return;

            lastCurrentSecond = currentSecond;
            lastTotalSecond = totalSecond;

            PlayButton.Text = $@"{formatTime(currentSecond)} / {formatTime(totalSecond)}";
        }

        private static string formatTime(int seconds)
        {
            var time = TimeSpan.FromSeconds(seconds);
            return $@"{(int)time.TotalMinutes}:{time.Seconds:D2}";
        }

        private void updatePointerReveal()
        {
            if (Pinned)
            {
                pointerAwaySince = null;
                setBarVisible(true);
                return;
            }

            Vector2 mousePosition = inputManager?.CurrentState.Mouse.Position ?? Vector2.Zero;

            bool pointerNearBottom = ToLocalSpace(mousePosition).Y >= DrawHeight - reveal_zone_height;
            bool pointerOverBar = BarVisible && (buttonsFlow.ScreenSpaceDrawQuad.Contains(mousePosition) || SeekBar.ScreenSpaceDrawQuad.Contains(mousePosition));

            if (pointerNearBottom || pointerOverBar)
            {
                pointerAwaySince = null;
                setBarVisible(true);
                return;
            }

            if (!BarVisible)
                return;

            pointerAwaySince ??= Time.Current;

            if (Time.Current - pointerAwaySince >= reveal_grace_period)
                setBarVisible(false);
        }

        private void onSeek(double progress)
        {
            if (!musicController.IsPlaying || lastSeekGameTime == null || Time.Current - lastSeekGameTime > NowPlayingOverlay.TRACK_DRAG_SEEK_DEBOUNCE)
            {
                musicController.SeekTo(progress);
                lastSeekGameTime = Time.Current;
                lastSeekAudioTargetTime = progress;
            }
        }

        private void onCommit(double progress)
        {
            // avoid a second seek to the same location, which could occur when using keyboard navigation from `OnSeek` and subsequent `OnCommit` calls.
            if (progress != lastSeekAudioTargetTime)
                musicController.SeekTo(progress);

            lastSeekGameTime = null;
            lastSeekAudioTargetTime = null;
        }

        private partial class SeekableProgressBar : ProgressBar
        {
            private const float idle_alpha = idle_progress_alpha;

            public override bool HandleNonPositionalInput => IsHovered;

            public SeekableProgressBar()
                : base(true)
            {
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                var colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);
                FillColour = colourProvider.Highlight1;
                BackgroundColour = colourProvider.Light4.Opacity(0.5f);
            }

            protected override bool OnHover(HoverEvent e)
            {
                this.ResizeHeightTo(progress_height_hover, 300, Easing.OutQuint);
                this.FadeTo(1f, 300, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                this.ResizeHeightTo(progress_height, 300, Easing.OutQuint);
                this.FadeTo(idle_alpha, 300, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
