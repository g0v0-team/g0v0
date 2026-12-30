// Copyright (c) GooGuTeam & MATRIX-feather. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// A small sheared button used by <see cref="PureModePlayerBar"/>, styled after the modern bottom bar.
    /// </summary>
    public partial class PureModeBarButton : OsuClickableContainer
    {
        public const float HEIGHT = 30;
        public const float DEFAULT_WIDTH = 34;

        private const float shear_strength = 0.1f;
        private const float corner_radius = 7;
        private const float border_thickness = 2;
        private const float disabled_alpha = 0.4f;

        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private readonly Box background;
        private readonly Box flash;
        private readonly FillFlowContainer contentFlow;
        private readonly SpriteIcon iconSprite;
        private readonly OsuSpriteText textSprite;

        private bool active;
        private string label = string.Empty;

        /// <summary>
        /// The icon displayed in the button.
        /// </summary>
        public IconUsage Icon
        {
            get => iconSprite.Icon;
            set => iconSprite.Icon = value;
        }

        /// <summary>
        /// The optional text displayed next to the icon.
        /// </summary>
        public string Text
        {
            get => label;
            set
            {
                if (label == value) return;

                label = value;
                textSprite.Text = value;
            }
        }

        /// <summary>
        /// Whether the button is in an active (toggled on) state.
        /// </summary>
        public bool IsActive
        {
            get => active;
            set
            {
                if (active == value) return;

                active = value;
                applyColours(active, 400);
            }
        }

        public PureModeBarButton(IconUsage icon, LocalisableString tooltip, Action action, float width = DEFAULT_WIDTH, bool showLabel = false)
        {
            Shear = new Vector2(shear_strength, 0);
            Size = new Vector2(width, HEIGHT);
            TooltipText = tooltip;
            Action = action;

            Content.Anchor = Anchor.Centre;
            Content.Origin = Anchor.Centre;
            Content.Masking = true;
            Content.CornerRadius = corner_radius;
            Content.BorderThickness = border_thickness;

            contentFlow = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Children = new Drawable[]
                {
                    iconSprite = new SpriteIcon
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(13),
                        Icon = icon,
                    },
                },
            };

            textSprite = new OsuSpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
            };

            if (showLabel)
                contentFlow.Add(textSprite);

            Children = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                },
                new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    Shear = new Vector2(-shear_strength, 0),
                    Child = contentFlow,
                },
                flash = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White,
                    Alpha = 0,
                },
            };

            applyColours(false, 0);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Enabled.BindValueChanged(e => Content.FadeTo(e.NewValue ? 1f : disabled_alpha, 200, Easing.OutQuint), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                flash.FadeTo(0.2f, 300, Easing.OutQuint);

            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            flash.FadeTo(0f, 300, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (Enabled.Value)
                Content.ScaleTo(0.9f, 2000, Easing.OutQuint);

            return true;
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            Content.ScaleTo(1f, 1000, Easing.OutElastic);
            flash.FadeOut(1000, Easing.OutQuint);
            base.OnMouseUp(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (!Enabled.Value)
            {
                this.FlashColour(Color4.Red, 1000, Easing.OutQuint);
                return true;
            }

            flash.FadeTo(0.35f).Then().FadeTo(IsHovered ? 0.2f : 0f, 300, Easing.OutQuint);
            return base.OnClick(e);
        }

        private void applyColours(bool activeState, int duration)
        {
            Color4 backgroundColour = activeState ? colourProvider.Highlight1 : colourProvider.Background3;
            Color4 contentColour = activeState ? colourProvider.Dark4 : Color4.White;

            if (duration > 0)
            {
                background.FadeColour(backgroundColour, duration, Easing.OutQuint);
                contentFlow.FadeColour(contentColour, duration, Easing.OutQuint);
            }
            else
            {
                background.Colour = backgroundColour;
                contentFlow.Colour = contentColour;
            }

            Content.BorderColour = activeState
                ? ColourInfo.GradientVertical(colourProvider.Highlight1, colourProvider.Highlight1.Lighten(0.25f))
                : ColourInfo.GradientVertical(colourProvider.Background3, colourProvider.Background1);
        }
    }
}
