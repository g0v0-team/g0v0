// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// The bottom-right hold-to-confirm button used to enter and leave pure mode on the main menu.
    /// </summary>
    public partial class PureModeHoldButton : CompositeDrawable, IKeyBindingHandler<GlobalAction>
    {
        /// <summary>
        /// Invoked when a hold completes.
        /// </summary>
        public Action? Toggle;

        /// <summary>
        /// Invoked when the back action asks to leave pure mode without holding the button.
        /// </summary>
        public Action? ExitRequested;

        private const float button_size = 60;
        private const float corner_margin = 24;
        private const float proximity_range = 160;

        private readonly HoldButton button;

        private InputManager? inputManager;
        private Bindable<bool>? touchActive;

        private bool enabled;
        private bool active;

        /// <summary>
        /// Whether the button is available to the user. Disabled when pure mode is unavailable (e.g. legacy main menu).
        /// </summary>
        public bool Enabled
        {
            get => enabled;
            set
            {
                if (enabled == value) return;

                enabled = value;

                if (!enabled)
                    Alpha = 0;
            }
        }

        /// <summary>
        /// Whether pure mode is currently active.
        /// </summary>
        public bool Active
        {
            get => active;
            set
            {
                if (active == value) return;

                active = value;
                button.UpdateState(active);
            }
        }

        public PureModeHoldButton()
        {
            RelativeSizeAxes = Axes.Both;
            AlwaysPresent = true;
            Alpha = 0;

            InternalChild = button = new HoldButton
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Margin = new MarginPadding(corner_margin),
                Size = new Vector2(button_size),
                Action = () => Toggle?.Invoke(),
            };
        }

        public override bool PropagatePositionalInputSubTree => enabled && Alpha > 0.01f;

        public override bool HandlePositionalInput => false;

        internal Drawable Button => button;

        [BackgroundDependencyLoader]
        private void load(SessionStatics sessionStatics)
        {
            touchActive = sessionStatics.GetBindable<bool>(Static.TouchInputActive);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            inputManager = GetContainingInputManager();
        }

        protected override void Update()
        {
            base.Update();

            if (!enabled)
            {
                Alpha = 0;
                return;
            }

            if (inputManager == null)
                return;

            float target;

            if (button.Progress.Value > 0 || button.IsHovered)
                target = 1;
            else if (touchActive?.Value == true)
                target = 0.5f;
            else
            {
                Vector2 mousePosition = inputManager.CurrentState.Mouse.Position;
                float distance = Vector2.Distance(mousePosition, button.ScreenSpaceDrawQuad.Centre);
                target = Math.Clamp(1 - distance / proximity_range, 0, 1);
            }

            // Mirrors the smooth proximity fade used by the in-game hold-to-quit button.
            Alpha = Interpolation.ValueAt(Math.Clamp(Clock.ElapsedFrameTime, 0, 200), Alpha, target, 0, 200, Easing.OutQuint);
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat || !enabled)
                return false;

            if (e.Action == GlobalAction.Back && active)
            {
                ExitRequested?.Invoke();
                return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private partial class HoldButton : HoldToConfirmContainer, IHasTooltip
        {
            protected override bool AllowMultipleFires => true;

            public LocalisableString TooltipText { get; set; }

            private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

            private SpriteIcon icon = null!;
            private CircularProgress progressRing = null!;

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                Child = new CircularContainer
                {
                    Masking = true,
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colours.Gray1,
                            Alpha = 0.5f,
                        },
                        progressRing = new CircularProgress
                        {
                            RelativeSizeAxes = Axes.Both,
                            InnerRadius = 1,
                            Colour = colourProvider.Highlight1,
                        },
                        new Circle
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            RelativeSizeAxes = Axes.Both,
                            Colour = colours.Gray1,
                            Size = new Vector2(0.9f),
                        },
                        icon = new SpriteIcon
                        {
                            Shadow = false,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Size = new Vector2(16),
                            Icon = FontAwesome.Solid.Eye,
                        },
                    }
                };

                UpdateState(false);
            }

            public void UpdateState(bool pureModeActive)
            {
                if (icon != null)
                    icon.Icon = pureModeActive ? FontAwesome.Solid.EyeSlash : FontAwesome.Solid.Eye;

                TooltipText = pureModeActive ? PureModeStrings.HoldToExit : PureModeStrings.HoldToEnter;
            }

            protected override void Update()
            {
                base.Update();
                progressRing.Progress = Progress.Value;
                icon.Scale = new Vector2(1 + (float)Progress.Value * 0.2f);
            }

            protected override void Confirm()
            {
                base.Confirm();

                // reset so the next hold starts from zero (AllowMultipleFires is enabled).
                AbortConfirm();
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                // Wait for a previous confirm or abort animation to settle before starting a new hold to avoid accidental double toggles.
                if (Progress.Value <= 0 && e.CurrentState.Mouse.Buttons.Count() == 1)
                    BeginConfirm();

                return true;
            }

            protected override void OnMouseUp(MouseUpEvent e)
            {
                if (!e.HasAnyButtonPressed)
                    AbortConfirm();
            }
        }
    }
}
