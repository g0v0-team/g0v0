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
    /// A form-styled collapsible section with a header (icon, title, description) and arbitrary content.
    /// </summary>
    public partial class FormAccordion : CompositeDrawable
    {
        private const float header_padding = 14;
        private const float content_spacing = 10;

        /// <summary>
        /// The title shown in the header. Required.
        /// </summary>
        public required LocalisableString Title { get; init; }

        /// <summary>
        /// An optional description shown below the title.
        /// </summary>
        public LocalisableString Description { get; init; }

        /// <summary>
        /// An optional icon shown to the left of the title.
        /// </summary>
        public IconUsage? Icon { get; init; }

        /// <summary>
        /// Controls whether the collapsible content is shown.
        /// </summary>
        public bool Expanded
        {
            get => expanded;
            set
            {
                if (expanded == value)
                    return;

                expanded = value;

                if (IsLoaded)
                    updateExpandedState();
            }
        }

        /// <summary>
        /// The content shown while expanded.
        /// </summary>
        public FillFlowContainer Content { get; }

        private bool expanded;

        private FormControlBackground background = null!;
        private Container body = null!;
        private SpriteIcon chevron = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public FormAccordion()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            AutoSizeEasing = Easing.OutQuint;
            AutoSizeDuration = 300;
            Masking = true;

            Content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, content_spacing),
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            SpriteIcon? iconSprite = null;

            var headerGrid = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable?[]
                    {
                        Icon.HasValue
                            ? iconSprite = new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(20),
                                Icon = Icon.Value,
                                Margin = new MarginPadding { Right = 12 },
                            }
                            : Empty(),
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 3),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = Title,
                                    Font = OsuFont.UI.With(size: 17, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                },
                                new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 13))
                                {
                                    Text = Description,
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Colour = colourProvider.Light3,
                                },
                            },
                        },
                        chevron = new SpriteIcon
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Size = new Vector2(14),
                            Icon = FontAwesome.Solid.ChevronDown,
                            Colour = colourProvider.Light2,
                            Margin = new MarginPadding { Left = 10 },
                        },
                    },
                },
            };

            iconSprite?.Colour = colourProvider.Light1;

            InternalChildren = new Drawable[]
            {
                background = new FormControlBackground(),
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        new ClickableContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding(header_padding),
                            Action = toggle,
                            Child = headerGrid,
                        },
                        body = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding
                            {
                                Left = header_padding,
                                Right = header_padding,
                                Bottom = header_padding,
                            },
                            Child = Content,
                        },
                    },
                },
            };

            updateExpandedState(false);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            colourProvider.ColoursChanged += updateColours;
            updateColours();
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && LoadState >= LoadState.Ready)
                colourProvider.ColoursChanged -= updateColours;

            base.Dispose(isDisposing);
        }

        private void toggle() => Expanded = !Expanded;

        private void updateExpandedState(bool animate = true)
        {
            body.BypassAutoSizeAxes = expanded ? Axes.None : Axes.Y;

            if (animate)
                Content.FadeTo(expanded ? 1 : 0, 300, Easing.OutQuint);
            else
                Content.Alpha = expanded ? 1 : 0;

            chevron.ScaleTo(expanded ? new Vector2(1f, -1f) : Vector2.One, 300, Easing.OutQuint);
        }

        private void updateColours()
        {
            chevron.Colour = colourProvider.Light2;
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.VisualStyle = VisualStyle.Hovered;
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.VisualStyle = VisualStyle.Normal;
            base.OnHoverLost(e);
        }
    }
}
