// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko.Difficulty;
using osu.Game.Rulesets.Taiko.Difficulty.Evaluators;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Rulesets.Taiko.Objects;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Taiko.Tests
{
    public class TaikoDifficultyCalculatorTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Taiko";

        [TestCase(3.3152891375914968d, 200, "diffcalc-test")]
        [TestCase(3.3152891375914968d, 200, "diffcalc-test-strong")]
        public void Test(double expectedStarRating, int expectedMaxCombo, string name)
            => base.Test(expectedStarRating, expectedMaxCombo, name);

        [TestCase(4.4662978545313488d, 200, "diffcalc-test")]
        [TestCase(4.4662978545313488d, 200, "diffcalc-test-strong")]
        public void TestClockRateAdjusted(double expectedStarRating, int expectedMaxCombo, string name)
            => Test(expectedStarRating, expectedMaxCombo, name, new TaikoModDoubleTime());

        [TestCase(1)]
        [TestCase(2)]
        public void TestNoTransitionsHaveZeroSkillRatings(int count)
        {
            var map = GetBeatmap("diffcalc-test");
            var objects = ((Beatmap)map.Beatmap).HitObjects;
            objects.RemoveRange(count, objects.Count - count);
            var difficulty = (TaikoDifficultyAttributes)CreateDifficultyCalculator(map).Calculate();

            Assert.That(difficulty.StarRating, Is.Zero);
            Assert.That(difficulty.RhythmDifficulty, Is.Zero);
            Assert.That(difficulty.ReadingDifficulty, Is.Zero);
            Assert.That(difficulty.MechanicalDifficulty, Is.Zero);
        }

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
        public void TestColourEvaluatorNeverNegative()
        {
            var ruleset = new TaikoRuleset();
            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = new BeatmapDifficulty { OverallDifficulty = 5 },
            };

            // Build a colour pattern with a 1:3 rhythm ratio jump (triggers ratio >= 3 in ColourEvaluator).
            double time = 1000;

            for (int i = 0; i < 40; i++)
            {
                beatmap.HitObjects.Add(new Hit
                {
                    StartTime = time,
                    Type = (i / 2) % 2 == 0 ? HitType.Centre : HitType.Rim,
                });
                time += i % 4 == 0 ? 300 : 100;
            }

            var working = new TestWorkingBeatmap(beatmap);
            var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo);
            var calculator = new ExposedTaikoDifficultyCalculator(ruleset.RulesetInfo, working);

            foreach (var obj in calculator.GetObjects(playable, []))
                Assert.That(ColourEvaluator.EvaluateDifficultyOf(obj), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void TestTaikoPerformanceGuardsZeroStarRatingAndMonoClamp()
        {
            var ruleset = new TaikoRuleset();
            var map = GetBeatmap("diffcalc-test");
            var calculator = new TaikoPerformanceCalculator();

            double calc(TaikoDifficultyAttributes attrs, int great)
            {
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = [new TaikoModFlashlight()],
                    Statistics = { [HitResult.Great] = great, [HitResult.Ok] = 100 - great },
                };
                return calculator.Calculate(score, attrs).Total;
            }

            var zeroStar = new TaikoDifficultyAttributes { StarRating = 0, ConsistencyFactor = 0.5, MonoStaminaFactor = 0.5 };
            double zeroPP = calc(zeroStar, 100);
            Assert.That(double.IsFinite(zeroPP) && zeroPP >= 0, Is.True);

            var clampedMono = new TaikoDifficultyAttributes { StarRating = 5, RhythmDifficulty = 1, ConsistencyFactor = 0.8, MonoStaminaFactor = 2.0 };
            double previous = -1;

            for (int great = 0; great <= 100; great += 10)
            {
                double pp = calc(clampedMono, great);
                Assert.That(double.IsFinite(pp) && pp >= 0, Is.True);
                Assert.That(pp, Is.GreaterThanOrEqualTo(previous));
                previous = pp;
            }
        }

        [Test]
        public void TestTaikoLegacyScoreSimulatorReuseIsPure()
        {
            var map = GetBeatmap("diffcalc-test");
            var playable = map.GetPlayableBeatmap(new TaikoRuleset().RulesetInfo);
            var simulator = new TaikoLegacyScoreSimulator();

            var first = simulator.Simulate(map, playable);
            var second = simulator.Simulate(map, playable);

            Assert.That(second.MaxCombo, Is.EqualTo(first.MaxCombo));
            Assert.That(second.BonusScore, Is.EqualTo(first.BonusScore));
            Assert.That(second.ComboScore, Is.EqualTo(first.ComboScore));
            Assert.That(second.AccuracyScore, Is.EqualTo(first.AccuracyScore));
        }

        [Test]
        public void TestConvertStaminaSoftensUltraFastBurstsMonotonically()
        {
            var ruleset = new TaikoRuleset();
            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = new RulesetInfo { OnlineID = 0, ShortName = "osu" } },
                Difficulty = new BeatmapDifficulty { OverallDifficulty = 5 },
            };

            for (int i = 0; i < 240; i++)
            {
                beatmap.HitObjects.Add(new Hit
                {
                    StartTime = 1000 + i * 17.4,
                    Type = i % 2 == 0 ? HitType.Centre : HitType.Rim,
                });
            }

            var working = new TestWorkingBeatmap(beatmap);
            var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo);
            var calculator = new ExposedTaikoDifficultyCalculator(ruleset.RulesetInfo, working);
            var objects = new List<DifficultyHitObject>(calculator.GetObjects(playable, []));

            double nativeMax = 0;
            double convertMax = 0;

            foreach (var obj in objects)
            {
                nativeMax = System.Math.Max(nativeMax, StaminaEvaluator.EvaluateDifficultyOf(obj, false));
                convertMax = System.Math.Max(convertMax, StaminaEvaluator.EvaluateDifficultyOf(obj, true));
            }

            Assert.That(convertMax - 0.5, Is.LessThan((nativeMax - 0.5) * 0.9));

            var nm = (TaikoDifficultyAttributes)calculator.Calculate([]);
            var dt = (TaikoDifficultyAttributes)calculator.Calculate([new TaikoModDoubleTime()]);
            Assert.That(dt.StarRating, Is.GreaterThan(nm.StarRating));
            Assert.That(dt.StaminaDifficulty, Is.GreaterThanOrEqualTo(nm.StaminaDifficulty));
            Assert.That(nm.StaminaDifficulty, Is.LessThan(6));
            Assert.That(nm.StarRating, Is.LessThan(8));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestVeryLongBreakDoesNotInflateTaikoStarRating(bool alternatingColour)
        {
            var ruleset = new TaikoRuleset();

            TaikoDifficultyAttributes evalWithGap(double gapMs)
            {
                var beatmap = new Beatmap
                {
                    BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                    Difficulty = new BeatmapDifficulty { OverallDifficulty = 6 },
                };

                for (int i = 0; i < 40; i++)
                {
                    beatmap.HitObjects.Add(new Hit
                    {
                        StartTime = 1000 + i * 120,
                        Type = alternatingColour && i % 2 != 0 ? HitType.Rim : HitType.Centre,
                    });
                }

                double afterBreak = 1000 + 40 * 120 + gapMs;
                for (int i = 0; i < 40; i++)
                {
                    beatmap.HitObjects.Add(new Hit
                    {
                        StartTime = afterBreak + i * 120,
                        Type = alternatingColour && i % 2 != 0 ? HitType.Rim : HitType.Centre,
                    });
                }

                return (TaikoDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(beatmap)).Calculate();
            }

            var shortBreak = evalWithGap(20_000);
            // 1,200 s silent break underflows 0.4^t to exact 0.0 (and leaves Colour decaying across decades when alternating).
            var hugeBreak = evalWithGap(1_200_000);

            Assert.That(double.IsFinite(hugeBreak.StarRating), Is.True);
            Assert.That(hugeBreak.StarRating, Is.EqualTo(shortBreak.StarRating).Within(1e-3));
        }

        private class ExposedTaikoDifficultyCalculator : TaikoDifficultyCalculator
        {
            public ExposedTaikoDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
                : base(ruleset, beatmap)
            {
            }

            public IEnumerable<DifficultyHitObject> GetObjects(IBeatmap beatmap, Mod[] mods) => CreateDifficultyHitObjects(beatmap, mods);
        }

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new TaikoDifficultyCalculator(new TaikoRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new TaikoRuleset();
    }
}
