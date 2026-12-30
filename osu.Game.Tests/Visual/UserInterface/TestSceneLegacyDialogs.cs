// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    [TestFixture]
    public partial class TestSceneLegacyDialogs : OsuManualInputManagerTestScene
    {
        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private DialogOverlay overlay = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("disable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, false));
            AddStep("create dialog overlay", () => Child = overlay = new DialogOverlay());
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("disable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, false));
        }

        [Test]
        public void TestLegacyStyle()
        {
            TestDialog dialog = null!;
            bool confirmed = false;

            AddStep("enable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, true));
            AddStep("push dialog", () => overlay.Push(dialog = new TestDialog(() => confirmed = true)));
            AddUntilStep("legacy style used", () => dialog.UsesLegacyStyle);
            AddUntilStep("legacy buttons shown", () => dialog.ChildrenOfType<LegacyDialogButton>().Count() == 2);
            AddAssert("modern buttons not in hierarchy", () => !dialog.ChildrenOfType<PopupDialogButton>().Any());
            AddAssert("buttons numbered", () => dialog.ChildrenOfType<LegacyDialogButton>().Select(b => b.Text.ToString()).SequenceEqual(new[] { "1. Confirm", "2. Cancel" }));
            AddUntilStep("header shown", () => dialog.ChildrenOfType<OsuTextFlowContainer>().Any(t => flowText(t).Contains(@"legacy test dialog")));
            AddUntilStep("body shown", () => dialog.ChildrenOfType<OsuTextFlowContainer>().Any(t => flowText(t).Contains(@"Some body text")));

            AddStep("click outside", () =>
            {
                InputManager.MoveMouseTo(overlay.ScreenSpaceDrawQuad.TopLeft + new Vector2(10));
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("dialog still displayed", () => overlay.CurrentDialog == dialog);

            AddStep("move to confirm button", () => InputManager.MoveMouseTo(dialog.ChildrenOfType<LegacyDialogButton>().First()));
            AddStep("click confirm", () => InputManager.Click(MouseButton.Left));
            AddUntilStep("confirmed", () => confirmed);
            AddUntilStep("dialog dismissed", () => overlay.CurrentDialog == null);
        }

        private static string flowText(OsuTextFlowContainer flow) => string.Concat(flow.ChildrenOfType<SpriteText>().Select(s => s.Text.ToString()));

        [Test]
        public void TestLegacyDangerousButtonRequiresHold()
        {
            TestDialog dialog = null!;
            bool confirmed = false;

            AddStep("enable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, true));
            AddStep("push dangerous dialog", () => overlay.Push(dialog = new TestDialog(() => confirmed = true, dangerous: true)));
            AddUntilStep("legacy style used", () => dialog.UsesLegacyStyle);
            AddUntilStep("legacy buttons shown", () => dialog.ChildrenOfType<LegacyDialogButton>().Count() == 2);

            AddStep("move to confirm button", () => InputManager.MoveMouseTo(dialog.ChildrenOfType<LegacyDialogButton>().First()));
            AddStep("click confirm", () => InputManager.Click(MouseButton.Left));
            AddAssert("not confirmed after click", () => !confirmed);

            AddStep("hold confirm", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("confirmed after hold", () => confirmed);
            AddUntilStep("dialog dismissed", () => overlay.CurrentDialog == null);
            AddStep("release confirm", () => InputManager.ReleaseButton(MouseButton.Left));
        }

        [Test]
        public void TestPerformOkAction()
        {
            TestDialog dialog = null!;
            bool confirmed = false;

            AddStep("enable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, true));
            AddStep("push dialog", () => overlay.Push(dialog = new TestDialog(() => confirmed = true)));
            AddUntilStep("legacy buttons shown", () => dialog.ChildrenOfType<LegacyDialogButton>().Count() == 2);

            AddStep("perform ok action", () => dialog.PerformOkAction());
            AddUntilStep("confirmed", () => confirmed);
            AddUntilStep("dialog dismissed", () => overlay.CurrentDialog == null);
        }

        [Test]
        public void TestModernWhenDisabled()
        {
            TestDialog dialog = null!;

            AddStep("push dialog", () => overlay.Push(dialog = new TestDialog()));
            AddUntilStep("dialog loaded", () => dialog.IsLoaded);
            AddAssert("not legacy", () => !dialog.UsesLegacyStyle);
            AddAssert("modern buttons shown", () => dialog.ChildrenOfType<PopupDialogButton>().Any());
            AddAssert("no legacy buttons", () => !dialog.ChildrenOfType<LegacyDialogButton>().Any());
        }

        [Test]
        public void TestDialogWithMainContentStaysModern()
        {
            TestDialog dialog = null!;

            AddStep("enable legacy dialogs", () => config.SetValue(OsuSetting.LegacyDialogs, true));
            AddStep("push dialog with main content", () => overlay.Push(dialog = new TestDialog(withMainContent: true)));
            AddUntilStep("dialog loaded", () => dialog.IsLoaded);
            AddAssert("not legacy", () => !dialog.UsesLegacyStyle);
            AddAssert("modern buttons shown", () => dialog.ChildrenOfType<PopupDialogButton>().Any());
            AddAssert("no legacy buttons", () => !dialog.ChildrenOfType<LegacyDialogButton>().Any());
        }

        private partial class TestDialog : PopupDialog
        {
            public TestDialog(Action? onConfirm = null, bool dangerous = false, bool withMainContent = false)
            {
                HeaderText = @"This is a legacy test dialog";
                BodyText = @"Some body text";

                Buttons = dangerous
                    ? new PopupDialogButton[]
                    {
                        new PopupDialogDangerousButton { Text = @"Confirm", Action = onConfirm },
                        new PopupDialogCancelButton { Text = @"Cancel" },
                    }
                    : new PopupDialogButton[]
                    {
                        new PopupDialogOkButton { Text = @"Confirm", Action = onConfirm },
                        new PopupDialogCancelButton { Text = @"Cancel" },
                    };

                if (withMainContent)
                {
                    MainContent.Add(new Box
                    {
                        Size = new Vector2(100, 50),
                        Colour = Color4.White,
                    });
                }
            }
        }
    }
}
