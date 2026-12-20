// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A panel or rail heading with an optional meta label, trailing action and divider.
    /// </summary>
    public partial class GlassSectionHeader : CompositeDrawable
    {
        private LocalisableString title = string.Empty;
        private LocalisableString meta = string.Empty;

        public LocalisableString Title
        {
            get => title;
            set
            {
                title = value;
                if (titleText != null)
                    titleText.Text = value;
            }
        }

        public LocalisableString Meta
        {
            get => meta;
            set
            {
                meta = value;
                if (metaText != null)
                {
                    metaText.Text = value;
                    metaText.Alpha = string.IsNullOrEmpty(value.ToString()) ? 0 : 1;
                }
            }
        }

        public Drawable? Trailing { get; set; }

        public bool ShowDivider { get; set; } = true;

        private readonly OsuSpriteText titleText;
        private readonly OsuSpriteText metaText;
        private readonly Container trailingContainer;
        private readonly Box divider;

        public GlassSectionHeader()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 9),
                Children = new Drawable[]
                {
                    new GridContainer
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
                            new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(8, 0),
                                    Children = new Drawable[]
                                    {
                                        titleText = new OsuSpriteText
                                        {
                                            Shadow = false,
                                            Font = GlassTheme.Font(15, FontWeight.Bold),
                                            Colour = GlassTheme.INK,
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                        },
                                        metaText = new OsuSpriteText
                                        {
                                            Shadow = false,
                                            Font = GlassTheme.Font(12, FontWeight.SemiBold),
                                            Colour = GlassTheme.INK_SECONDARY,
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                        },
                                    },
                                },
                                Empty(),
                                trailingContainer = new Container
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                },
                            },
                        },
                    },
                    divider = new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Colour = GlassTheme.DIVIDER,
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            titleText.Text = title;
            metaText.Text = meta;
            metaText.Alpha = string.IsNullOrEmpty(meta.ToString()) ? 0 : 1;
            divider.Alpha = ShowDivider ? 1 : 0;

            if (Trailing != null)
                trailingContainer.Add(Trailing);
        }
    }
}
