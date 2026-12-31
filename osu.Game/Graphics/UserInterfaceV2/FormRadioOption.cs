// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Graphics.UserInterfaceV2
{
    /// <summary>
    /// A single option of a <see cref="FormRadioGroup{T}"/>.
    /// </summary>
    public partial class FormRadioOption<T> : ClickableContainer
    {
        private const float icon_area_width = 26;
        private const float horizontal_padding = 12;
        private const float vertical_padding = 10;

        /// <summary>
        /// The value this option represents.
        /// </summary>
        public T Value { get; init; } = default!;

        /// <summary>
        /// The title shown for this option. Required.
        /// </summary>
        public required LocalisableString Title { get; init; }

        /// <summary>
        /// An optional description shown below the title.
        /// </summary>
        public LocalisableString Description { get; init; }

        private bool selected;

        /// <summary>
        /// Whether this option is currently selected.
        /// </summary>
        public bool Selected
        {
            get => selected;
            internal set
            {
                if (selected == value)
                    return;

                selected = value;

                if (IsLoaded)
                    updateState();
            }
        }

        private bool ready;
        private FormControlBackground background = null!;
        private SpriteIcon checkIcon = null!;
        private OsuSpriteText titleText = null!;
        private OsuTextFlowContainer descriptionText = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public FormRadioOption()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                background = new FormControlBackground(),
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding
                    {
                        Left = horizontal_padding,
                        Right = horizontal_padding,
                        Vertical = vertical_padding,
                    },
                    Child = new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, icon_area_width),
                            new Dimension(),
                        },
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                checkIcon = new SpriteIcon
                                {
                                    Anchor = Anchor.TopLeft,
                                    Origin = Anchor.TopLeft,
                                    Size = new Vector2(16),
                                    Icon = FontAwesome.Solid.Check,
                                    Margin = new MarginPadding { Top = 2 },
                                    Alpha = 0,
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 3),
                                    Children = new Drawable[]
                                    {
                                        titleText = new OsuSpriteText
                                        {
                                            Text = Title,
                                            Font = OsuFont.UI.With(size: 15, weight: FontWeight.SemiBold),
                                        },
                                        descriptionText = new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 12))
                                        {
                                            Text = Description,
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };

            Enabled.BindValueChanged(_ => updateState());
            ready = true;
            updateState();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            colourProvider.ColoursChanged += updateState;
            updateState();
            background.FinishTransforms(true);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && LoadState >= LoadState.Ready)
                colourProvider.ColoursChanged -= updateState;

            base.Dispose(isDisposing);
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            base.OnHoverLost(e);
            updateState();
        }

        protected override bool OnClick(ClickEvent e)
        {
            bool handled = base.OnClick(e);

            if (Enabled.Value)
                background.FlashOnCommit();

            return handled;
        }

        private void updateState()
        {
            if (!ready)
                return;

            background.VisualStyle = !Enabled.Value
                ? VisualStyle.Disabled
                : selected
                    ? VisualStyle.Focused
                    : IsHovered
                        ? VisualStyle.Hovered
                        : VisualStyle.Normal;

            checkIcon.FadeTo(selected ? 1 : 0, 150, Easing.OutQuint);
            checkIcon.Colour = colourProvider.Highlight1;

            Colour4 contentColour = Enabled.Value ? colourProvider.Content1 : colourProvider.Background1;

            titleText.Colour = contentColour;
            descriptionText.Colour = Enabled.Value ? colourProvider.Light3 : colourProvider.Background2;
        }
    }
}
