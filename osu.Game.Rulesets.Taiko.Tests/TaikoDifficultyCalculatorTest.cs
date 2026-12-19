// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Taiko.Difficulty;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Taiko.Tests
{
    public class TaikoDifficultyCalculatorTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Taiko";

        [TestCase(3.3104088578606179d, 200, "diffcalc-test")]
        [TestCase(3.3104088578606179d, 200, "diffcalc-test-strong")]
        public void Test(double expectedStarRating, int expectedMaxCombo, string name)
            => base.Test(expectedStarRating, expectedMaxCombo, name);

        [TestCase(4.4563258113317108d, 200, "diffcalc-test")]
        [TestCase(4.4563258113317108d, 200, "diffcalc-test-strong")]
        public void TestClockRateAdjusted(double expectedStarRating, int expectedMaxCombo, string name)
            => Test(expectedStarRating, expectedMaxCombo, name, new TaikoModDoubleTime());

        [TestCase(1)]
        [TestCase(173)]
        [TestCase(399)]
        [TestCase(749)]
        public void TestOffsetDoesNotChangeRating(int offset)
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var expected = CreateDifficultyCalculator(beatmap).Calculate();

            foreach (var hitObject in beatmap.Beatmap.HitObjects)
                hitObject.StartTime += offset;

            var shifted = CreateDifficultyCalculator(beatmap).Calculate();
            Assert.That(shifted.StarRating, Is.EqualTo(expected.StarRating).Within(CHECK_PRECISION));
        }

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new TaikoDifficultyCalculator(new TaikoRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new TaikoRuleset();
    }
}
