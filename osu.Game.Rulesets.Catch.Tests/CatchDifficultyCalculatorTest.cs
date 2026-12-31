// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Catch.Difficulty;
using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Catch.Tests
{
    public class CatchDifficultyCalculatorTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Catch.Tests";

        [TestCase(4.01137669257173d, 127, "diffcalc-test")]
        public void Test(double expectedStarRating, int expectedMaxCombo, string name)
            => base.Test(expectedStarRating, expectedMaxCombo, name);

        [TestCase(5.1807725425763715d, 127, "diffcalc-test")]
        public void TestClockRateAdjusted(double expectedStarRating, int expectedMaxCombo, string name)
            => Test(expectedStarRating, expectedMaxCombo, name, new CatchModDoubleTime());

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

        [Test]
        public void TestCatchLegacyScoreSimulatorReuseIsPure()
        {
            var map = GetBeatmap("diffcalc-test");
            var playable = map.GetPlayableBeatmap(new CatchRuleset().RulesetInfo);
            var simulator = new CatchLegacyScoreSimulator();

            var first = simulator.Simulate(map, playable);
            var second = simulator.Simulate(map, playable);

            Assert.That(second.MaxCombo, Is.EqualTo(first.MaxCombo));
            Assert.That(second.BonusScore, Is.EqualTo(first.BonusScore));
            Assert.That(second.ComboScore, Is.EqualTo(first.ComboScore));
            Assert.That(second.AccuracyScore, Is.EqualTo(first.AccuracyScore));
        }

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new CatchDifficultyCalculator(new CatchRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new CatchRuleset();
    }
}
