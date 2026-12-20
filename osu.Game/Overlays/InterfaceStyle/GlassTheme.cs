// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle
{
    /// <summary>
    /// Accent colours available to the glass interface. Each palette matches the play colour presets of the design.
    /// </summary>
    public enum GlassAccent
    {
        Blue,
        Green,
        Amber,
        Pink,
        Purple,
    }

    /// <summary>
    /// Tokens of the light glass interface design language.
    /// </summary>
    public static class GlassTheme
    {
        public const float SHEAR_AMOUNT = 0.2f;

        /// <summary>
        /// The counter-shear applied to content inside a glass panel so it remains upright.
        /// </summary>
        public static readonly Vector2 SHEAR = new Vector2(-SHEAR_AMOUNT, 0);

        /// <summary>
        /// The shear applied to glass panels. In osu!framework a positive X shear leans the bottom
        /// to the left, matching the design's CSS skewX(-11.31deg).
        /// </summary>
        public static readonly Vector2 PANEL_SHEAR = new Vector2(SHEAR_AMOUNT, 0);

        #region Ink and surfaces

        public static readonly Color4 INK = Color4Extensions.FromHex(@"22354D");
        public static readonly Color4 INK_SECONDARY = Color4Extensions.FromHex(@"4E6A85");
        public static readonly Color4 INK_MUTED = Color4Extensions.FromHex(@"5A7590");
        public static readonly Color4 INK_FAINT = Color4Extensions.FromHex(@"6B8399");

        public static readonly Color4 WHITE = Color4.White;
        public static readonly Color4 BORDER = Color4.White.Opacity(0.95f);

        public static Color4 InkOpacity(float alpha) => INK.Opacity(alpha);

        public static readonly Color4 BORDER_SOFT = InkOpacity(0.08f);
        public static readonly Color4 BORDER_STRONG = InkOpacity(0.16f);
        public static readonly Color4 DIVIDER = InkOpacity(0.1f);
        public static readonly Color4 HOVER = InkOpacity(0.08f);
        public static readonly Color4 PRESSED = InkOpacity(0.14f);

        public static readonly Color4 SURFACE_TOP = Color4.White.Opacity(0.97f);
        public static readonly Color4 SURFACE_MID = Color4Extensions.FromHex(@"F0F7FD").Opacity(0.94f);
        public static readonly Color4 SURFACE_BOTTOM = Color4Extensions.FromHex(@"E2F0FA").Opacity(0.86f);
        public static readonly Color4 SURFACE_SOLID = Color4Extensions.FromHex(@"F8FCFF").Opacity(0.92f);

        public static readonly Color4 SHADOW = Color4Extensions.FromHex(@"142846").Opacity(0.2f);
        public static readonly Color4 SHADOW_SOFT = Color4Extensions.FromHex(@"142846").Opacity(0.12f);

        public static readonly Color4 BACKDROP_WASH_TOP = Color4.White.Opacity(0.2f);
        public static readonly Color4 BACKDROP_WASH_BOTTOM = Color4Extensions.FromHex(@"EBF4FC").Opacity(0.35f);

        #endregion

        #region Status and semantic colours

        public static readonly Color4 CYAN = Color4Extensions.FromHex(@"66CCFF");
        public static readonly Color4 CYAN_LIGHT = Color4Extensions.FromHex(@"A6E0FF");
        public static readonly Color4 CYAN_DARK = Color4Extensions.FromHex(@"2F8FCC");

        public static readonly Color4 SUCCESS = Color4Extensions.FromHex(@"3FBF68");
        public static readonly Color4 SUCCESS_DARK = Color4Extensions.FromHex(@"2A9450");

        public static readonly Color4 WARNING = Color4Extensions.FromHex(@"FFCC22");
        public static readonly Color4 WARNING_DARK = Color4Extensions.FromHex(@"E69A00");

        public static readonly Color4 DANGER = Color4Extensions.FromHex(@"F0508C");
        public static readonly Color4 DANGER_DARK = Color4Extensions.FromHex(@"D93A78");
        public static readonly Color4 DANGER_LIGHT = Color4Extensions.FromHex(@"FF66AB");
        public static readonly Color4 FAIL_SURFACE = Color4Extensions.FromHex(@"F6E6EE").Opacity(0.95f);

        public static readonly Color4 PURPLE = Color4Extensions.FromHex(@"7047EB");
        public static readonly Color4 PURPLE_LIGHT = Color4Extensions.FromHex(@"B399FF");

        #endregion

        #region Gradients

        public static ColourInfo SurfaceGradient => ColourInfo.GradientHorizontal(SURFACE_TOP, SURFACE_BOTTOM);

        public static ColourInfo RailGradient => ColourInfo.GradientHorizontal(SURFACE_TOP, SURFACE_BOTTOM);

        public static ColourInfo BackdropWash => ColourInfo.GradientVertical(BACKDROP_WASH_TOP, BACKDROP_WASH_BOTTOM);

        public static ColourInfo AccentGradient(GlassAccent accent)
        {
            var colours = GetAccent(accent);
            return ColourInfo.GradientHorizontal(colours.Dark, colours.Base);
        }

        public static ColourInfo BladeGradient(Color4 colour) => ColourInfo.GradientVertical(colour, colour.Opacity(0));

        #endregion

        #region Accent palettes

        public static GlassAccentColours GetAccent(GlassAccent accent)
        {
            switch (accent)
            {
                case GlassAccent.Green:
                    return new GlassAccentColours(Color4Extensions.FromHex(@"3E8F62"), Color4Extensions.FromHex(@"5AAE7E"), Color4Extensions.FromHex(@"8FD4AC"), Color4.White);

                case GlassAccent.Amber:
                    return new GlassAccentColours(Color4Extensions.FromHex(@"E69A00"), Color4Extensions.FromHex(@"FFCC22"), Color4Extensions.FromHex(@"FFE27A"), INK);

                case GlassAccent.Pink:
                    return new GlassAccentColours(Color4Extensions.FromHex(@"DE31AE"), Color4Extensions.FromHex(@"F04FC0"), Color4Extensions.FromHex(@"FF86DD"), Color4.White);

                case GlassAccent.Purple:
                    return new GlassAccentColours(Color4Extensions.FromHex(@"7047EB"), Color4Extensions.FromHex(@"8C66FF"), Color4Extensions.FromHex(@"B399FF"), Color4.White);

                default:
                    return new GlassAccentColours(CYAN_DARK, Color4Extensions.FromHex(@"47B4EB"), CYAN, Color4.White);
            }
        }

        #endregion

        #region Typography

        public static FontUsage Font(float size, FontWeight weight = FontWeight.Medium) => OsuFont.GetFont(Typeface.Figtree, size, weight);

        public static FontUsage NumericFont(float size, FontWeight weight = FontWeight.SemiBold) => OsuFont.Numeric.With(size: size, weight: weight);

        #endregion
    }

    /// <summary>
    /// Colours of a <see cref="GlassAccent"/> palette.
    /// </summary>
    public readonly struct GlassAccentColours
    {
        public readonly Color4 Dark;
        public readonly Color4 Base;
        public readonly Color4 Light;
        public readonly Color4 OnAccent;

        public GlassAccentColours(Color4 dark, Color4 @base, Color4 light, Color4 onAccent)
        {
            Dark = dark;
            Base = @base;
            Light = light;
            OnAccent = onAccent;
        }
    }
}
