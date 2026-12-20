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
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A clickable glass surface showing a title, optional subtitle, icon and chevron.
    /// </summary>
    public partial class GlassCard : OsuClickableContainer
    {
        private LocalisableString title = string.Empty;
        private LocalisableString subtitle = string.Empty;
        private IconUsage? icon;

        public LocalisableString Title
        {
            get => title;
            set
            {
                title = value;
                if (titleText != null)
                    titleText.Text = value;
            }
        }

        public LocalisableString Subtitle
        {
            get => subtitle;
            set
            {
                subtitle = value;
                updateSubtitle();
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

        public GlassAccent Accent { get; set; } = GlassAccent.Blue;

        public float PanelRadius { get; set; } = GlassMetrics.RADIUS_LARGE;

        public MarginPadding ContentPadding { get; set; } = new MarginPadding(GlassMetrics.CARD_PADDING);

        public bool ShowChevron { get; set; }

        public bool ShowWatermark { get; set; } = true;

        private readonly Container surface;
        private readonly Container contentContainer;
        private readonly OsuSpriteText titleText;
        private readonly OsuSpriteText subtitleText;
        private readonly Container iconContainer;
        private readonly SpriteIcon iconSprite;
        private readonly Container watermarkContainer;
        private readonly SpriteIcon watermarkSprite;
        private readonly SpriteIcon chevron;
        private readonly Box hoverFlash;
        private readonly Box accentTint;

        public GlassCard()
        {
            Height = 60;
            RelativeSizeAxes = Axes.X;

            Children = new Drawable[]
            {
                surface = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = PanelRadius,
                    BorderThickness = GlassMetrics.BORDER_THICKNESS,
                    BorderColour = GlassTheme.BORDER,
                    EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Radius = 10,
                        Offset = new Vector2(0, 2),
                        Colour = GlassTheme.SHADOW_SOFT,
                    },
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = ColourInfo.GradientHorizontal(GlassTheme.SURFACE_TOP, GlassTheme.SURFACE_BOTTOM),
                        },
                        accentTint = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = GlassTheme.CYAN.Opacity(0),
                        },
                        watermarkContainer = new Container
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            RelativeSizeAxes = Axes.Y,
                            Width = 140,
                            Alpha = 0.12f,
                            Child = watermarkSprite = new SpriteIcon
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Size = new Vector2(110),
                                Icon = FontAwesome.Solid.Star,
                                Colour = GlassTheme.CYAN,
                            },
                        },
                        hoverFlash = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Colour4.White,
                            Blending = BlendingParameters.Additive,
                            Alpha = 0,
                        },
                        contentContainer = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = ContentPadding,
                            Children = new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(12),
                                    Children = new Drawable[]
                                    {
                                        iconContainer = new Container
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Size = new Vector2(22),
                                            Child = iconSprite = new SpriteIcon
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Icon = FontAwesome.Solid.Star,
                                                Colour = GlassTheme.CYAN_DARK,
                                            },
                                        },
                                        new FillFlowContainer
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            AutoSizeAxes = Axes.Both,
                                            Direction = FillDirection.Vertical,
                                            Spacing = new Vector2(0, 2),
                                            Children = new Drawable[]
                                            {
                                                titleText = new OsuSpriteText
                                                {
                                                    Shadow = false,
                                                    Font = GlassTheme.Font(16, FontWeight.Bold),
                                                    Colour = GlassTheme.INK,
                                                },
                                                subtitleText = new OsuSpriteText
                                                {
                                                    Shadow = false,
                                                    Font = GlassTheme.Font(12, FontWeight.Medium),
                                                    Colour = GlassTheme.INK_FAINT,
                                                },
                                            },
                                        },
                                    },
                                },
                                chevron = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Size = new Vector2(14),
                                    Icon = OsuIcon.Next,
                                    Colour = GlassTheme.INK_FAINT,
                                    Alpha = 0,
                                },
                            },
                        },
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            surface.CornerRadius = PanelRadius;
            contentContainer.Padding = ContentPadding;
            chevron.Alpha = ShowChevron ? 1 : 0;
            watermarkContainer.Alpha = ShowWatermark ? 0.12f : 0;
            applyAccent();
            updateIcon();
            updateSubtitle();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        private void applyAccent()
        {
            var colours = GlassTheme.GetAccent(Accent);
            accentTint.Colour = colours.Light.Opacity(0.16f);
            watermarkSprite.Colour = colours.Base;
            iconSprite.Colour = colours.Dark;
            titleText.Colour = GlassTheme.INK;
        }

        private void updateIcon()
        {
            if (iconSprite == null)
                return;

            if (icon.HasValue)
            {
                iconContainer.Show();
                iconSprite.Icon = icon.Value;
            }
            else
                iconContainer.Hide();
        }

        private void updateSubtitle()
        {
            if (subtitleText == null)
                return;

            subtitleText.Text = subtitle;
            subtitleText.Alpha = string.IsNullOrEmpty(subtitle.ToString()) ? 0 : 1;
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

        private void updateState()
        {
            bool active = Enabled.Value && IsHovered;

            hoverFlash.FadeTo(active ? 0.22f : 0, 150, Easing.OutQuint);
            this.ScaleTo(active ? 1.015f : 1, 180, Easing.OutQuint);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (Enabled.Value)
                this.ScaleTo(0.99f, 100, Easing.OutQuint);

            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            updateState();
            base.OnMouseUp(e);
        }
    }
}
