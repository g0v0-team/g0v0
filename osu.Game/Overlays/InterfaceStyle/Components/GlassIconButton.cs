// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Containers;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A square icon button with a subtle hover surface, used in the glass top bars and rails.
    /// </summary>
    public partial class GlassIconButton : OsuClickableContainer, IHasTooltip
    {
        private IconUsage iconUsage = default;

        public IconUsage Icon
        {
            get => iconUsage;
            set
            {
                iconUsage = value;
                if (iconSprite != null)
                    iconSprite.Icon = value;
            }
        }

        public bool ShowNotificationDot { get; set; }

        public Color4 DotColour { get; set; } = GlassTheme.DANGER_LIGHT;

        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;
                if (IsLoaded)
                    updateState();
            }
        }

        public Color4 IconColour { get; set; } = GlassTheme.INK;

        public Color4? HoverIconColour { get; init; }

        public float IconSize { get; set; } = 20;

        public float ButtonRadius { get; set; } = GlassMetrics.RADIUS_CONTROL;

        private readonly Container backgroundLayer;
        private readonly Box hoverBackground;
        private readonly Box activeBackground;
        private readonly SpriteIcon iconSprite;
        private readonly Circle dot;
        private bool active;

        public GlassIconButton()
        {
            Size = new Vector2(GlassMetrics.ICON_BUTTON_SIZE);

            Children = new Drawable[]
            {
                backgroundLayer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = ButtonRadius,
                    Children = new Drawable[]
                    {
                        hoverBackground = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = GlassTheme.HOVER,
                            Alpha = 0,
                        },
                        activeBackground = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = GlassTheme.CYAN.Opacity(0.16f),
                            Alpha = 0,
                        },
                    },
                },
                iconSprite = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(20),
                    Icon = FontAwesome.Solid.Star,
                    Colour = GlassTheme.INK,
                },
                dot = new Circle
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.Centre,
                    Position = new Vector2(-8, 8),
                    Size = new Vector2(8),
                    Colour = GlassTheme.DANGER_LIGHT,
                    Alpha = 0,
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            backgroundLayer.CornerRadius = ButtonRadius;
            iconSprite.Size = new Vector2(IconSize);
            iconSprite.Icon = iconUsage;
            iconSprite.Colour = IconColour;
            dot.Colour = DotColour;
            dot.Alpha = ShowNotificationDot ? 1 : 0;
        }

        /// <summary>
        /// Updates the notification dot after loading has completed.
        /// </summary>
        public void SetNotificationDot(bool show)
        {
            ShowNotificationDot = show;
            dot.Alpha = show ? 1 : 0;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        private void updateState()
        {
            activeBackground.FadeTo(active ? 1 : 0, 150, Easing.OutQuint);
            hoverBackground.FadeTo(active ? 0 : (IsHovered && Enabled.Value ? 1 : 0), 150, Easing.OutQuint);
            iconSprite.FadeColour(active ? GlassTheme.CYAN_DARK : IsHovered && Enabled.Value ? HoverIconColour ?? IconColour : IconColour, 150, Easing.OutQuint);
            this.FadeTo(Enabled.Value ? 1 : 0.4f, 150, Easing.OutQuint);
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            base.OnHoverLost(e);
            updateState();
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            this.ScaleTo(0.94f, 100, Easing.OutQuint);
            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            this.ScaleTo(1, 180, Easing.OutElastic);
            base.OnMouseUp(e);
        }
    }
}
