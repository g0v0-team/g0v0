// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    public enum GlassButtonStyle
    {
        Primary,
        Secondary,
        Ghost,
        Danger,
    }

    /// <summary>
    /// A button styled for the glass interface. Supports primary gradient, secondary glass, ghost and danger variants.
    /// </summary>
    public partial class GlassButton : OsuClickableContainer
    {
        private LocalisableString text = string.Empty;
        private IconUsage? icon;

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

        public IconUsage? Icon
        {
            get => icon;
            set
            {
                icon = value;
                updateIcon();
            }
        }

        public GlassButtonStyle Style { get; set; } = GlassButtonStyle.Primary;

        public GlassAccent Accent { get; set; } = GlassAccent.Blue;

        /// <summary>
        /// Whether the button and its content are skewed to match the design language.
        /// </summary>
        public bool Skewed { get; set; }

        public float TextSize { get; set; } = 15;

        public FontWeight Weight { get; set; } = FontWeight.Bold;

        public float ButtonRadius { get; set; } = GlassMetrics.RADIUS_CONTROL;

        public MarginPadding ContentPadding { get; set; } = new MarginPadding { Horizontal = GlassMetrics.BUTTON_PADDING_HORIZONTAL };

        private readonly Container backgroundLayer;
        private readonly Box background;
        private readonly Box hoverOverlay;
        private readonly Box shine;
        private readonly Container contentContainer;
        private readonly SpriteIcon iconSprite;
        private GlassMarquee textSprite = null!;
        private readonly Container labelContainer;
        private readonly Container iconContainer;

        private Color4 hoverColour = Color4.White;
        private Color4 textColour = GlassTheme.INK;
        private bool previousHovered;

        public GlassButton()
        {
            Height = GlassMetrics.BUTTON_HEIGHT;

            Children = new Drawable[]
            {
                backgroundLayer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = ButtonRadius,
                    BorderThickness = GlassMetrics.BORDER_THICKNESS,
                    BorderColour = GlassTheme.BORDER,
                    EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Radius = 8,
                        Offset = new Vector2(0, 2),
                        Colour = GlassTheme.SHADOW_SOFT,
                    },
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                        },
                        hoverOverlay = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Alpha = 0,
                        },
                        shine = new Box
                        {
                            RelativeSizeAxes = Axes.Y,
                            RelativePositionAxes = Axes.X,
                            Width = 70,
                            X = -0.4f,
                            Colour = ColourInfo.GradientHorizontal(Color4.White.Opacity(0), Color4.White.Opacity(0.32f)),
                            Blending = BlendingParameters.Additive,
                            Alpha = 0,
                        },
                    },
                },
                contentContainer = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    Padding = ContentPadding,
                    Children = new Drawable[]
                    {
                        iconContainer = new Container
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(17),
                            Child = iconSprite = new SpriteIcon
                            {
                                RelativeSizeAxes = Axes.Both,
                                Icon = FontAwesome.Solid.Star,
                            },
                        },
                        labelContainer = new Container { RelativeSizeAxes = Axes.Both },
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            backgroundLayer.CornerRadius = ButtonRadius;
            contentContainer.Padding = ContentPadding;

            if (Skewed)
            {
                Shear = GlassTheme.PANEL_SHEAR;
                contentContainer.Shear = GlassTheme.SHEAR;
            }

            labelContainer.Child = textSprite = new GlassMarquee
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                NonOverflowingContentAnchor = Anchor.TopCentre,
                TextSize = TextSize,
                Weight = Weight,
                Text = text,
            };
            applyStyle();
            updateIcon();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        private void applyStyle()
        {
            var colours = GlassTheme.GetAccent(Accent);

            switch (Style)
            {
                case GlassButtonStyle.Secondary:
                    background.Colour = GlassTheme.SurfaceGradient;
                    backgroundLayer.BorderColour = GlassTheme.BORDER;
                    backgroundLayer.EdgeEffect = default;
                    hoverOverlay.Colour = GlassTheme.HOVER;
                    hoverColour = GlassTheme.HOVER;
                    textColour = GlassTheme.INK;
                    shine.Alpha = 0;
                    break;

                case GlassButtonStyle.Ghost:
                    background.Colour = Color4.Transparent;
                    backgroundLayer.BorderColour = Color4.Transparent;
                    backgroundLayer.EdgeEffect = default;
                    hoverOverlay.Colour = GlassTheme.HOVER;
                    hoverColour = GlassTheme.HOVER;
                    textColour = GlassTheme.INK_SECONDARY;
                    shine.Alpha = 0;
                    break;

                case GlassButtonStyle.Danger:
                    background.Colour = ColourInfo.GradientHorizontal(GlassTheme.DANGER_DARK, GlassTheme.DANGER);
                    backgroundLayer.BorderColour = GlassTheme.DANGER_LIGHT;
                    hoverOverlay.Colour = Color4.White;
                    hoverColour = Color4.White;
                    textColour = Color4.White;
                    break;

                default:
                    background.Colour = GlassTheme.AccentGradient(Accent);
                    backgroundLayer.BorderColour = colours.Light;
                    hoverOverlay.Colour = Color4.White;
                    hoverColour = Color4.White;
                    textColour = colours.OnAccent;
                    break;
            }

            hoverOverlay.Colour = hoverColour;
            textSprite.Colour = textColour;
            iconSprite.Colour = textColour;
        }

        private void updateIcon()
        {
            if (iconSprite == null)
                return;

            iconContainer.Alpha = icon.HasValue ? 1 : 0;
            labelContainer.Padding = new MarginPadding { Left = icon.HasValue ? 24 : 0 };
            if (icon.HasValue)
                iconSprite.Icon = icon.Value;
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
            if (Enabled.Value)
                contentContainer.ScaleTo(0.96f, 100, Easing.OutQuint);

            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            contentContainer.ScaleTo(1, 180, Easing.OutQuint);
            base.OnMouseUp(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (Enabled.Value)
                Flash();

            return base.OnClick(e);
        }

        public void Flash()
        {
            hoverOverlay.FadeTo(0.35f, 60, Easing.OutQuint).Then().FadeTo(0.18f, 220, Easing.OutQuint);
        }

        private void updateState()
        {
            bool hovered = Enabled.Value && IsHovered;

            hoverOverlay.FadeTo(hovered ? 0.18f : 0, 150, Easing.OutQuint);
            this.ScaleTo(hovered ? 1.01f : 1, 150, Easing.OutQuint);

            if (!Enabled.Value)
                this.FadeTo(0.5f, 150, Easing.OutQuint);
            else
                this.FadeTo(1, 150, Easing.OutQuint);

            if (hovered && !previousHovered && Style == GlassButtonStyle.Primary)
            {
                shine.FinishTransforms();
                shine.Alpha = 1;
                shine.MoveToX(-0.4f, 0).Then().MoveToX(1.2f, 480, Easing.OutQuint).Then().FadeOut(120, Easing.OutQuint);
            }

            previousHovered = hovered;
        }
    }
}
