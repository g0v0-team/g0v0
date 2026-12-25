// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko.Beatmaps;
using osu.Game.Rulesets.Taiko.Difficulty;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Rulesets.Taiko.Objects;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Taiko.Tests
{
    [TestFixture]
    public class TaikoRateAndLimitDifficultyTest
    {
        [Test]
        public void TestWindDownIsRatedBetweenItsRates()
        {
            double start = starRating(new TaikoModDoubleTime { SpeedChange = { Value = 1.5 } });
            double end = starRating(new TaikoModHalfTime { SpeedChange = { Value = 0.75 } });
            double ramp = starRating(new ModWindDown { InitialRate = { Value = 1.5 }, FinalRate = { Value = 0.75 } });

            // Rated at its rate at time zero, a ramp was as hard as its fastest part.
            Assert.That(ramp, Is.LessThan(start * 0.95));
            Assert.That(ramp, Is.GreaterThan(end));
        }

        [Test]
        public void TestExtendedOverallDifficultyRatedAtNormalLimit()
        {
            var extended = new TaikoModDifficultyAdjust { ExtendedLimits = { Value = true } };
            extended.OverallDifficulty.Value = 11;
            var normal = new TaikoModDifficultyAdjust();
            normal.OverallDifficulty.Value = 10;

            Assert.That(performance(extended), Is.EqualTo(performance(normal)).Within(1e-9));
        }

        private static IWorkingBeatmap beatmap()
        {
            var random = new Random(5);
            var beatmap = new TaikoBeatmap
            {
                BeatmapInfo =
                {
                    Ruleset = new TaikoRuleset().RulesetInfo,
                    Difficulty = new BeatmapDifficulty { OverallDifficulty = 8 },
                },
            };

            double time = 1000;

            for (int i = 0; i < 600; i++)
            {
                beatmap.HitObjects.Add(new Hit { StartTime = time, Type = random.Next(0, 2) == 0 ? HitType.Centre : HitType.Rim });
                time += random.Next(0, 3) == 0 ? 90 : 180;
            }

            return new TestWorkingBeatmap(beatmap);
        }

        private static double starRating(params Mod[] mods) => calculate(beatmap(), mods).StarRating;

        private static DifficultyAttributes calculate(IWorkingBeatmap working, Mod[] mods)
            => new TaikoDifficultyCalculator(new TaikoRuleset().RulesetInfo, working).Calculate(mods);

        private static double performance(params Mod[] mods)
        {
            var working = beatmap();
            var attributes = calculate(working, mods);
            int notes = working.Beatmap.HitObjects.Count;

            var score = new ScoreInfo(working.Beatmap.BeatmapInfo, new TaikoRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 0.98,
                MaxCombo = notes,
                Statistics = { [HitResult.Great] = notes - 24, [HitResult.Ok] = 24 },
            };

            return new TaikoPerformanceCalculator().Calculate(score, attributes).Total;
        }
    }
}
