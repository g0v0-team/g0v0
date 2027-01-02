// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

#nullable disable

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections;
using osu.Game.Overlays.Settings.Sections.Input;
using osu.Game.Overlays.Settings.Sections.UserInterface;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.UI;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Settings
{
    [TestFixture]
    public partial class TestSceneSettingsPanel : OsuManualInputManagerTestScene
    {
        private SettingsPanel settings;
        private DialogOverlay dialogOverlay;

        [Resolved]
        private OsuConfigManager config { get; set; }

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create settings", () =>
            {
                settings?.Expire();

                Add(settings = new SettingsOverlay
                {
                    State = { Value = Visibility.Visible }
                });
            });
        }

        [Test]
        public void TestBasic()
        {
            AddStep("do nothing", () => { });
            AddToggleStep("toggle visibility", visible => settings.State.Value = visible ? Visibility.Visible : Visibility.Hidden);
        }

        [Test]
        public void TestStableStyleAnimations()
        {
            OsuSettingsSubsection section = null;
            FormCheckBox toggle = null;
            SettingsItemV2 snakingOut = null;
            SettingsItemV2[] independent = null;
            AddUntilStep("wait for osu settings", () => (section = settings.SectionsContainer.ChildrenOfType<OsuSettingsSubsection>().SingleOrDefault())?.IsLoaded == true);
            AddStep("show animation settings", () =>
            {
                settings.SectionsContainer.ScrollTo(section);
                toggle = section.ChildrenOfType<FormCheckBox>().Single(c => c.Caption.Equals(RulesetSettingsStrings.StableStyleAnimations));
                snakingOut = section.ChildrenOfType<SettingsItemV2>().Single(i => i.ChildrenOfType<FormCheckBox>().Any(c => c.Caption.Equals(RulesetSettingsStrings.SnakingOutSliders)));
                var captions = new[]
                {
                    RulesetSettingsStrings.KeepOverlapCirclesVisible,
                    RulesetSettingsStrings.NegativeSpinnersInterruptSnaking,
                    RulesetSettingsStrings.ShowHiddenSliders,
                };
                independent = section.ChildrenOfType<SettingsItemV2>().Where(i => i.ChildrenOfType<FormCheckBox>().Any(c => captions.Contains(c.Caption))).ToArray();
            });
            AddAssert("legacy options merged", () =>
            {
                var merged = new[]
                {
                    RulesetSettingsStrings.LegacyHiddenSliderEndCircles,
                    RulesetSettingsStrings.LegacySliderTickFading,
                    RulesetSettingsStrings.LegacySliderTickVisibility,
                };
                return !section.ChildrenOfType<FormCheckBox>().Any(c => merged.Contains(c.Caption));
            });
            AddAssert("individual options available", () => snakingOut.CanBeShown.Value);
            AddStep("enable stable animations", () => toggle.Current.Value = true);
            AddAssert("snaking out hidden", () => !snakingOut.CanBeShown.Value);
            AddAssert("special map options remain available", () => independent.Length == 3 && independent.All(i => i.CanBeShown.Value));
            AddStep("restore individual settings", () => toggle.Current.Value = false);
            AddAssert("settings visible again", () => snakingOut.CanBeShown.Value);
        }

        [Test]
        public void TestHitAnimationSpeed()
        {
            OsuSettingsSubsection section = null;
            AddUntilStep("wait for osu settings", () => (section = settings.SectionsContainer.ChildrenOfType<OsuSettingsSubsection>().SingleOrDefault())?.IsLoaded == true);
            AddStep("show osu settings", () => settings.SectionsContainer.ScrollTo(section));
            OsuRulesetConfigManager osuConfig = null;
            SettingsItemV2 item = null;
            AddStep("find speed slider", () =>
            {
                osuConfig = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset());
                item = section.ChildrenOfType<SettingsItemV2>().Single(i => i.ChildrenOfType<FormSliderBar<double>>().Any());
            });
            AddStep("adjust speed", () => item.ChildrenOfType<FormSliderBar<double>>().Single().Current.Value = 1.25);
            AddAssert("speed saved", () => osuConfig.Get<double>(OsuRulesetSetting.HitAnimationSpeed), () => Is.EqualTo(1.25));
            AddStep("turn off animations", () => osuConfig.SetValue(OsuRulesetSetting.HitAnimations, false));
            AddAssert("slider hidden", () => !item.CanBeShown.Value);
            AddStep("turn on animations", () => osuConfig.SetValue(OsuRulesetSetting.HitAnimations, true));
            AddAssert("slider shown", () => item.CanBeShown.Value);
            AddAssert("speed retained", () => item.ChildrenOfType<FormSliderBar<double>>().Single().Current.Value, () => Is.EqualTo(1.25));
            AddStep("restore speed", () => osuConfig.SetValue(OsuRulesetSetting.HitAnimationSpeed, 1.0));
        }

        [Test]
        public void TestResultsStyle()
        {
            FormEnumDropdown<ResultsScreenStyle> dropdown = null;
            AddUntilStep("wait for interface settings", () => settings.SectionsContainer.ChildrenOfType<UserInterfaceSection>().Any(section => section.IsLoaded));
            AddStep("show results settings", () =>
            {
                var section = settings.SectionsContainer.ChildrenOfType<UserInterfaceSection>().Single();
                var results = section.ChildrenOfType<ResultsSettings>().Single();
                settings.SectionsContainer.ScrollTo(results);
                dropdown = results.ChildrenOfType<FormEnumDropdown<ResultsScreenStyle>>().Single();
            });

            foreach (var style in new[] { ResultsScreenStyle.V1, ResultsScreenStyle.V2, ResultsScreenStyle.Argon, ResultsScreenStyle.Legacy, ResultsScreenStyle.FollowSkin })
            {
                AddStep($"select {style}", () => dropdown.Current.Value = style);
                AddAssert($"{style} saved", () => config.Get<ResultsScreenStyle>(OsuSetting.ResultsScreenStyle) == style);
            }
        }

        [Test]
        public void TestFilteringGroupedSettings()
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            AddUntilStep("wait for items to load", () => settings.SectionsContainer.ChildrenOfType<IFilterable>().Any());

            AddStep("set filter", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = "rename");

            AddAssert("ensure skin dropdown also visible", () => settings.SectionsContainer
                                                                         .ChildrenOfType<IHasFilterTerms>()
                                                                         .Any(t =>
                                                                         {
                                                                             if (!t.FilterTerms.Select(s => s.ToString()).Contains("Current skin"))
                                                                                 return false;

                                                                             // ensure visibility the whole way up
                                                                             Drawable d = (Drawable)t;

                                                                             while (d!.Parent is not SettingsPanel)
                                                                             {
                                                                                 if (!d.IsPresent)
                                                                                     return false;

                                                                                 d = d.Parent;
                                                                             }

                                                                             return true;
                                                                         }));
        }

        [Test]
        public void TestFiltering([Values] bool beforeLoad)
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            if (beforeLoad)
                AddStep("set filter", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = "scaling");

            AddUntilStep("wait for items to load", () => settings.SectionsContainer.ChildrenOfType<IFilterable>().Any());

            if (!beforeLoad)
                AddStep("set filter", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = "scaling");

            AddAssert("ensure all items match filter", () => settings.SectionsContainer
                                                                     .ChildrenOfType<SettingsSection>().Where(f => f.IsPresent)
                                                                     .All(section =>
                                                                         section.Children.Where(f => f.IsPresent)
                                                                                .OfType<ISettingsItem>()
                                                                                .OfType<IFilterable>()
                                                                                .All(f => f.FilterTerms.Any(t => t.ToString().Contains("scaling")))
                                                                     ));

            AddAssert("ensure section is current", () => settings.CurrentSection.Value is GraphicsSection);
            AddAssert("ensure section is placed first", () => settings.CurrentSection.Value.Y == 0);
        }

        [Test]
        public void TestFilterAfterLoad()
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            AddUntilStep("wait for items to load", () => settings.SectionsContainer.ChildrenOfType<IFilterable>().Any());

            AddStep("set filter", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First().Current.Value = "scaling");
        }

        [Test]
        public void ToggleVisibility()
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            AddWaitStep("wait some", 5);
            AddToggleStep("toggle visibility", _ => settings.ToggleVisibility());
        }

        [Test]
        public void TestTextboxFocusAfterNestedPanelBackButton()
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            AddUntilStep("sections loaded", () => settings.SectionsContainer.Children.Count > 0);
            AddUntilStep("top-level textbox focused", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);

            AddStep("open key binding subpanel", () =>
            {
                settings.SectionsContainer
                        .ChildrenOfType<InputSection>().FirstOrDefault()?
                        .ChildrenOfType<OsuButton>().FirstOrDefault()?
                        .TriggerClick();
            });

            AddUntilStep("binding panel textbox focused", () => settings
                                                                .ChildrenOfType<KeyBindingPanel>().FirstOrDefault()?
                                                                .ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);

            AddStep("Press back", () => settings
                                        .ChildrenOfType<KeyBindingPanel>().FirstOrDefault()?
                                        .ChildrenOfType<SettingsSidebar.BackButton>().FirstOrDefault()?.TriggerClick());

            AddUntilStep("top-level textbox focused", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);
        }

        [Test]
        public void TestTextboxFocusAfterNestedPanelEscape()
        {
            AddStep("reset mouse", () => InputManager.MoveMouseTo(settings));

            AddUntilStep("sections loaded", () => settings.SectionsContainer.Children.Count > 0);
            AddUntilStep("top-level textbox focused", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);

            AddStep("open key binding subpanel", () =>
            {
                settings.SectionsContainer
                        .ChildrenOfType<InputSection>().FirstOrDefault()?
                        .ChildrenOfType<OsuButton>().FirstOrDefault()?
                        .TriggerClick();
            });

            AddUntilStep("binding panel textbox focused", () => settings
                                                                .ChildrenOfType<KeyBindingPanel>().FirstOrDefault()?
                                                                .ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);

            AddStep("Escape", () => InputManager.Key(Key.Escape));

            AddUntilStep("top-level textbox focused", () => settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().FirstOrDefault()?.HasFocus == true);
        }

        [Test]
        public void TestSearchTextBoxSelectedOnShow()
        {
            SettingsSearchTextBox searchTextBox = null!;

            AddStep("set text", () => (searchTextBox = settings.SectionsContainer.ChildrenOfType<SettingsSearchTextBox>().First()).Current.Value = "some text");
            AddAssert("no text selected", () => searchTextBox.SelectedText == string.Empty);
            AddRepeatStep("toggle visibility", () => settings.ToggleVisibility(), 2);
            AddAssert("search text selected", () => searchTextBox.SelectedText == searchTextBox.Current.Value);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(dialogOverlay = new DialogOverlay
            {
                Depth = -1
            });

            Dependencies.CacheAs<IDialogOverlay>(dialogOverlay);
        }
    }
}
