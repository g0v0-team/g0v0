// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics.Cursor;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    internal partial class GlassMarquee : MarqueeContainer, IHasTooltip
    {
        private LocalisableString text;

        public LocalisableString Text
        {
            get => text;
            set
            {
                if (text.Equals(value))
                    return;

                text = value;
                CreateContent = createText;
            }
        }

        public LocalisableString TooltipText => Text;

        public float TextSize { get; init; } = 14;

        public FontWeight Weight { get; init; } = FontWeight.Bold;

        public Color4 TextColour { get; init; } = GlassTheme.INK;

        public GlassMarquee()
        {
            Masking = true;
            CreateContent = createText;
        }

        private OsuSpriteText createText() => new OsuSpriteText
        {
            Text = text,
            Font = GlassTheme.Font(TextSize, Weight),
            Colour = TextColour,
            Shadow = false,
        };
    }
}
