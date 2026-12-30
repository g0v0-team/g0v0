// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Overlays.Dialog
{
    public partial class LegacyDialogButton : CompositeDrawable
    {
        public Action? Action { get; set; }

        internal float LabelSize { get; init; } = 28;

        /// <summary>
        /// Whether the action should only be invoked after the button has been held down for a set duration.
        /// </summary>
        public bool HoldToConfirm { get; init; }

        private const double hold_duration = 500;

        private bool holdConfirming;
        private bool holdFired;

        private Vector2 skinnedSize = new Vector2(460, 40);

        /// <summary>
        /// Setting it also sizes the drawn bar that stands in for skins without button textures.
        /// </summary>
        public Vector2 ButtonSize
        {
            get => skinnedSize;
            set
            {
                if (skinnedSize == value)
                    return;

                skinnedSize = value;
                Size = value;

                if (IsLoaded)
                    Scheduler.AddOnce(rebuild);
            }
        }

        private LocalisableString text;

        private OsuSpriteText? label;

        public LocalisableString Text
        {
            get => text;
            set
            {
                text = value;

                label?.Text = value;
            }
        }

        private readonly Color4 textColour;

        private Container? skinnedButton;
        private Container? drawnButton;
        private Box? drawnFlash;
        private Box? holdProgress;

        private Sample? hoverSample;
        private Sample? clickSample;

        public LegacyDialogButton(LocalisableString text, Color4 textColour, Action? action = null)
        {
            this.text = text;
            this.textColour = textColour;
            Action = action;

            Size = new Vector2(452, 35);
            Origin = Anchor.Centre;
        }

        private Color4 restingColour => new Color4(Math.Max(0, textColour.R - 20 / 255f), Math.Max(0, textColour.G - 20 / 255f), Math.Max(0, textColour.B - 20 / 255f), 1);

        private Color4 litColour => new Color4(textColour.R, textColour.G, textColour.B, 1);

        private Color4 drawnLitColour => new Color4(textColour.R, textColour.G, textColour.B, 1).Lighten(0.2f);

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load(AudioManager audio)
        {
            hoverSample = audio.Samples.Get("click-short") ?? audio.Samples.Get("menuclick");
            clickSample = audio.Samples.Get("click-short-confirm") ?? audio.Samples.Get("menuhit");

            rebuild();
            skin.SourceChanged += onSkinChanged;
        }

        private void onSkinChanged() => Schedule(rebuild);

        protected override void Dispose(bool isDisposing)
        {
            if (skin.IsNotNull())
                skin.SourceChanged -= onSkinChanged;

            base.Dispose(isDisposing);
        }

        private void rebuild()
        {
            skinnedButton = null;
            drawnButton = null;
            drawnFlash = null;
            holdProgress = null;
            holdConfirming = false;
            holdFired = false;

            label = new OsuSpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = text,
                Font = OsuFont.Inter.With(size: LabelSize),
                Colour = Color4.White,
                Shadow = true,
            };

            holdProgress = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Scale = new Vector2(0, 1),
                Blending = BlendingParameters.Additive,
                Colour = Color4.White,
                Alpha = 0.35f,
            };

            // clamped to their edge pixels: the middle is a few pixels stretched across the whole button, and sampling past its edge would
            // fade both ends of the button to transparent.
            var left = skin.GetStableTexture(@"button-left");
            var middle = skin.GetStableTexture(@"button-middle");
            var right = skin.GetStableTexture(@"button-right");

            if (left != null && middle != null && right != null)
            {
                // the end caps are scaled to the button's height; the middle stretches between them.
                float leftWidth = left.DisplayWidth * skinnedSize.Y / left.DisplayHeight;
                float rightWidth = right.DisplayWidth * skinnedSize.Y / right.DisplayHeight;

                InternalChildren = new Drawable[]
                {
                    skinnedButton = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = skinnedSize,
                        Colour = restingColour,
                        // absolute sizes: a sprite given a texture before relative sizing keeps the texture's size as its relative size.
                        Children = new Drawable[]
                        {
                            new Sprite
                            {
                                Texture = left,
                                Size = new Vector2(leftWidth, skinnedSize.Y),
                            },
                            new Sprite
                            {
                                Texture = middle,
                                X = leftWidth,
                                Size = new Vector2(skinnedSize.X - leftWidth - rightWidth, skinnedSize.Y),
                            },
                            new Sprite
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Texture = right,
                                Size = new Vector2(rightWidth, skinnedSize.Y),
                            },
                        },
                    },
                    holdProgress,
                    label,
                };

                return;
            }

            InternalChildren = new Drawable[]
            {
                drawnButton = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    CornerRadius = 2,
                    Masking = true,
                    Colour = restingColour,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                },
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Height = 0.5f,
                    Colour = ColourInfo.GradientVertical(new Color4(0f, 0f, 0f, 0.22f), Color4.Transparent),
                },
                drawnFlash = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Blending = BlendingParameters.Additive,
                    Alpha = 0,
                },
                holdProgress,
                label,
            };
        }

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
            => skinnedButton?.ReceivePositionalInputAt(screenSpacePos) ?? base.ReceivePositionalInputAt(screenSpacePos);

        protected override bool OnHover(HoverEvent e)
        {
            skinnedButton?.FadeColour(litColour, 50);
            // a flat bar has no texture shading to carry subtle tint change, so it also brightens a little.
            drawnButton?.FadeColour(drawnLitColour, 50);

            hoverSample?.Play();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            skinnedButton?.FadeColour(restingColour, 50);
            drawnButton?.FadeColour(restingColour, 50);

            abortHold();

            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (!HoldToConfirm || e.Button != MouseButton.Left)
                return base.OnMouseDown(e);

            beginHold();
            return true;
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            if (!HoldToConfirm)
            {
                base.OnMouseUp(e);
                return;
            }

            if (!e.HasAnyButtonPressed)
                abortHold();
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (HoldToConfirm)
                return true;

            performAction();
            return true;
        }

        /// <summary>
        /// Programmatically activates the button, bypassing the hold-to-confirm requirement.
        /// </summary>
        public void Activate()
        {
            if (HoldToConfirm)
            {
                clickSample?.Play();
                Action?.Invoke();
                return;
            }

            performAction();
        }

        private void performAction()
        {
            skinnedButton?.FlashColour(Color4.White, 400);
            drawnFlash?.FadeTo(0.6f).FadeOut(400);

            clickSample?.Play();
            Action?.Invoke();
        }

        private void beginHold()
        {
            if (holdConfirming || holdFired)
                return;

            holdConfirming = true;

            if (holdProgress == null)
                return;

            holdProgress.ClearTransforms();
            holdProgress.ScaleTo(Vector2.One, hold_duration * (1 - holdProgress.Scale.X), Easing.Out).OnComplete(_ =>
            {
                holdConfirming = false;
                holdFired = true;

                clickSample?.Play();
                Action?.Invoke();
            });
        }

        private void abortHold()
        {
            if (!holdConfirming)
                return;

            holdConfirming = false;

            if (holdProgress == null)
                return;

            holdProgress.ClearTransforms();
            holdProgress.Delay(150).ScaleTo(new Vector2(0, 1), 200, Easing.InSine);
        }
    }
}
