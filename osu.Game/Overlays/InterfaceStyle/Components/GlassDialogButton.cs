// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A <see cref="DialogButton"/> which keeps the focus/selection behaviour of the gameplay menu
    /// while drawing the light glass button surface.
    /// </summary>
    public partial class GlassDialogButton : DialogButton
    {
        private readonly Container surface;
        private readonly Box background;
        private readonly Box hoverOverlay;
        private readonly Box blade;
        private readonly SpriteIcon icon;
        private readonly GlassMarquee label;

        public bool Primary { get; set; }
        public bool RetryPrimary { get; init; }
        public bool Dangerous { get; init; }

        public IconUsage Icon { get; set; } = FontAwesome.Solid.Play;

        public GlassDialogButton()
            : base(HoverSampleSet.Button)
        {
            // The base implementation draws the classic dark dialog button. Its children stay in the
            // tree (and keep driving the base selection animations) but are hidden in favour of the glass surface.
            foreach (var child in Children)
                child.Alpha = 0;

            Add(surface = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 8,
                BorderThickness = GlassMetrics.BORDER_THICKNESS,
                BorderColour = GlassTheme.BORDER,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Radius = 10,
                    Offset = new Vector2(0, 4),
                    Colour = GlassTheme.SHADOW_SOFT,
                },
                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    blade = new Box
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.Y,
                        Width = GlassMetrics.BLADE_THICKNESS,
                        Colour = GlassTheme.BladeGradient(GlassTheme.CYAN),
                        Alpha = 0,
                    },
                    hoverOverlay = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0,
                    },
                },
            });

            Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                Height = 22,
                Position = new Vector2(22, 0),
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(12, 0),
                Children = new Drawable[]
                {
                    icon = new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(20),
                    },
                    label = new GlassMarquee
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Width = 0.72f,
                        TextSize = 17,
                    },
                },
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            label.Text = Text;
            icon.Icon = Icon;
            applyStyle();
            StateChanged += _ => updateState(true);
            updateState(false);
        }

        private void applyStyle()
        {
            if (Primary)
            {
                background.Colour = GlassTheme.AccentGradient(RetryPrimary ? GlassAccent.Amber : GlassAccent.Green);
                surface.BorderColour = Color4.White.Opacity(0.8f);
                hoverOverlay.Colour = Color4.White;
                label.Colour = icon.Colour = RetryPrimary ? GlassTheme.INK : Color4.White;
                blade.Alpha = 1;
            }
            else
            {
                background.Colour = GlassTheme.SurfaceGradient;
                surface.BorderColour = GlassTheme.BORDER;
                hoverOverlay.Colour = GlassTheme.INK;
                label.Colour = GlassTheme.INK;
                icon.Colour = GlassTheme.INK;
                blade.Alpha = 0;
            }

        }

        private void updateState(bool animate)
        {
            bool selected = State == SelectionState.Selected;
            float hoverAlpha = selected ? (Primary ? 0.14f : 0.08f) : 0;
            surface.BorderColour = selected ? Dangerous ? GlassTheme.DANGER_LIGHT : GlassTheme.CYAN : GlassTheme.BORDER;
            label.Colour = icon.Colour = Dangerous && selected ? GlassTheme.DANGER_DARK : Primary && !RetryPrimary ? Color4.White : GlassTheme.INK;

            if (animate)
            {
                hoverOverlay.FadeTo(hoverAlpha, 150, Easing.OutQuint);
                this.MoveToX(selected ? 8 : 0, 200, Easing.OutQuint);
            }
            else
            {
                hoverOverlay.Alpha = hoverAlpha;
                surface.Scale = Vector2.One;
            }
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            bool handled = base.OnMouseDown(e);
            if (handled)
                surface.ScaleTo(0.98f, 90, Easing.OutQuint);
            return handled;
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            base.OnMouseUp(e);
            surface.ScaleTo(1, 150, Easing.OutQuint);
        }
    }
}
