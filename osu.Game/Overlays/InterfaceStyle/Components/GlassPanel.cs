// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A translucent rounded panel used as the base surface of the glass interface.
    /// </summary>
    public partial class GlassPanel : CompositeDrawable
    {
        public float PanelRadius { get; set; } = GlassMetrics.RADIUS_PANEL;

        public MarginPadding ContentPadding { get; set; } = new MarginPadding(GlassMetrics.PANEL_PADDING);

        public bool ShowShadow { get; set; } = true;

        internal bool ClipContent { get; init; } = true;

        /// <summary>
        /// Whether to show the accent blade along the left edge of the panel.
        /// </summary>
        public bool ShowBlade { get; set; }

        public Color4 BladeColour { get; set; } = GlassTheme.CYAN;

        /// <summary>
        /// When set, the panel uses the side rail gradient instead of the default card gradient.
        /// </summary>
        public bool UseRailGradient { get; set; }

        public ColourInfo SurfaceColour { get; set; } = GlassTheme.SurfaceGradient;

        /// <summary>
        /// Content of the panel, padded by <see cref="ContentPadding"/>.
        /// </summary>
        public Container<Drawable> Content { get; }

        public GlassPanel()
        {
            Content = new Container<Drawable>
            {
                RelativeSizeAxes = Axes.Both,
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var surfaceChildren = new System.Collections.Generic.List<Drawable>
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = UseRailGradient ? GlassTheme.RailGradient : SurfaceColour,
                },
            };

            if (ClipContent)
                surfaceChildren.Add(Content);

            if (ShowBlade)
            {
                surfaceChildren.Add(new Box
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    RelativeSizeAxes = Axes.Y,
                    Width = GlassMetrics.BLADE_THICKNESS,
                    Colour = GlassTheme.BladeGradient(BladeColour),
                });
            }

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = PanelRadius,
                BorderThickness = GlassMetrics.BORDER_THICKNESS,
                BorderColour = GlassTheme.BORDER,
                EdgeEffect = ShowShadow
                    ? new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Radius = 10,
                        Offset = new osuTK.Vector2(0, 2),
                        Colour = GlassTheme.SHADOW,
                    }
                    : default,
                Children = surfaceChildren,
            };

            Content.Padding = ContentPadding;

            if (!ClipContent)
                AddInternal(Content);
        }
    }
}
