// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A side rail surface with an accent blade, header and scrollable content area.
    /// </summary>
    public partial class GlassRail : CompositeDrawable
    {
        public LocalisableString Title { get; set; } = string.Empty;

        public LocalisableString Meta { get; set; } = string.Empty;

        public Drawable? HeaderAction { get; set; }

        public float PanelRadius { get; set; } = GlassMetrics.RADIUS_PANEL;

        public MarginPadding ContentPadding { get; set; } = new MarginPadding(GlassMetrics.PANEL_PADDING);

        public Color4 BladeColour { get; set; } = GlassTheme.CYAN;

        public bool ShowBlade { get; set; } = true;

        public bool Skewed { get; set; }

        internal bool ClipContent { get; init; } = true;

        public Action? BackAction { get; set; }

        /// <summary>
        /// Content shown below the rail header.
        /// </summary>
        public Container<Drawable> Content { get; }

        public GlassRail()
        {
            RelativeSizeAxes = Axes.Both;
            Content = new Container<Drawable>
            {
                RelativeSizeAxes = Axes.Both,
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var panel = new GlassPanel
            {
                RelativeSizeAxes = Axes.Both,
                PanelRadius = PanelRadius,
                ContentPadding = ContentPadding,
                ShowBlade = ShowBlade,
                BladeColour = BladeColour,
                UseRailGradient = true,
                ShowShadow = true,
                ClipContent = ClipContent,
            };

            panel.Content.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                },
                ColumnDimensions = new[]
                {
                    new Dimension(),
                },
                Shear = Skewed ? GlassTheme.SHEAR : Vector2.Zero,
                Content = new[]
                {
                    new Drawable[]
                    {
                        new GlassSectionHeader
                        {
                            Title = Title,
                            Meta = Meta,
                            Trailing = HeaderAction,
                        },
                    },
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Top = 10 },
                            Child = Content,
                        },
                    },
                },
            });

            if (Skewed)
                panel.Shear = GlassTheme.PANEL_SHEAR;

            InternalChild = panel;
        }
    }
}
