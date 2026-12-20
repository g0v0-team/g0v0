// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A non-interactive wash layer which lightens the underlying background artwork for glass screens.
    /// </summary>
    public partial class GlassBackgroundWash : CompositeDrawable
    {
        public float WashAlpha
        {
            get => wash.Alpha;
            set => wash.Alpha = value;
        }

        private readonly Box wash;

        public GlassBackgroundWash()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                wash = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = GlassTheme.BackdropWash,
                },
            };
        }
    }
}
