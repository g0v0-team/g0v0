// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    public enum GlassModBadgeCategory
    {
        DifficultyReduction,
        DifficultyIncrease,
        Conversion,
        Automation,
        Neutral,
    }

    public enum GlassModBadgeSize
    {
        Small,
        Medium,
        Large,
    }

    /// <summary>
    /// A sheared abbreviation badge for mods, matching the category colours of the design.
    /// </summary>
    public partial class GlassModBadge : CompositeDrawable
    {
        private LocalisableString text = string.Empty;

        public LocalisableString Text
        {
            get => text;
            set
            {
                text = value;
                if (textSprite != null)
                    textSprite.Text = value;
            }
        }

        public GlassModBadgeCategory Category { get; set; } = GlassModBadgeCategory.Neutral;

        public GlassModBadgeSize BadgeSize { get; set; } = GlassModBadgeSize.Small;

        private readonly Container inner;
        private readonly Box background;
        private readonly OsuSpriteText textSprite;

        public GlassModBadge()
        {
            AutoSizeAxes = Axes.X;
            Height = 18;

            InternalChild = inner = new Container
            {
                AutoSizeAxes = Axes.X,
                Height = 18,
                Shear = GlassTheme.PANEL_SHEAR,
                Masking = true,
                CornerRadius = GlassMetrics.RADIUS_BADGE,
                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    textSprite = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Shear = GlassTheme.SHEAR,
                        Shadow = false,
                        Font = GlassTheme.Font(11, FontWeight.Bold),
                        Padding = new MarginPadding { Horizontal = 8, Vertical = 2 },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            apply();
        }

        private void apply()
        {
            float height;
            float fontSize;
            float padH;

            switch (BadgeSize)
            {
                case GlassModBadgeSize.Large:
                    height = 28;
                    fontSize = 14;
                    padH = 10;
                    break;

                case GlassModBadgeSize.Medium:
                    height = 22;
                    fontSize = 12;
                    padH = 9;
                    break;

                default:
                    height = 18;
                    fontSize = 11;
                    padH = 8;
                    break;
            }

            Height = height;
            inner.Height = height;
            textSprite.Font = GlassTheme.Font(fontSize, FontWeight.Bold);
            textSprite.Padding = new MarginPadding { Horizontal = padH, Vertical = 2 };
            textSprite.Text = text;

            Color4 colour;
            Color4 foreground;

            switch (Category)
            {
                case GlassModBadgeCategory.DifficultyReduction:
                    colour = GlassTheme.SUCCESS_DARK;
                    foreground = Color4.White;
                    break;

                case GlassModBadgeCategory.DifficultyIncrease:
                    colour = GlassTheme.DANGER_DARK;
                    foreground = Color4.White;
                    break;

                case GlassModBadgeCategory.Conversion:
                    colour = GlassTheme.PURPLE;
                    foreground = Color4.White;
                    break;

                case GlassModBadgeCategory.Automation:
                    colour = GlassTheme.CYAN_DARK;
                    foreground = Color4.White;
                    break;

                default:
                    colour = GlassTheme.INK.Opacity(0.08f);
                    foreground = GlassTheme.INK_SECONDARY;
                    break;
            }

            background.Colour = colour;
            textSprite.Colour = foreground;
        }
    }
}
