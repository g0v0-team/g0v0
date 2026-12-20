// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    internal partial class GlassSearchTextBox : OsuTextBox
    {
        protected override void LoadComplete()
        {
            base.LoadComplete();
            BackgroundUnfocused = GlassTheme.HOVER;
            BackgroundFocused = GlassTheme.SURFACE_SOLID;
            BackgroundCommit = BorderColour = GlassTheme.CYAN;
            Placeholder.Colour = GlassTheme.INK_SECONDARY;
        }

        protected override SpriteText CreatePlaceholder() => new OsuSpriteText { Shadow = false };

        protected override Drawable GetDrawableCharacter(char c) => new OsuSpriteText
        {
            Text = c.ToString(),
            Font = GlassTheme.Font(FontSize),
            Colour = GlassTheme.INK,
            Shadow = false,
        };
    }
}
