// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings.Templates.Stable;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// A <c>pDialog</c>: a heading, an optional text box, and a column of buttons, each closing the dialog.
    /// </summary>
    public partial class LegacyPromptDialog : OsuFocusedOverlayContainer
    {
        // the dialog darkens what is behind it itself; lazer's dimming of the screen on top made it near black.
        protected override bool DimMainContent => false;

        private Box background = null!;
        private OsuSpriteText heading = null!;
        private OsuSpriteText passwordLabel = null!;
        private StableTextField textBox = null!;
        private FillFlowContainer buttons = null!;
        private Container header = null!;

        private Action<string>? submit;

        public LegacyPromptDialog()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = new Vector2(640, 480),
                    Children = new Drawable[]
                    {
                        heading = new OsuSpriteText
                        {
                            Position = new Vector2(6, 2),
                            Font = LegacyFonts.Get(24),
                        },
                        // something drawn in the heading's place, at 5, 5 (UserProfile: the user's card), in the 1024 x 768 units of what is
                        // drawn there.
                        header = new Container
                        {
                            Position = new Vector2(5),
                            AutoSizeAxes = Axes.Both,
                            Scale = new Vector2(640 / 1024f),
                        },
                        passwordLabel = new OsuSpriteText
                        {
                            Position = new Vector2(30, 120),
                            Font = LegacyFonts.Get(16),
                            Text = LegacyLobbyStrings.Password,
                        },
                        textBox = new StableTextField
                        {
                            Position = new Vector2(150, 120),
                            Width = 450,
                            Height = 20,
                            LengthLimit = 50,
                        },
                        buttons = new FillFlowContainer
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 14),
                        },
                    },
                },
            };

            textBox.OnCommit += (_, _) => submit?.Invoke(textBox.Text);
        }

        /// <param name="title">the heading.</param>
        /// <param name="text">the text box's text, or <c>null</c> for no text box.</param>
        /// <param name="options">the buttons, each given the text box's text.</param>
        /// <param name="accept">whether the first button, which Enter also picks, may go ahead with the text; if not, the dialog stays open.</param>
        public void Show(LocalisableString title, string? text, IEnumerable<(LocalisableString text, Color4 colour, Action<string> action)> options,
                         Predicate<string>? accept = null)
        {
            header.Clear();
            heading.Text = title;

            bool hasText = text != null;

            // pDialog is black at 240 / 255; only the password dialogs (JoinGameDialog, ChangePasswordDialog) are blue at 200.
            background.Colour = hasText ? new Color4(15, 59, 87, 200) : new Color4(0, 0, 0, 240);

            textBox.Text = text ?? string.Empty;
            textBox.Alpha = passwordLabel.Alpha = hasText ? 1 : 0;

            // pDialog: the buttons start 180 units down below a text box, 80 without one.
            buttons.Y = hasText ? 180 : 80;
            buttons.Clear();
            submit = null;

            foreach (var (optionText, colour, action) in options)
            {
                Action<string> act = action;
                bool first = submit == null;

                Action<string> choose = value =>
                {
                    if (first && accept?.Invoke(value) == false)
                        return;

                    Hide();
                    act(value);
                };

                buttons.Add(new LegacyDialogButton(optionText, colour, () => choose(textBox.Text)) { Origin = Anchor.TopLeft });
                submit ??= choose;
            }

            Show();

            if (hasText)
                Schedule(() => GetContainingFocusManager()?.ChangeFocus(textBox));
        }

        /// <param name="headerContent">what is drawn in the heading's place, in 1024 x 768 units.</param>
        /// <param name="options">the buttons.</param>
        public void Show(Drawable headerContent, IEnumerable<(LocalisableString text, Color4 colour, Action<string> action)> options)
        {
            Show(default, null, options);
            header.Child = headerContent;
        }

        protected override void PopIn() => this.FadeIn(200);

        protected override void PopOut() => this.FadeOut(200);

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape)
            {
                Hide();
                return true;
            }

            return base.OnKeyDown(e);
        }
    }
}
