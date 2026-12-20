// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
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
    public enum GlassChipStyle
    {
        Neutral,
        Accent,
        Success,
        Warning,
        Danger,
    }

    /// <summary>
    /// A compact label pill used for statuses and counts.
    /// </summary>
    public partial class GlassChip : CompositeDrawable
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

        public GlassChipStyle Style { get; set; } = GlassChipStyle.Neutral;

        private readonly Container background;
        private readonly Box backgroundFill;
        private readonly OsuSpriteText textSprite;

        public GlassChip()
        {
            AutoSizeAxes = Axes.X;
            Height = 24;

            InternalChildren = new Drawable[]
            {
                background = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    CornerRadius = GlassMetrics.RADIUS_CONTROL,
                    Masking = true,
                    Child = backgroundFill = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                },
                textSprite = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Shadow = false,
                    Font = GlassTheme.Font(11, FontWeight.Bold),
                    Padding = new MarginPadding { Horizontal = 8, Vertical = 4 },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var colours = GlassTheme.GetAccent(GlassAccent.Blue);

            Color4 foreground;
            Color4 backdrop;

            switch (Style)
            {
                case GlassChipStyle.Accent:
                    foreground = colours.Dark;
                    backdrop = colours.Light.Opacity(0.3f);
                    break;

                case GlassChipStyle.Success:
                    foreground = GlassTheme.SUCCESS_DARK;
                    backdrop = GlassTheme.SUCCESS.Opacity(0.18f);
                    break;

                case GlassChipStyle.Warning:
                    foreground = GlassTheme.WARNING_DARK;
                    backdrop = GlassTheme.WARNING.Opacity(0.25f);
                    break;

                case GlassChipStyle.Danger:
                    foreground = GlassTheme.DANGER_DARK;
                    backdrop = GlassTheme.DANGER.Opacity(0.16f);
                    break;

                default:
                    foreground = GlassTheme.INK_SECONDARY;
                    backdrop = GlassTheme.INK.Opacity(0.08f);
                    break;
            }

            backgroundFill.Colour = backdrop;
            textSprite.Colour = foreground;
            textSprite.Text = text;
        }
    }
}
