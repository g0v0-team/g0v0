// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Catch.Beatmaps;
using osu.Game.Rulesets.Catch.Difficulty;
using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Catch.Objects;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Catch.Tests
{
    [TestFixture]
    public class CatchRateAndLimitDifficultyTest
    {
        [Test]
        public void TestWindDownIsRatedBetweenItsRates()
        {
            double start = calculate(new CatchModDoubleTime { SpeedChange = { Value = 1.5 } }).StarRating;
            double end = calculate(new CatchModHalfTime { SpeedChange = { Value = 0.75 } }).StarRating;
            double ramp = calculate(new ModWindDown { InitialRate = { Value = 1.5 }, FinalRate = { Value = 0.75 } }).StarRating;

            Assert.That(ramp, Is.LessThan(start * 0.95));
            Assert.That(ramp, Is.GreaterThan(end));
        }

        [Test]
        public void TestExtendedCircleSizeRatedAtNormalLimit()
        {
            var extended = new CatchModDifficultyAdjust { ExtendedLimits = { Value = true } };
            extended.CircleSize.Value = 11;
            var normal = new CatchModDifficultyAdjust();
            normal.CircleSize.Value = 10;

            Assert.That(calculate(extended).StarRating, Is.EqualTo(calculate(normal).StarRating).Within(1e-9));
        }

        [Test]
        public void TestExtendedApproachRateRatedAtNormalLimit()
        {
            var extended = new CatchModDifficultyAdjust { ExtendedLimits = { Value = true } };
            extended.ApproachRate.Value = 11;
            var normal = new CatchModDifficultyAdjust();
            normal.ApproachRate.Value = 10;

            Assert.That(performance(extended), Is.EqualTo(performance(normal)).Within(1e-9));
        }

        private static IWorkingBeatmap beatmap()
        {
            var random = new Random(7);
            var beatmap = new CatchBeatmap
            {
                BeatmapInfo =
                {
                    Ruleset = new CatchRuleset().RulesetInfo,
                    Difficulty = new BeatmapDifficulty { CircleSize = 4, ApproachRate = 9 },
                },
            };

            double time = 1000;

            for (int i = 0; i < 500; i++)
            {
                beatmap.HitObjects.Add(new Fruit { StartTime = time, OriginalX = random.Next(0, 512) });
                time += random.Next(0, 3) == 0 ? 120 : 240;
            }

            return new TestWorkingBeatmap(beatmap);
        }

        private static DifficultyAttributes calculate(params Mod[] mods)
            => new CatchDifficultyCalculator(new CatchRuleset().RulesetInfo, beatmap()).Calculate(mods);

        private static double performance(params Mod[] mods)
        {
            var working = beatmap();
            var attributes = new CatchDifficultyCalculator(new CatchRuleset().RulesetInfo, working).Calculate(mods);
            int fruits = working.Beatmap.HitObjects.Count;

            var score = new ScoreInfo(working.Beatmap.BeatmapInfo, new CatchRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 0.98,
                MaxCombo = fruits - 10,
                Statistics = { [HitResult.Great] = fruits - 10, [HitResult.Miss] = 10 },
            };

            return new CatchPerformanceCalculator().Calculate(score, attributes).Total;
        }
    }
}
