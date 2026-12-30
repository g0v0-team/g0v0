// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dialog
{
    /// <summary>
    /// Renders a <see cref="PopupDialog"/> in the legacy (stable) style.
    /// </summary>
    public partial class LegacyDialogLayout : CompositeDrawable
    {
        private const float buttons_top = 80;
        private const float title_y = 3;

        private static readonly Color4 ok_colour = new Color4(133, 184, 31, 255);
        private static readonly Color4 cancel_colour = new Color4(211, 211, 211, 255);
        private static readonly Color4 dangerous_colour = new Color4(233, 49, 0, 255);
        private static readonly Color4 custom_colour = new Color4(31, 160, 222, 255);

        public Action<PopupDialogButton>? ButtonActivated { get; set; }

        private readonly OsuTextFlowContainer header;
        private readonly OsuTextFlowContainer body;
        private readonly FillFlowContainer<LegacyDialogButton> buttons;
        private readonly Box flashLayer;

        private readonly Dictionary<PopupDialogButton, LegacyDialogButton> buttonMap = new Dictionary<PopupDialogButton, LegacyDialogButton>();

        public LegacyDialogLayout()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    Name = "Backdrop",
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.Black,
                    Alpha = 0.85f,
                },
                new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(640, 480),
                    RelativeSizeAxes = Axes.Both,
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            header = new OsuTextFlowContainer(t => t.Font = OsuFont.Inter.With(size: 24))
                            {
                                Position = new Vector2(5, title_y),
                                RelativeSizeAxes = Axes.X,
                                Width = 0.98f,
                                AutoSizeAxes = Axes.Y,
                                Colour = Color4.White,
                            },
                            body = new OsuTextFlowContainer(t => t.Font = OsuFont.Inter.With(size: 18))
                            {
                                Position = new Vector2(5, 30),
                                RelativeSizeAxes = Axes.X,
                                Width = 0.98f,
                                AutoSizeAxes = Axes.Y,
                                Colour = Color4.White.Opacity(0.85f),
                                Alpha = 0,
                            },
                            buttons = new FillFlowContainer<LegacyDialogButton>
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Y = buttons_top,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 14),
                            },
                        },
                    },
                },
                flashLayer = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White,
                    Blending = BlendingParameters.Additive,
                    Alpha = 0,
                },
            };
        }

        public void SetHeader(LocalisableString text) => header.Text = text;

        public void SetBody(LocalisableString text)
        {
            bool hasBody = !string.IsNullOrEmpty(text.ToString());

            body.Text = hasBody ? text : string.Empty;
            body.Alpha = hasBody ? 0.85f : 0;
        }

        public void SetButtons(IEnumerable<PopupDialogButton> sourceButtons)
        {
            buttons.Clear();
            buttonMap.Clear();

            var list = sourceButtons.ToList();

            for (int i = 0; i < list.Count; i++)
            {
                var source = list[i];

                var button = new LegacyDialogButton(LocalisableString.Interpolate($"{i + 1}. {source.Text}"), colourFor(source), () => ButtonActivated?.Invoke(source))
                {
                    Origin = Anchor.TopLeft,
                    LabelSize = 31,
                    HoldToConfirm = source is PopupDialogDangerousButton,
                };

                buttonMap[source] = button;
                buttons.Add(button);
            }

            buttons.Spacing = new Vector2(0, list.Count > 6 ? 10 : 14);
        }

        public void Trigger(PopupDialogButton source)
        {
            if (buttonMap.TryGetValue(source, out var button))
                button.Activate();
        }

        public void Flash()
        {
            flashLayer.ClearTransforms();
            flashLayer.Alpha = 0;
            flashLayer.FadeInFromZero(80, Easing.OutQuint)
                      .Then()
                      .FadeOutFromOne(1500, Easing.OutQuint);
        }

        private static Color4 colourFor(PopupDialogButton button)
        {
            switch (button)
            {
                case PopupDialogOkButton:
                    return ok_colour;

                case PopupDialogCancelButton:
                    return cancel_colour;

                case PopupDialogDangerousButton:
                    return dangerous_colour;

                default:
                    return custom_colour;
            }
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            float headerBottom = header.Y + header.DrawHeight;
            float bottom = headerBottom;

            if (body.Alpha > 0)
            {
                float bodyY = headerBottom + 2;

                if (body.Y != bodyY)
                    body.Y = bodyY;

                bottom = bodyY + body.DrawHeight;
            }

            float buttonsY = Math.Max(buttons_top, bottom + 16);

            if (buttons.Y != buttonsY)
                buttons.Y = buttonsY;
        }
    }
}
