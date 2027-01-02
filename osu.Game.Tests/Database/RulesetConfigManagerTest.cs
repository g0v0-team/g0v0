// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Game.Configuration;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Configuration;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Configuration;

namespace osu.Game.Tests.Database
{
    public class RulesetConfigManagerTest : RealmTest
    {
        [TestCase("FullHD", ViewportMode.Default, "Default")]
        [TestCase("Custom", ViewportMode.Custom, "Custom")]
        public void TestSavedEnumValue(string savedValue, ViewportMode expected, string expectedSavedValue)
        {
            RunTestWithRealm((realm, _) =>
            {
                var ruleset = CreateRuleset();
                var store = new SettingsStore(realm);

                realm.Write(r => r.Add(new RealmRulesetSetting
                {
                    RulesetName = ruleset.ShortName,
                    Variant = 0,
                    Key = nameof(TestSetting.ViewportMode),
                    Value = savedValue,
                }));

                using (var config = new TestConfigManager(store, ruleset))
                {
                    Assert.That(config.Get<ViewportMode>(TestSetting.ViewportMode), Is.EqualTo(expected));
                    Assert.That(config.Get<bool>(TestSetting.OtherSetting), Is.True);
                    config.Save();
                }

                Assert.That(realm.Run(r => r.All<RealmRulesetSetting>().Single(s => s.Key == nameof(TestSetting.ViewportMode)).Value),
                    Is.EqualTo(expectedSavedValue));

                using (var reloaded = new TestConfigManager(store, ruleset))
                    Assert.That(reloaded.Get<ViewportMode>(TestSetting.ViewportMode), Is.EqualTo(expected));
            });
        }

        [TestCase(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true)]
        [TestCase(OsuRulesetSetting.LegacySliderTickVisibility, true)]
        [TestCase(OsuRulesetSetting.LegacySliderTickFading, true)]
        [TestCase(OsuRulesetSetting.KeepOverlapCirclesVisible, false)]
        [TestCase(OsuRulesetSetting.NegativeSpinnersInterruptSnaking, false)]
        public void TestStableAnimationMigration(OsuRulesetSetting setting, bool merged)
        {
            RunTestWithRealm((realm, _) =>
            {
                var ruleset = new OsuRuleset().RulesetInfo;
                var store = new SettingsStore(realm);
                using (var old = new OsuRulesetConfigManager(store, ruleset))
                {
                    old.SetValue(setting, true);
                    old.Save();
                }

                using (var migrated = new OsuRulesetConfigManager(store, ruleset))
                {
                    Assert.That(migrated.Get<bool>(OsuRulesetSetting.StableStyleAnimations), Is.EqualTo(merged));
                    Assert.That(migrated.Get<bool>(setting), Is.EqualTo(!merged));
                    migrated.SetValue(OsuRulesetSetting.StableStyleAnimations, false);
                    migrated.Save();
                }

                using var reloaded = new OsuRulesetConfigManager(store, ruleset);
                Assert.That(reloaded.Get<bool>(OsuRulesetSetting.StableStyleAnimations), Is.False);
                Assert.That(reloaded.Get<bool>(setting), Is.EqualTo(!merged));
            });
        }

        private class TestConfigManager : RulesetConfigManager<TestSetting>
        {
            public TestConfigManager(SettingsStore store, RulesetInfo ruleset)
                : base(store, ruleset)
            {
            }

            protected override void InitialiseDefaults()
            {
                SetDefault(TestSetting.ViewportMode, ViewportMode.Default);
                SetDefault(TestSetting.OtherSetting, true);
            }
        }

        private enum TestSetting
        {
            ViewportMode,
            OtherSetting,
        }

        public enum ViewportMode
        {
            Default,
            Custom,
        }
    }
}
