// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Moq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.FirstRunSetup;
using osu.Game.Overlays.Settings.Templates;
using osu.Game.Overlays.Settings.Templates.Stable;
using osu.Game.Screens;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Tests.Beatmaps;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneFirstRunSetupOverlay : ScreenTestScene
    {
        private TestFirstRunSetupOverlayScreen screen = null!;
        private FirstRunSetupOverlay overlay => screen.Overlay;

        private readonly Mock<TestPerformerFromScreenRunner> performer = new Mock<TestPerformerFromScreenRunner>();

        protected OsuConfigManager LocalConfig;

        [BackgroundDependencyLoader]
        private void load()
        {
            Dependencies.Cache(LocalConfig = new OsuConfigManager(LocalStorage));
            Dependencies.CacheAs<IPerformFromScreenRunner>(performer.Object);
            Dependencies.CacheAs<BeatmapStore>(new TestBeatmapStore());
            Dependencies.Cache(new AccountCreationOverlay());
            // Provide a stable settings template to ensure the wizard always opts back into the lazer one.
            Dependencies.CacheAs<ISettingsTemplate>(StableSettingsTemplate.DEFAULT);
        }

        [SetUpSteps]
        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("setup dependencies", () =>
            {
                performer.Reset();

                performer.Setup(g => g.PerformFromScreen(It.IsAny<Action<IScreen>>(), It.IsAny<IEnumerable<Type>>()))
                         .Callback((Action<IScreen> action, IEnumerable<Type> _) => action(null));
            });

            AddStep("reset first run", () => LocalConfig.SetValue(OsuSetting.ShowFirstRunSetup, true));

            createScreen();
        }

        [Test]
        public void TestBasic()
        {
            AddUntilStep("overlay visible", () => overlay.State.Value == Visibility.Visible);
            AddAssert("welcome screen shown", () => overlay.CurrentScreen is ScreenWelcome);
            AddAssert("footer visible", () => ScreenFooter.State.Value == Visibility.Visible);
            AddAssert("logo present", () => overlay.ChildrenOfType<OsuLogo>().Any());
            AddAssert("close button present", () => overlay.CloseButton != null);
        }

        [Test]
        public void TestDoesntOpenOnSecondRun()
        {
            AddStep("set first run", () => LocalConfig.SetValue(OsuSetting.ShowFirstRunSetup, true));

            finishWizard();

            AddAssert("first run false", () => !LocalConfig.Get<bool>(OsuSetting.ShowFirstRunSetup));

            AddStep("exit screen", () => Stack.Exit());
            createScreen();

            AddWaitStep("wait some", 5);

            AddAssert("overlay didn't show", () => overlay.State.Value == Visibility.Hidden);
        }

        [Test]
        public void TestSteppingThroughScreens()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            stepToNextScreen<ScreenPreferences>();
            AddAssert("next disabled before answering", () => !overlay.NextButton.AsNonNull().Enabled.Value);
            answerPreferences();

            AddAssert("next enabled after answering", () => overlay.NextButton.AsNonNull().Enabled.Value);

            stepToNextScreen<ScreenAccount>();
            stepToNextScreen<ScreenCustomise>();
            stepToNextScreen<ScreenRulesets>();
            stepToNextScreen<ScreenFeatures>();
            stepToNextScreen<ScreenFinish>();

            AddAssert("next hidden on finish", () => overlay.NextButton.AsNonNull().Alpha == 0);

            AddStep("click done", () =>
            {
                var doneButton = overlay.CurrentScreen.ChildrenOfType<RoundedButton>()
                                        .Single(b => b.Text.ToString() == FirstRunSetupOverlayStrings.FinishButton.ToString());
                doneButton.TriggerClick();
            });

            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
            AddAssert("wizard completed", () => overlay.Completed);
            AddAssert("first run false", () => !LocalConfig.Get<bool>(OsuSetting.ShowFirstRunSetup));
        }

        [Test]
        public void TestQuestionnaireRevealsQuestionsInOrder()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            stepToNextScreen<ScreenPreferences>();

            AddAssert("q2 hidden", () => numberOfVisibleAccordions() == 1);
            AddStep("answer q1", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<RhythmGameExperience?>>().First().TriggerClick());
            AddUntilStep("q2 visible", () => numberOfVisibleAccordions() == 2);
            AddStep("answer q2", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<ClientPreference?>>().First().TriggerClick());
            AddUntilStep("q3 visible", () => numberOfVisibleAccordions() == 3);
            AddStep("answer q3", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<PlannedUsage?>>().First().TriggerClick());
            AddAssert("all answers recorded", () => overlay.SetupState.HasAnswers);
        }

        [Test]
        public void TestRecommendedStyleFollowsQuestionnaire()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            stepToNextScreen<ScreenPreferences>();

            AddStep("answer q1", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<RhythmGameExperience?>>().First().TriggerClick());
            AddUntilStep("q2 visible", () => numberOfVisibleAccordions() == 2);
            AddStep("prefer stable", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<ClientPreference?>>()
                                                  .Single(o => o.Title.ToString() == FirstRunSetupOverlayStrings.AnswerPreferStable.ToString())
                                                  .TriggerClick());
            AddUntilStep("q3 visible", () => numberOfVisibleAccordions() == 3);
            AddStep("answer q3", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<PlannedUsage?>>().First().TriggerClick());

            stepToNextScreen<ScreenAccount>();
            stepToNextScreen<ScreenCustomise>();

            AddAssert("stable preset selected", () => overlay.SetupState.SelectedStyle.Value == InterfaceStylePreset.Stable);
            AddAssert("legacy main menu enabled", () => LocalConfig.Get<bool>(OsuSetting.LegacyMainMenu));
            AddAssert("results style legacy", () => LocalConfig.Get<ResultsScreenStyle>(OsuSetting.ResultsScreenStyle) == ResultsScreenStyle.Legacy);
        }

        [Test]
        public void TestRestartPromptAppearsWhenRequired()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            AddStep("change theme music", () => LocalConfig.SetValue(OsuSetting.UseCustomThemeMusic, !LocalConfig.Get<bool>(OsuSetting.UseCustomThemeMusic)));

            stepToNextScreen<ScreenPreferences>();
            answerPreferences();
            stepToNextScreen<ScreenAccount>();
            stepToNextScreen<ScreenCustomise>();
            stepToNextScreen<ScreenRulesets>();
            stepToNextScreen<ScreenFeatures>();
            stepToNextScreen<ScreenFinish>();

            AddAssert("restart buttons visible", () => overlay.CurrentScreen.ChildrenOfType<RoundedButton>()
                                                              .Count(b => b.Alpha > 0 && b.Text.ToString() == FirstRunSetupOverlayStrings.RestartNow.ToString())
                                                       == 1);
            AddAssert("done button hidden", () => overlay.CurrentScreen.ChildrenOfType<RoundedButton>()
                                                         .Single(b => b.Text.ToString() == FirstRunSetupOverlayStrings.FinishButton.ToString()).Alpha
                                                  == 0);

            AddStep("click restart later", () =>
            {
                overlay.CurrentScreen.ChildrenOfType<RoundedButton>()
                       .Single(b => b.Text.ToString() == FirstRunSetupOverlayStrings.RestartLater.ToString())
                       .TriggerClick();
            });

            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
        }

        [Test]
        public void TestBackButtonAndExitConfirmation()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            stepToNextScreen<ScreenPreferences>();

            AddStep("step back via keyboard", () => InputManager.Key(Key.Escape));
            AddUntilStep("back at welcome", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            AddAssert("overlay still visible", () => overlay.State.Value == Visibility.Visible);

            AddStep("press escape at first screen", () => InputManager.Key(Key.Escape));
            AddUntilStep("exit dialog shown", () => visibleDialog() != null);

            AddStep("cancel exit", () => visibleDialog().AsNonNull().Buttons.Single(b => b is PopupDialogCancelButton).TriggerClick());
            AddUntilStep("dialog dismissed", () => visibleDialog() == null);
            AddAssert("overlay still visible", () => overlay.State.Value == Visibility.Visible);

            AddStep("press escape at first screen", () => InputManager.Key(Key.Escape));
            AddUntilStep("exit dialog shown", () => visibleDialog() != null);
            AddStep("confirm exit", () => visibleDialog().AsNonNull().Buttons.Single(b => b is PopupDialogOkButton).TriggerClick());

            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
            AddAssert("first run false", () => !LocalConfig.Get<bool>(OsuSetting.ShowFirstRunSetup));
        }

        [Test]
        public void TestReopenAfterCompletion()
        {
            finishWizard();

            AddStep("allow first run", () => LocalConfig.SetValue(OsuSetting.ShowFirstRunSetup, true));
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("welcome shown again", () => overlay.State.Value == Visibility.Visible && overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            stepToNextScreen<ScreenPreferences>();
            answerPreferences();
            AddAssert("answers recorded again", () => overlay.SetupState.HasAnswers);
        }

        [Test]
        public void TestCloseButtonConfirmsExit()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            AddStep("click close button", () => overlay.CloseButton.AsNonNull().TriggerClick());
            AddUntilStep("exit dialog shown", () => visibleDialog() != null);

            AddStep("cancel", () => visibleDialog().AsNonNull().Buttons.Single(b => b is PopupDialogCancelButton).TriggerClick());
            AddUntilStep("dialog dismissed", () => visibleDialog() == null);
            AddAssert("overlay still visible", () => overlay.State.Value == Visibility.Visible);

            AddStep("click close button", () => overlay.CloseButton.AsNonNull().TriggerClick());
            AddUntilStep("exit dialog shown", () => visibleDialog() != null);
            AddStep("confirm", () => visibleDialog().AsNonNull().Buttons.Single(b => b is PopupDialogOkButton).TriggerClick());

            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
        }

        [Test]
        public void TestClickAwayDoesNotDismiss()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            AddStep("click outside content", () =>
            {
                InputManager.MoveMouseTo(new Vector2(overlay.ScreenSpaceDrawQuad.TopLeft.X + 5, overlay.ScreenSpaceDrawQuad.Centre.Y));
                InputManager.Click(MouseButton.Left);
            });

            AddWaitStep("wait some", 5);
            AddAssert("overlay not dismissed", () => overlay.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestViewAllLanguagesOpensLanguageScreen()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            AddAssert("well-supported languages shown", () => overlay.CurrentScreen.ChildrenOfType<LanguageButton>().Count() == 3);

            AddStep("view all languages", () => viewAllLanguagesButton().TriggerClick());
            AddUntilStep("language screen loaded", () => overlay.CurrentScreen is ScreenLanguageSelection selection && selection.IsLoaded);
            AddAssert("all languages listed", () => overlay.CurrentScreen.ChildrenOfType<LanguageButton>().Count() == Enum.GetValues<Language>().Length);

            AddStep("step back via escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("back at welcome", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            AddAssert("overlay still visible", () => overlay.State.Value == Visibility.Visible);
            AddAssert("exit dialog not shown", () => visibleDialog() == null);
        }

        [Test]
        public void TestLanguageSelectionContinuesToNextStep()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            AddStep("view all languages", () => viewAllLanguagesButton().TriggerClick());
            AddUntilStep("language screen loaded", () => overlay.CurrentScreen is ScreenLanguageSelection selection && selection.IsLoaded);

            AddStep("select traditional chinese", () => overlay.CurrentScreen.ChildrenOfType<LanguageButton>()
                                                               .Single(b => b.Language == Language.zh_hant)
                                                               .TriggerClick());
            AddWaitStep("wait for selection state", 3);
            AddAssert("language selected", () => overlay.CurrentScreen.ChildrenOfType<LanguageButton>()
                                                        .Single(b => b.Language == Language.zh_hant)
                                                        .Selected);

            stepToNextScreen<ScreenPreferences>();

            AddStep("step back via escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("back at welcome", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            AddAssert("language selection is remembered", () => overlay.CurrentScreen.ChildrenOfType<LanguageButton>()
                                                                       .Single(b => b.Language == Language.zh_hant)
                                                                       .Selected);
        }

        private RoundedButton viewAllLanguagesButton() =>
            overlay.CurrentScreen.ChildrenOfType<RoundedButton>().Single();

        [Test]
        public void TestWizardAlwaysUsesLazerSettingsTemplate()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);

            stepToNextScreen<ScreenPreferences>();
            answerPreferences();
            stepToNextScreen<ScreenAccount>();
            stepToNextScreen<ScreenCustomise>();
            stepToNextScreen<ScreenRulesets>();

            AddAssert("no stable settings items shown", () => !overlay.CurrentScreen.ChildrenOfType<StableSettingsItem>().Any());
        }

        private PopupDialog visibleDialog() =>
            DialogOverlay.ChildrenOfType<PopupDialog>().SingleOrDefault(d => d.State.Value == Visibility.Visible);

        private int numberOfVisibleAccordions() =>
            overlay.CurrentScreen?.ChildrenOfType<FormAccordion>().Count(a => a.Alpha > 0) ?? 0;

        private void stepToNextScreen<T>()
            where T : WizardScreen
        {
            AddUntilStep("next enabled", () => overlay.CurrentScreen?.IsLoaded == true && overlay.NextButton?.Enabled.Value == true);
            AddStep("click next", () => overlay.NextButton!.TriggerClick());
            AddUntilStep($"reached {typeof(T).Name}", () => overlay.CurrentScreen is T s && s.IsLoaded);
        }

        private void answerPreferences()
        {
            AddStep("answer q1", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<RhythmGameExperience?>>().First().TriggerClick());
            AddUntilStep("q2 visible", () => numberOfVisibleAccordions() == 2);
            AddStep("answer q2", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<ClientPreference?>>().First().TriggerClick());
            AddUntilStep("q3 visible", () => numberOfVisibleAccordions() == 3);
            AddStep("answer q3", () => overlay.CurrentScreen.ChildrenOfType<FormRadioOption<PlannedUsage?>>().First().TriggerClick());
            AddWaitStep("wait for bindings", 2);
        }

        private void finishWizard()
        {
            AddUntilStep("welcome loaded", () => overlay.CurrentScreen is ScreenWelcome welcome && welcome.IsLoaded);
            stepToNextScreen<ScreenPreferences>();
            answerPreferences();
            stepToNextScreen<ScreenAccount>();
            stepToNextScreen<ScreenCustomise>();
            stepToNextScreen<ScreenRulesets>();
            stepToNextScreen<ScreenFeatures>();
            stepToNextScreen<ScreenFinish>();

            AddStep("click done", () => overlay.CurrentScreen.ChildrenOfType<RoundedButton>()
                                               .Single(b => b.Text.ToString() == FirstRunSetupOverlayStrings.FinishButton.ToString()).TriggerClick());
            AddUntilStep("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
        }

        private void createScreen()
        {
            AddStep("push screen", () => LoadScreen(screen = new TestFirstRunSetupOverlayScreen()));
            AddUntilStep("wait until screen is loaded", () => screen.IsLoaded, () => Is.True);
        }

        private partial class TestFirstRunSetupOverlayScreen : OsuScreen
        {
            public FirstRunSetupOverlay Overlay = null!;

            [CanBeNull]
            private IDisposable overlayRegistration;

            [CanBeNull]
            [Resolved]
            private IOverlayManager overlayManager { get; set; }

            [Cached]
            private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

            public TestFirstRunSetupOverlayScreen()
            {
                FooterContent.Value = ScreenFooterContent.Argon();
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                LoadComponent(Overlay = new FirstRunSetupOverlay());
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                overlayRegistration = overlayManager?.RegisterBlockingOverlay(Overlay);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                overlayRegistration?.Dispose();
            }
        }

        // interface mocks break hot reload, mocking this stub implementation instead works around it.
        // see: https://github.com/moq/moq4/issues/1252
        [UsedImplicitly]
        public class TestPerformerFromScreenRunner : IPerformFromScreenRunner
        {
            public virtual void PerformFromScreen(Action<IScreen> action, IEnumerable<Type> validScreens = null)
            {
            }
        }
    }
}
