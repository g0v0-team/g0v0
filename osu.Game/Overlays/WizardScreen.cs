// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

#nullable disable

using System;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Overlays
{
    public enum WizardScreenLayout
    {
        /// <summary>
        /// The logo sits in a slim band above a rounded content panel.
        /// </summary>
        Normal,

        /// <summary>
        /// The logo takes up most of the screen and the content is laid out below it.
        /// </summary>
        Large
    }

    public abstract partial class WizardScreen : Screen
    {
        private const float offset = 100;
        private const float spacing = 20;

        /// <summary>
        /// The fraction of the screen height reserved for the logo above a <see cref="WizardScreenLayout.Normal"/> screen's panel.
        /// </summary>
        public const float LOGO_AREA_RATIO = 0.15f;

        protected FillFlowContainer Content { get; private set; }

        protected const float CONTENT_FONT_SIZE = 16;

        protected const float CONTENT_PADDING = 30;

        protected const float HEADER_FONT_SIZE = 24;

        /// <summary>
        /// How this screen is laid out within the wizard.
        /// </summary>
        public virtual WizardScreenLayout Layout => WizardScreenLayout.Normal;

        /// <summary>
        /// Whether the wizard's footer should show its next button while this screen is displayed.
        /// </summary>
        public virtual bool ShowNextButton => true;

        /// <summary>
        /// Whether the user is allowed to proceed past this screen.
        /// </summary>
        public virtual bool CanProceed => true;

        /// <summary>
        /// Invoked whenever <see cref="CanProceed"/> may have changed.
        /// </summary>
        public event Action ProceedStateChanged;

        /// <summary>
        /// Invoked when this screen asks the wizard to finish.
        /// </summary>
        public event Action FinishRequested;

        /// <summary>
        /// Invoked when this screen asks the game to restart.
        /// </summary>
        public event Action RestartRequested;

        /// <summary>
        /// Invoked when this screen asks the wizard to display another screen on top of itself.
        /// </summary>
        public event Action<WizardScreen> SubScreenRequested;

        protected void NotifyProceedStateChanged() => ProceedStateChanged?.Invoke();

        protected void RequestFinish() => FinishRequested?.Invoke();

        protected void RequestRestart() => RestartRequested?.Invoke();

        protected void RequestSubScreen(WizardScreen screen) => SubScreenRequested?.Invoke(screen);

        [Resolved]
        protected OverlayColourProvider OverlayColourProvider { get; private set; }

        [BackgroundDependencyLoader]
        private void load()
        {
            Content = new FillFlowContainer
            {
                Spacing = new Vector2(spacing),
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
            };

            InternalChild = CreateLayout();
        }

        /// <summary>
        /// Creates the layout hosting <see cref="Content"/>.
        /// </summary>
        protected virtual Drawable CreateLayout()
        {
            var panel = new InputBlockingContainer
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 14,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = OverlayColourProvider.Background6,
                    },
                    new OsuScrollContainer(Direction.Vertical)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = false,
                        Child = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Horizontal = CONTENT_PADDING, Vertical = 20 },
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = this.GetLocalisableDescription(),
                                    Font = OsuFont.UI.With(size: HEADER_FONT_SIZE),
                                    Colour = OverlayColourProvider.Light1,
                                },
                                new Container
                                {
                                    Y = HEADER_FONT_SIZE + spacing,
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Child = Content,
                                }
                            }
                        },
                    },
                },
            };

            return new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(minSize: 640, maxSize: 800),
                    new Dimension(),
                },
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.Relative, LOGO_AREA_RATIO),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        Empty(),
                        Empty(),
                        Empty(),
                    },
                    new Drawable[]
                    {
                        Empty(),
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Bottom = 20 },
                            Child = panel,
                        },
                        Empty(),
                    },
                },
            };
        }

        /// <summary>
        /// Creates a layout for a <see cref="WizardScreenLayout.Large"/> screen, where the content is anchored near the bottom.
        /// </summary>
        protected Drawable CreateLargeLayout()
        {
            return new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(minSize: 640, maxSize: 800),
                    new Dimension(),
                },
                RowDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        Empty(),
                        Empty(),
                        Empty(),
                    },
                    new Drawable[]
                    {
                        Empty(),
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Bottom = 100, Horizontal = CONTENT_PADDING },
                            Child = Content,
                        },
                        Empty(),
                    },
                },
            };
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            this
                .FadeInFromZero(100)
                .MoveToX(offset)
                .MoveToX(0, 500, Easing.OutQuint);
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            this
                .FadeInFromZero(100)
                .MoveToX(0, 500, Easing.OutQuint);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            this
                .FadeOut(100)
                .MoveToX(offset, 500, Easing.OutQuint);

            return base.OnExiting(e);
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            this
                .FadeOut(100)
                .MoveToX(-offset, 500, Easing.OutQuint);

            base.OnSuspending(e);
        }

        public virtual LocalisableString? NextStepText => null;
    }
}
