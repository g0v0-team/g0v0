// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.FirstRunSetup;
using osu.Game.Rulesets;
using osu.Game.Screens;
using osu.Game.Screens.Menu;

namespace osu.Game.Overlays
{
    [Cached]
    public partial class FirstRunSetupOverlay : WizardOverlay
    {
        [Resolved]
        private IPerformFromScreenRunner performer { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private RulesetStore? rulesets { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        [Cached]
        public readonly FirstRunSetupState SetupState = new FirstRunSetupState();

        private readonly Bindable<bool> showFirstRunSetup = new Bindable<bool>();

        private bool toolbarHidden;

        private MainMenu? hiddenMenu;

        public FirstRunSetupOverlay()
            : base(OverlayColourScheme.Blue)
        {
        }

        [BackgroundDependencyLoader(permitNulls: true)]
        private void load(LegacyImportManager? legacyImportManager)
        {
            AddStep<ScreenWelcome>();
            AddStep<ScreenPreferences>();
            AddStep<ScreenAccount>();
            if (legacyImportManager?.SupportsImportFromStable == true || legacyImportManager?.SupportsImportFromLazer == true)
                AddStep<ScreenImport>();
            AddStep<ScreenCustomise>();
            AddStep<ScreenRulesets>();
            AddStep<ScreenFeatures>();
            AddStep<ScreenFinish>();

            Header.Title = FirstRunSetupOverlayStrings.FirstRunSetupTitle;
            Header.Description = FirstRunSetupOverlayStrings.FirstRunSetupDescription;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            config.BindWith(OsuSetting.ShowFirstRunSetup, showFirstRunSetup);

            if (showFirstRunSetup.Value) Show();
        }

        public override void Show()
        {
            // if we are valid for display, only do so after reaching the main menu.
            performer.PerformFromScreen(screen =>
            {
                // Hides the toolbar for us.
                if (screen is MainMenu menu)
                {
                    menu.ReturnToOsuLogo();
                    hiddenMenu = menu;
                    menu.ContentHidden = true;
                }

                if (CurrentStepIndex == null)
                    SetupState.Reset(config, rulesets);

                if (game?.Toolbar != null)
                {
                    game.Toolbar.ForceHidden = true;
                    toolbarHidden = true;
                }

                base.Show();
            }, new[] { typeof(MainMenu) });
        }

        protected override void PopOut()
        {
            base.PopOut();

            if (hiddenMenu != null)
            {
                hiddenMenu.ContentHidden = false;
                hiddenMenu = null;
            }

            if (toolbarHidden)
            {
                game?.Toolbar?.ForceHidden = false;
                toolbarHidden = false;
            }
        }

        protected override void WizardDismissed(bool completed)
        {
            base.WizardDismissed(completed);

            showFirstRunSetup.Value = false;

            if (completed)
                SetupState.SubmitQuestionnaire();
        }
    }
}
