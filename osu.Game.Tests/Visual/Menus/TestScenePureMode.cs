// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestScenePureMode : OsuGameTestScene
    {
        private MainMenu menu => (MainMenu)Game.ScreenStack.CurrentScreen;

        private void prepareButton()
        {
            AddStep("set hold delay", () => Game.LocalConfig.SetValue(OsuSetting.UIHoldActivationDelay, 200.0));
            AddStep("move mouse to hold button", () => InputManager.MoveMouseTo(menu.PureModeButton.Button));
            AddWaitStep("wait for button fade in", 2);
        }

        private void enterPureMode()
        {
            prepareButton();

            AddStep("press hold button", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("pure mode active", () => menu.PureModeActive);
            AddStep("release hold button", () => InputManager.ReleaseButton(MouseButton.Left));
            AddUntilStep("menu elements hidden", () => menu.PureModeElementsHidden);
            AddUntilStep("player bar visible", () => menu.PureModeBar.BarVisible);
            AddWaitStep("wait for bar fade in", 2);
        }

        private void clickDrawable(Func<Drawable> getDrawable)
        {
            AddStep("move mouse to clickable", () => InputManager.MoveMouseTo(getDrawable()));
            AddStep("click", () => InputManager.Click(MouseButton.Left));
        }

        [Test]
        public void TestEnterAndExitByHolding()
        {
            enterPureMode();

            AddAssert("hold button active", () => menu.PureModeButton.Active);
            AddAssert("toolbar hidden", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddStep("try to show toolbar", () => Game.Toolbar.Show());
            AddAssert("toolbar stays hidden", () => Game.Toolbar.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("player bar active", () => menu.PureModeBar.Active);

            AddWaitStep("wait for hold to reset", 3);
            AddStep("move mouse to hold button", () => InputManager.MoveMouseTo(menu.PureModeButton.Button));
            AddStep("press hold button", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("pure mode exited", () => !menu.PureModeActive);
            AddStep("release hold button", () => InputManager.ReleaseButton(MouseButton.Left));

            AddAssert("hold button inactive", () => !menu.PureModeButton.Active);
            AddAssert("player bar inactive", () => !menu.PureModeBar.Active);
            AddUntilStep("menu elements visible", () => menu.PureModeElementsVisible);
            AddUntilStep("toolbar shown", () => Game.Toolbar.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestBackLeavesPureModeWithoutExitingGame()
        {
            enterPureMode();

            AddAssert("hold to exit disabled in pure mode", () => Game.ChildrenOfType<HoldToExitGameOverlay>().All(o => !o.Enabled));

            AddStep("press back", () => InputManager.Key(Key.Escape));
            AddUntilStep("pure mode exited", () => !menu.PureModeActive);

            AddAssert("still on main menu", () => Game.ScreenStack.CurrentScreen is MainMenu);
            AddAssert("exit dialog not shown", () => Game.Dependencies.Get<IDialogOverlay>().CurrentDialog == null);
            AddAssert("hold to exit not started", () => Game.ChildrenOfType<HoldToExitGameOverlay>().All(o => o.Progress.Value == 0));
            AddAssert("hold to exit restored", () => Game.ChildrenOfType<HoldToExitGameOverlay>().All(o => o.Enabled));

            AddUntilStep("menu elements visible", () => menu.PureModeElementsVisible);
            AddUntilStep("toolbar shown", () => Game.Toolbar.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestPlayerBarControls()
        {
            enterPureMode();

            bool shuffleBefore = false;
            AddStep("record shuffle state", () => shuffleBefore = Game.MusicController.Shuffle.Value);
            clickDrawable(() => menu.PureModeBar.ShuffleButton);
            AddUntilStep("shuffle toggled", () => Game.MusicController.Shuffle.Value != shuffleBefore);

            AddAssert("combined play button shows progress text", () => menu.PureModeBar.PlayButton.Text, () => Is.EqualTo("0:00 / 0:00"));

            AddStep("pause playback", () => Game.MusicController.Stop(true));
            AddAssert("playback paused", () => Game.MusicController.UserPauseRequested);
            clickDrawable(() => menu.PureModeBar.PlayButton);
            AddUntilStep("play requested via combined button", () => !Game.MusicController.UserPauseRequested);

            clickDrawable(() => menu.PureModeBar.PlaylistButton);
            AddUntilStep("now playing overlay shown", () => Game.Dependencies.Get<NowPlayingOverlay>().State.Value == Visibility.Visible);
            clickDrawable(() => menu.PureModeBar.PlaylistButton);
            AddUntilStep("now playing overlay hidden", () => Game.Dependencies.Get<NowPlayingOverlay>().State.Value == Visibility.Hidden);

            AddAssert("bar pinned by default", () => menu.PureModeBar.Pinned);
            AddAssert("pin button active by default", () => menu.PureModeBar.PinButton.IsActive);
            AddStep("move mouse away", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + new Vector2(20)));
            AddWaitStep("wait past reveal grace period", 3);
            AddAssert("bar stays visible when pinned", () => menu.PureModeBar.BarVisible);

            clickDrawable(() => menu.PureModeBar.PinButton);
            AddAssert("bar unpinned", () => !menu.PureModeBar.Pinned);
            AddAssert("pin button inactive", () => !menu.PureModeBar.PinButton.IsActive);

            AddStep("move mouse away", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + new Vector2(20)));
            AddUntilStep("bar hidden when unpinned", () => !menu.PureModeBar.BarVisible);

            AddStep("move mouse to bottom edge", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.Centre + new Vector2(0, Game.ScreenSpaceDrawQuad.Height / 2 - 10)));
            AddUntilStep("bar revealed", () => menu.PureModeBar.BarVisible);

            AddStep("move mouse away", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + new Vector2(20)));
            AddUntilStep("bar hidden after pointer leaves", () => !menu.PureModeBar.BarVisible);

            AddStep("move mouse to bottom edge", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.Centre + new Vector2(0, Game.ScreenSpaceDrawQuad.Height / 2 - 10)));
            AddUntilStep("bar revealed again", () => menu.PureModeBar.BarVisible);
            AddWaitStep("wait for bar to settle", 3);

            AddStep("move mouse to progress bar", () =>
            {
                ProgressBar seekBar = menu.PureModeBar.SeekBar;
                InputManager.MoveMouseTo(seekBar.ScreenSpaceDrawQuad.TopLeft + new Vector2(seekBar.DrawWidth * 0.25f, seekBar.DrawHeight / 2));
            });
            AddStep("press progress bar", () => InputManager.PressButton(MouseButton.Left));
            AddStep("drag progress bar", () =>
            {
                ProgressBar seekBar = menu.PureModeBar.SeekBar;
                InputManager.MoveMouseTo(seekBar.ScreenSpaceDrawQuad.TopLeft + new Vector2(seekBar.DrawWidth * 0.75f, seekBar.DrawHeight / 2));
            });
            AddUntilStep("seeking", () => menu.PureModeBar.SeekBar.Seeking);
            AddStep("release progress bar", () => InputManager.ReleaseButton(MouseButton.Left));
            AddUntilStep("seek committed", () => !menu.PureModeBar.SeekBar.Seeking);

            clickDrawable(() => menu.PureModeBar.PinButton);
            AddAssert("bar pinned again", () => menu.PureModeBar.Pinned);
            AddAssert("pin button active again", () => menu.PureModeBar.PinButton.IsActive);
            AddStep("move mouse away", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + new Vector2(20)));
            AddWaitStep("wait past reveal grace period", 3);
            AddAssert("bar stays visible after re-pinning", () => menu.PureModeBar.BarVisible);
        }

        [Test]
        public void TestLogoInteractionBlockedInPureMode()
        {
            enterPureMode();

            OsuLogo logo = null!;
            ButtonSystem buttons = null!;

            AddStep("capture logo and buttons", () =>
            {
                logo = menu.OwnedLogo;
                buttons = menu.ChildrenOfType<ButtonSystem>().Single();
            });

            AddAssert("logo input disabled", () => !logo.InputEnabled);

            ButtonSystemState stateBeforeClick = default;
            AddStep("record buttons state", () => stateBeforeClick = buttons.State);
            AddStep("move mouse to logo", () => InputManager.MoveMouseTo(logo));
            AddStep("click logo", () => InputManager.Click(MouseButton.Left));
            AddWaitStep("wait for potential transition", 3);

            AddAssert("logo not hovered", () => !logo.IsHovered);
            AddAssert("logo click had no effect", () => buttons.State, () => Is.EqualTo(stateBeforeClick));
            AddAssert("pure mode still active", () => menu.PureModeActive);

            AddStep("press back", () => InputManager.Key(Key.Escape));
            AddUntilStep("pure mode exited", () => !menu.PureModeActive);
            AddAssert("logo input restored", () => logo.InputEnabled);
        }

        [Test]
        public void TestHoldButtonFadesAwayInPureMode()
        {
            enterPureMode();

            AddAssert("hold button visible while hovered", () => menu.PureModeButton.Alpha, () => Is.GreaterThan(0.9f));

            AddStep("move mouse away", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + new Vector2(20)));
            AddUntilStep("hold button faded out", () => menu.PureModeButton.Alpha < 0.01f);

            AddStep("move mouse to hold button", () => InputManager.MoveMouseTo(menu.PureModeButton.Button));
            AddUntilStep("hold button faded in", () => menu.PureModeButton.Alpha > 0.9f);
        }

        [Test]
        public void TestLegacyMainMenuDisablesPureMode()
        {
            enterPureMode();

            AddStep("enable legacy main menu", () => Game.LocalConfig.SetValue(OsuSetting.LegacyMainMenu, true));
            AddUntilStep("pure mode exited", () => !menu.PureModeActive);
            AddUntilStep("hold button disabled", () => !menu.PureModeButton.Enabled);
            AddAssert("player bar inactive", () => !menu.PureModeBar.Active);

            AddStep("disable legacy main menu", () => Game.LocalConfig.SetValue(OsuSetting.LegacyMainMenu, false));
            AddUntilStep("hold button enabled", () => menu.PureModeButton.Enabled);
        }
    }
}
