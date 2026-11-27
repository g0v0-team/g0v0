// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Transforms;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Overlays.Notifications
{
    /// <summary>
    /// osu!stable's notification toasts (<c>NotificationManager</c> / <c>Notification</c>): black boxes with a coloured outline stacking up from the bottom
    /// right of the window, shown instead of the toast tray while <see cref="OsuSetting.LegacyNotifications"/> is on.
    /// </summary>
    /// <remarks>
    /// Stable positions in 640 x 480 units; one unit is <see cref="u"/> = 1.6 units of the 1024 x 768 space these are laid out in.
    /// </remarks>
    public partial class LegacyNotificationToasts : CompositeDrawable
    {
        private const float u = 1.6f;

        /// <summary>
        /// Display: the newest toast's bottom edge (its texture's shadow included) sits 28 units above the window's bottom.
        /// </summary>
        private const float bottom_margin = 28 * u;

        private readonly Bindable<bool> enabled = new Bindable<bool>();

        private readonly Container<Toast> toasts;
        private readonly List<Toast> pending = new List<Toast>();

        private Toast? lastToast;

        public bool Enabled => enabled.Value;

        public LegacyNotificationToasts()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChild = new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1024, 768),
                Strategy = DrawSizePreservationStrategy.Minimum,
                Child = toasts = new Container<Toast> { RelativeSizeAxes = Axes.Both },
            };
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            config.BindWith(OsuSetting.LegacyNotifications, enabled);
        }

        /// <summary>
        /// Shows <paramref name="notification"/> as a stable toast, if legacy notifications are on and it is one stable could show (a plain message, not a task in progress).
        /// </summary>
        /// <param name="notification">the notification.</param>
        /// <param name="dismissed">run once the toast is gone, clicked away or faded out.</param>
        /// <returns>whether it is shown here instead of the toast tray.</returns>
        public bool TryShow(Notification notification, Action? dismissed = null)
        {
            if (!enabled.Value || notification is ProgressNotification)
                return false;

            Show(notification.Text, colourFor(notification), () =>
            {
                if (notification.Activated?.Invoke() == false)
                    return false;

                notification.Close(false);
                return true;
            }, dismissed);
            return true;
        }

        /// <summary>
        /// <c>NotificationManager.ShowMessage(string)</c>: <paramref name="text"/> shown for 100ms per character, unless the same text is still on screen.
        /// </summary>
        public void Show(LocalisableString text, Color4 colour, Func<bool>? action = null, Action? dismissed = null)
        {
            string plain = text.ToString();
            Schedule(() => show(text, colour, plain.Length * 100, action, dismissed));
        }

        private void show(LocalisableString text, Color4 colour, int duration, Func<bool>? action, Action? dismissed)
        {
            // ShowMessage: the same text is not shown again while the last one is still up.
            if (lastToast != null && lastToast.Text.ToString() == text.ToString() && lastToast.DisplayTime + lastToast.Duration > Time.Current)
            {
                dismissed?.Invoke();
                return;
            }

            var toast = new Toast(text, colour, duration, action, dismissed, textSize());
            lastToast = toast;
            pending.Add(toast);
            toasts.Add(toast);
        }

        /// <summary>
        /// <c>Notification.Display</c>: <c>Math.Max(7, 9 - (Height - 1024) / 256)</c> for the window's height in pixels, as a <c>pText</c> size.
        /// </summary>
        private float textSize()
        {
            float windowHeight = ScreenSpaceDrawQuad.Height;
            return Math.Max(7, 9 - (windowHeight - 1024) / 256);
        }

        /// <summary>
        /// <c>NotificationManager.Update</c>: once toasts may not be shown (gameplay), the ones up fade away. The notification overlay holds new ones back
        /// until then, as stable's queue does.
        /// </summary>
        public void FlushAll() => Schedule(() =>
        {
            foreach (var toast in toasts.ToArray())
                toast.Dismiss();
        });

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            // a toast is placed once its text has been laid out and its height is known.
            foreach (var toast in pending.ToArray())
            {
                if (!toast.IsLoaded)
                    continue;

                pending.Remove(toast);

                float push = toast.Height;

                // ShowMessage: the toasts already up finish their current move, then all rise by the new one's height.
                foreach (var other in toasts)
                {
                    if (other == toast || pending.Contains(other))
                        continue;

                    other.FinishTransforms(false, nameof(Y));
                    other.MoveToY(other.Y - push, 800, Easing.OutElasticQuarter);
                }

                toast.Y = -bottom_margin;
                toast.Appear();
            }
        }

        /// <summary>
        /// Stable passes a colour with each message; lazer's notifications map onto the ones stable uses most for the same kinds of message.
        /// </summary>
        private static Color4 colourFor(Notification notification)
        {
            switch (notification)
            {
                case SimpleErrorNotification:
                    return Color4.Red;

                case ProgressCompletionNotification:
                    return Color4.YellowGreen;

                case SimpleNotification simple:
                    return simple.IconColour.TopLeft.SRGB with { A = 1 };

                default:
                    return Color4.White;
            }
        }

        /// <summary>
        /// One toast: the <c>notification</c> texture sliced into a 13 pixel top, a stretched middle and a 30 pixel bottom, tinted with its colour (which
        /// only shows on its outline, the rest being black), its text bold, white and wrapped inside.
        /// </summary>
        private partial class Toast : CompositeDrawable
        {
            /// <summary>
            /// The texture is 244 pixels wide, drawn at <c>0.625</c> of that in stable units (<c>num</c>), i.e. 244 units here.
            /// </summary>
            private const float width = 244;

            /// <summary>
            /// The texture's soft shadow around its frame.
            /// </summary>
            private const float shadow = 5;

            private const float top_slice = 13;
            private const float bottom_slice = 30;

            /// <summary>
            /// The text spans 90% of the toast (<c>num2</c>) and starts 5% in from its top (<c>num3</c>), offset 3 units from the right edge.
            /// </summary>
            private const float text_width = width * 0.9f;

            private const float text_top = width * 0.05f;
            private const float text_left = width - (3 * u + width * 0.05f + text_width);

            public readonly LocalisableString Text;
            public readonly int Duration;
            public double DisplayTime { get; private set; }

            private readonly Color4 colour;
            private readonly Func<bool>? action;
            private readonly Action? dismissed;
            private readonly float textSize;

            private Container outline = null!;
            private OsuTextFlowContainer text = null!;
            private bool closed;
            private bool dismissedRun;

            public Toast(LocalisableString text, Color4 colour, int duration, Func<bool>? action, Action? dismissed, float textSize)
            {
                Text = text;
                Duration = duration;
                this.colour = colour;
                this.action = action;
                this.dismissed = dismissed;
                this.textSize = textSize;

                Anchor = Anchor.BottomRight;
                Origin = Anchor.BottomRight;
                Width = width;
                Height = top_slice + bottom_slice;
                Alpha = 0;
                AlwaysPresent = true;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChildren = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding(shadow),
                        Child = outline = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 6,
                            BorderThickness = 1.5f,
                            BorderColour = colour,
                            EdgeEffect = new EdgeEffectParameters
                            {
                                Type = EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(0.2f),
                                Radius = shadow,
                            },
                            Children = new Drawable[]
                            {
                                // the texture's black fill grows from 64% to 99% opaque down the frame; the middle slice stretches its rows 13 to 26.
                                new Box
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = top_slice - shadow,
                                    Colour = ColourInfo.GradientVertical(alpha(162), alpha(189)),
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Top = top_slice - shadow, Bottom = bottom_slice - shadow },
                                    Child = new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = ColourInfo.GradientVertical(alpha(189), alpha(236)),
                                    },
                                },
                                new Container
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Height = bottom_slice - shadow,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Height = 7,
                                            Colour = ColourInfo.GradientVertical(alpha(236), alpha(252)),
                                        },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding { Top = 7 },
                                            Child = new Box
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Colour = alpha(252),
                                            },
                                        },
                                    },
                                },
                            },
                        },
                    },
                    text = new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(Typeface.Inter, size: textSize * 4 / 3, weight: FontWeight.Bold))
                    {
                        Position = new Vector2(text_left, text_top),
                        Width = text_width,
                        AutoSizeAxes = Axes.Y,
                        Text = Text,
                    },
                };
            }

            private static Color4 alpha(byte a) => new Color4(0, 0, 0, a);

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();

                // Display: the middle slice stretches by however much the text is taller than the 26.875 unit box allows for.
                Height = Math.Max(top_slice + bottom_slice, text.DrawHeight + 2 * text_top);
            }

            /// <summary>
            /// Display: slides in from 100 units to the right over 800ms and fades in over 200ms, then fades out over the last 500ms of its time.
            /// </summary>
            public void Appear()
            {
                DisplayTime = Time.Current;

                X = 100 * u;
                this.MoveToX(0, 800, Easing.OutElasticHalf);
                this.FadeIn(200);
                scheduleFadeOut(Duration);
            }

            private void scheduleFadeOut(double duration)
            {
                ClearTransforms(false, nameof(Alpha));
                this.FadeIn(200 - Math.Min(200, Time.Current - DisplayTime));

                using (BeginDelayedSequence(200 + duration - 500))
                    this.FadeOut(500, Easing.In).OnComplete(_ => remove());
            }

            protected override bool OnHover(HoverEvent e)
            {
                if (closed)
                    return false;

                // onHover: the outline goes white and the toast stays a minute longer.
                DisplayTime = Time.Current;
                outline.TransformTo(nameof(BorderColour), (ColourInfo)Color4.White, 60);
                scheduleFadeOut(Duration + 60000);
                return true;
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                if (closed)
                    return;

                DisplayTime = Time.Current;
                outline.TransformTo(nameof(BorderColour), (ColourInfo)colour, 60);
                scheduleFadeOut(Duration);
            }

            protected override bool OnClick(ClickEvent e)
            {
                if (closed)
                    return true;

                // onClick: any button closes it; only the left one runs its action.
                Dismiss();

                if (e.Button == MouseButton.Left)
                    action?.Invoke();

                return true;
            }

            /// <summary>
            /// Fades the toast out over 100ms.
            /// </summary>
            public void Dismiss()
            {
                if (closed)
                    return;

                closed = true;
                ClearTransforms(false, nameof(Alpha));
                this.FadeOut(100).OnComplete(_ => remove());
            }

            private void remove()
            {
                closed = true;

                if (!dismissedRun)
                {
                    dismissedRun = true;
                    dismissed?.Invoke();
                }

                Expire();
            }
        }
    }
}
