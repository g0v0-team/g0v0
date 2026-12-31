// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    /// <summary>
    /// Misses rated as a thinned beatmap, the accuracy curve, and Fitts' law for small circles.
    /// </summary>
    [TestFixture]
    public class OsuThinningTest
    {
        [TestCase(50, 50)]
        [TestCase(60, 37.89291416275995)]
        public void TestThinningKeepsFullScoreDiagnostics(int misses, double expected)
        {
            var attributes = new OsuDifficultyAttributes
            {
                HitCircleCount = 100,
                ThinnedDifficulty = [
                    new OsuDifficultyAttributes { HitCircleCount = 25 },
                    new OsuDifficultyAttributes { HitCircleCount = 50 },
                    new OsuDifficultyAttributes { HitCircleCount = 75 },
                ]
            };
            var score = new ScoreInfo { Statistics = { [HitResult.Miss] = misses } };
            var full = new OsuPerformanceAttributes
            {
                Total = 100,
                Aim = 70,
                Speed = 30,
                EffectiveMissCount = 42,
                SpeedDeviation = 17,
                ComboBasedEstimatedMissCount = 43,
                ScoreBasedEstimatedMissCount = 44,
                AimEstimatedSliderBreaks = 7,
                SpeedEstimatedSliderBreaks = 8
            };
            var result = OsuThinning.Apply(score, attributes, full, (_, a) => new OsuPerformanceAttributes
            {
                Total = a.HitCircleCount,
                Aim = a.HitCircleCount * 0.7,
                Speed = a.HitCircleCount * 0.3,
                EffectiveMissCount = 1,
                SpeedDeviation = 2,
                ComboBasedEstimatedMissCount = 3,
                ScoreBasedEstimatedMissCount = 4,
                AimEstimatedSliderBreaks = 5,
                SpeedEstimatedSliderBreaks = 6,
            });
            Assert.That(result, Is.SameAs(full));
            Assert.That(result.Total, Is.EqualTo(expected).Within(1e-12));
            Assert.That(result.Aim, Is.EqualTo(expected * 0.7).Within(1e-12));
            Assert.That(result.Speed, Is.EqualTo(expected * 0.3).Within(1e-12));
            Assert.That(result.EffectiveMissCount, Is.EqualTo(42));
            Assert.That(result.SpeedDeviation, Is.EqualTo(17));
            Assert.That(result.ComboBasedEstimatedMissCount, Is.EqualTo(43));
            Assert.That(result.ScoreBasedEstimatedMissCount, Is.EqualTo(44));
            Assert.That(result.AimEstimatedSliderBreaks, Is.EqualTo(7));
            Assert.That(result.SpeedEstimatedSliderBreaks, Is.EqualTo(8));
        }

        [Test]
        public void TestFittsScalingAboveCircleSizeSevenIsUnchanged()
        {
            double radius = OsuDifficultyHitObject.FITTS_RADIUS + 10;
            Assert.That(OsuDifficultyHitObject.ScaleJump(200, radius), Is.EqualTo(200 * OsuDifficultyHitObject.NORMALISED_RADIUS / (float)radius).Within(1e-3));
        }

        [TestCase(50f)]
        [TestCase(200f)]
        [TestCase(500f)]
        public void TestFittsScalingGrowsSlowerThanRadiusBelowCircleSizeSeven(float distance)
        {
            double previous = OsuDifficultyHitObject.ScaleJump(distance, OsuDifficultyHitObject.FITTS_RADIUS);

            for (double radius = OsuDifficultyHitObject.FITTS_RADIUS - 1; radius >= 2; radius -= 1)
            {
                double scaled = OsuDifficultyHitObject.ScaleJump(distance, radius);

                Assert.That(scaled, Is.GreaterThan(previous), "smaller circles are still harder");
                Assert.That(scaled, Is.LessThan(distance * OsuDifficultyHitObject.NORMALISED_RADIUS / radius), "but less than in proportion to the radius");
                previous = scaled;
            }
        }

        [TestCase(1e-3f)]
        [TestCase(1e-9f)]
        [TestCase(1e-30f)]
        public void TestFittsScalingOfTinyMovesIsFinite(float distance)
        {
            // A circle size of 7 read from a beatmap can come out a hair smaller than FITTS_RADIUS.
            double radius = OsuDifficultyHitObject.FITTS_RADIUS * (1 - 1e-7);
            float scaled = OsuDifficultyHitObject.ScaleJump(distance, radius);

            Assert.That(float.IsFinite(scaled));
            Assert.That(scaled, Is.EqualTo(distance * OsuDifficultyHitObject.NORMALISED_RADIUS / radius).Within(1e-3).Percent);
        }

        [Test]
        public void TestSmallerCirclesStillRaiseAim()
        {
            double aim7 = calculate(jumps(7)).AimDifficulty;
            double aim10 = calculate(jumps(10)).AimDifficulty;

            Assert.That(aim10, Is.GreaterThan(aim7));
        }

        [Test]
        public void TestAccuracyCurve()
        {
            Assert.That(OsuPerformanceCalculator.AccuracyCurveMultiplier(1), Is.EqualTo(1));
            Assert.That(OsuPerformanceCalculator.AccuracyCurveMultiplier(0.6), Is.EqualTo(1));
            Assert.That(OsuPerformanceCalculator.AccuracyCurveMultiplier(0.3), Is.EqualTo(1.0 / 16).Within(1e-12));
            Assert.That(OsuPerformanceCalculator.AccuracyCurveMultiplier(0), Is.Zero);
        }

        [Test]
        public void TestThinnedDifficultiesFallWithObjectsKept()
        {
            var attributes = calculate(jumps(4));
            var thinned = attributes.ThinnedDifficulty!;

            Assert.That(thinned, Has.Length.EqualTo(OsuThinning.KEEP_FRACTIONS.Length));

            for (int i = 1; i < thinned.Length; i++)
            {
                Assert.That(thinned[i].HitCircleCount, Is.GreaterThan(thinned[i - 1].HitCircleCount));
                Assert.That(thinned[i].StarRating, Is.GreaterThan(thinned[i - 1].StarRating));
            }

            Assert.That(thinned[^1].StarRating, Is.LessThan(attributes.StarRating));
        }

        [Test]
        public void TestRelaxHasNoThinnedDifficulties()
        {
            Assert.That(calculate(jumps(4), new OsuModRelax()).ThinnedDifficulty, Is.Null);
        }

        [Test]
        public void TestThinningKeepsEverySpinner()
        {
            var objects = Enumerable.Range(0, 100).Select(i => i % 10 == 0 ? new Spinner { StartTime = i * 100, EndTime = i * 100 + 50 } : (OsuHitObject)new HitCircle { StartTime = i * 100 }).ToList();
            var kept = OsuThinning.Thin(objects, 30);

            Assert.That(kept.Count(h => h is Spinner), Is.EqualTo(10));
            Assert.That(kept.Count(h => h is HitCircle), Is.EqualTo(30));
            Assert.That(kept, Is.Ordered.By(nameof(HitObject.StartTime)));
        }

        [Test]
        public void TestThinningKeepsTheObjectsThatNeedLeastMovement()
        {
            // Every other circle sits in the centre: keeping half keeps those.
            var objects = parked(100).Beatmap.HitObjects;
            var kept = OsuThinning.Thin(objects, 50);

            Assert.That(kept.Cast<OsuHitObject>().All(h => h.Position == new Vector2(256, 192)));
        }

        [Test]
        public void TestThinnedSubsetsAreNested()
        {
            var objects = jumps(4).Beatmap.HitObjects;
            var larger = OsuThinning.Thin(objects, 200);
            var smaller = OsuThinning.Thin(objects, 120);

            Assert.That(smaller, Is.SubsetOf(larger));
            Assert.That(OsuThinning.Thin(objects, 120), Is.EqualTo(smaller), "the same every time");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestHidingEasyObjectsAmongHardOnesDoesNotHelpTheEasyHalf(bool modSpecific)
        {
            // A score that hits only the circles parked in the centre has played a stack, however the map is laid out.
            var beatmap = parked(600);
            var attributes = calculate(beatmap);
            var withoutThinning = calculate(beatmap);
            withoutThinning.ThinnedDifficulty = null;

            double total = rate(beatmap, attributes, 300, modSpecific).Total;

            Assert.That(total, Is.Positive);
            Assert.That(total, Is.LessThan(rate(beatmap, withoutThinning, 300, modSpecific).Total * 0.85));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestNoMissesAreNotThinned(bool modSpecific)
        {
            var beatmap = jumps(4);
            var attributes = calculate(beatmap);
            var withoutThinning = calculate(beatmap);
            withoutThinning.ThinnedDifficulty = null;

            Assert.That(rate(beatmap, attributes, 0, modSpecific).Total, Is.EqualTo(rate(beatmap, withoutThinning, 0, modSpecific).Total));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestMissesOnAnEvenlyHardMapKeepTheirMissPenalty(bool modSpecific)
        {
            // The thinned map stays hard, so the usual miss penalty is already the lower rating, and more misses still lose pp.
            var beatmap = jumps(4);
            var attributes = calculate(beatmap);
            var withoutThinning = calculate(beatmap);
            withoutThinning.ThinnedDifficulty = null;

            double previous = double.MaxValue;

            for (int misses = 0; misses < 400; misses += 20)
            {
                double total = rate(beatmap, attributes, misses, modSpecific).Total;

                Assert.That(total, Is.EqualTo(rate(beatmap, withoutThinning, misses, modSpecific).Total));
                Assert.That(total, Is.LessThan(previous).Or.Zero);
                previous = total;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestMissingEveryOtherBackAndForthJumpRatesAsAStack(bool modSpecific)
        {
            // Hitting only one side of back-and-forth jumps leaves a stack, played with the cursor parked.
            var beatmap = backAndForth(60);
            var attributes = calculate(beatmap);
            var withoutThinning = calculate(beatmap);
            withoutThinning.ThinnedDifficulty = null;

            var thinned = attributes.ThinnedDifficulty!;
            int half = Array.IndexOf(OsuThinning.KEEP_FRACTIONS, 0.5);
            Assert.That(thinned[half].StarRating, Is.LessThan(thinned[half + 1].StarRating * 0.3), "half or fewer kept is a stack");

            for (int i = 1; i < thinned.Length; i++)
                Assert.That(thinned[i].StarRating, Is.GreaterThan(thinned[i - 1].StarRating), "with no dip on the way");

            double full = rate(beatmap, withoutThinning, 200, modSpecific).Total;
            double total = rate(beatmap, attributes, 200, modSpecific).Total;
            Assert.That(total, Is.Positive);
            Assert.That(total, Is.LessThan(full * 0.7));

            // Thinning only ever lowers the rating, and missing more past the stack never climbs back out of it.
            double previous = double.MaxValue;

            for (int misses = 0; misses < 400; misses += 5)
            {
                double rated = rate(beatmap, attributes, misses, modSpecific).Total;

                Assert.That(rated, Is.LessThanOrEqualTo(rate(beatmap, withoutThinning, misses, modSpecific).Total));
                Assert.That(rated, Is.LessThanOrEqualTo(previous), $"{misses} misses");
                previous = rated;
            }
        }

        [TestCase(false, 80, 64)]
        [TestCase(true, 80, 64)]
        [TestCase(false, 88, 80)]
        public void TestAngleBonusContinuity(bool relax, int longer, int shorter)
        {
            Mod[] mods = relax ? [new OsuModRelax()] : [];
            double aim(double offset) => calculate(alternatingJumps(longer, shorter, offset), mods).AimDifficulty;

            double centre = aim(0);
            Assert.That(centre, Is.Positive);
            Assert.That(aim(-0.001), Is.EqualTo(centre).Within(0.001));
            Assert.That(aim(0.001), Is.EqualTo(centre).Within(0.001));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestReplacingMehWithMissCannotIncreaseRating(bool modSpecific)
        {
            var beatmap = alternatingJumps(80, 64, 0);
            var attributes = calculate(beatmap);
            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();

            double total(int great, int meh)
            {
                int misses = 12 - great - meh;
                var score = new ScoreInfo(beatmap.Beatmap.BeatmapInfo, new OsuRuleset().RulesetInfo)
                {
                    Accuracy = (6 * great + meh) / 72.0,
                    MaxCombo = great + meh,
                    Statistics =
                    {
                        [HitResult.Great] = great,
                        [HitResult.Meh] = meh,
                        [HitResult.Miss] = misses,
                    },
                };

                return calculator.Calculate(score, attributes).Total;
            }

            for (int great = 0; great < 12; great++)
            {
                double previous = total(great, 0);
                for (int meh = 1; meh <= 12 - great; meh++)
                {
                    double current = total(great, meh);
                    Assert.That(current, Is.GreaterThanOrEqualTo(previous - 1e-6), $"{great} great, {meh} meh");
                    previous = current;
                }
            }
        }

        private static IWorkingBeatmap alternatingJumps(int longer, int shorter, double offset)
        {
            var beatmap = new Beatmap { BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo } };
            int[] x = { 30, 220, 465, 180 };
            double time = 1000;

            for (int i = 0; i < 12; i++)
            {
                time += i % 2 == 0 ? longer : shorter;
                beatmap.HitObjects.Add(new HitCircle
                {
                    StartTime = time + (i == 5 ? offset : 0),
                    Position = new Vector2(x[i % 4], 70 + i % 3 * 70),
                });
            }

            return new TestWorkingBeatmap(beatmap);
        }

        [Test]
        public void TestThinnedDifficultiesRoundTrip()
        {
            var beatmap = jumps(4);
            var attributes = calculate(beatmap, new OsuModHidden());
            var onlineInfo = new APIBeatmap { CircleCount = attributes.HitCircleCount, SliderCount = attributes.SliderCount, SpinnerCount = attributes.SpinnerCount };

            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), onlineInfo);

            Assert.That(copy.ThinnedDifficulty, Has.Length.EqualTo(attributes.ThinnedDifficulty!.Length));
            Assert.That(rate(beatmap, copy, 37, true, new OsuModHidden()).Total, Is.EqualTo(rate(beatmap, attributes, 37, true, new OsuModHidden()).Total).Within(1e-9));

            // A missing value leaves the thinned difficulties out, rather than half of them.
            var incomplete = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            incomplete.Remove(3000);
            copy.FromDatabaseAttributes(incomplete, onlineInfo);
            Assert.That(copy.ThinnedDifficulty, Is.Null);

            string json = Newtonsoft.Json.JsonConvert.SerializeObject(attributes);
            var fromJson = Newtonsoft.Json.JsonConvert.DeserializeObject<OsuDifficultyAttributes>(json)!;
            Assert.That(rate(beatmap, fromJson, 37, true, new OsuModHidden()).Total, Is.EqualTo(rate(beatmap, attributes, 37, true, new OsuModHidden()).Total).Within(1e-9));
        }

        [Test]
        public void TestTimedAttributesThinOnlyTheirPrefix()
        {
            var beatmap = jumps(4);
            var timed = new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap).CalculateTimed();
            var halfway = (OsuDifficultyAttributes)timed[timed.Count / 2].Attributes;

            Assert.That(halfway.ThinnedDifficulty!.Last().HitCircleCount, Is.LessThan(halfway.HitCircleCount));
            Assert.That(halfway.ThinnedDifficulty!.Last().HitCircleCount, Is.EqualTo((int)Math.Round(0.8 * halfway.HitCircleCount)));
        }

        [Test]
        public void TestLowMissScoreDoesNotForcePendingThinnedDifficulties()
        {
            var beatmap = parked(100);
            var realAttributes = calculate(beatmap);
            var realThinned = realAttributes.ThinnedDifficulty!;
            int[] counts = OsuThinning.KeptCounts(100);

            int[] evalCounts = new int[realThinned.Length];

            OsuDifficultyAttributes makeCountingAttrs()
            {
                Array.Clear(evalCounts);
                return new OsuDifficultyAttributes
                {
                    StarRating = realAttributes.StarRating,
                    AimDifficulty = realAttributes.AimDifficulty,
                    SpeedDifficulty = realAttributes.SpeedDifficulty,
                    ReadingDifficulty = realAttributes.ReadingDifficulty,
                    SliderFactor = realAttributes.SliderFactor,
                    AimDifficultStrainCount = realAttributes.AimDifficultStrainCount,
                    SpeedDifficultStrainCount = realAttributes.SpeedDifficultStrainCount,
                    SpeedNoteCount = realAttributes.SpeedNoteCount,
                    ReadingDifficultNoteCount = realAttributes.ReadingDifficultNoteCount,
                    HitCircleCount = realAttributes.HitCircleCount,
                    SliderCount = realAttributes.SliderCount,
                    SpinnerCount = realAttributes.SpinnerCount,
                    MaxCombo = realAttributes.MaxCombo,
                    PendingThinnedCounts = counts,
                    PendingThinnedDifficulty = realThinned.Select((t, i) => new Lazy<OsuDifficultyAttributes>(() =>
                    {
                        evalCounts[i]++;
                        return t;
                    })).ToArray(),
                };
            }

            // 1 miss => keep = 99 > 80: must not force any pending thinned difficulty.
            var oneMiss = makeCountingAttrs();
            rate(beatmap, oneMiss, 1, false);
            Assert.That(evalCounts.Sum(), Is.Zero);

            // 20 misses => keep = 80 (exact last endpoint): must evaluate only the last entry.
            var twentyMiss = makeCountingAttrs();
            rate(beatmap, twentyMiss, 20, false);
            Assert.That(evalCounts[^1], Is.EqualTo(1));
            Assert.That(evalCounts.Take(evalCounts.Length - 1).Sum(), Is.Zero);

            // Cached/deserialized attributes without PendingThinnedCounts still produce identical results
            // and actually apply the thinning cap when misses fall inside the thinning range.
            var info = new APIBeatmap
            {
                CircleCount = realAttributes.HitCircleCount,
                SliderCount = realAttributes.SliderCount,
                SpinnerCount = realAttributes.SpinnerCount,
            };
            var cached = new OsuDifficultyAttributes { Mods = realAttributes.Mods };
            cached.FromDatabaseAttributes(realAttributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), info);

            var unthinned = new OsuDifficultyAttributes { Mods = realAttributes.Mods };
            unthinned.FromDatabaseAttributes(realAttributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), info);
            unthinned.ThinnedDifficulty = null;

            double unthinnedTotal = rate(beatmap, unthinned, 50, false).Total;
            double cachedTotal = rate(beatmap, cached, 50, false).Total;
            double lazyTotal = rate(beatmap, makeCountingAttrs(), 50, false).Total;
            Assert.That(cachedTotal, Is.LessThan(unthinnedTotal));
            Assert.That(cachedTotal, Is.EqualTo(lazyTotal).Within(1e-6));
        }

        private static OsuDifficultyAttributes calculate(IWorkingBeatmap beatmap, params Mod[] mods)
            => (OsuDifficultyAttributes)new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap).Calculate(mods);

        private static PerformanceAttributes rate(IWorkingBeatmap beatmap, OsuDifficultyAttributes attributes, int misses, bool modSpecific, params Mod[] mods)
        {
            int objects = attributes.HitCircleCount + attributes.SliderCount + attributes.SpinnerCount;
            var score = new ScoreInfo(beatmap.Beatmap.BeatmapInfo, new OsuRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1 - (double)misses / objects,
                MaxCombo = misses == 0 ? attributes.MaxCombo : attributes.MaxCombo / (misses + 1),
                Statistics =
                {
                    [HitResult.Great] = objects - misses,
                    [HitResult.Miss] = misses,
                    [HitResult.SliderTailHit] = attributes.SliderCount,
                },
            };

            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();
            return calculator.Calculate(score, attributes);
        }

        /// <summary>
        /// Jumps to random positions, so that every part of the map is about as hard as any other
        /// and no regular thinning lands on a repeated pattern.
        /// </summary>
        private static IWorkingBeatmap jumps(float circleSize, double spacing = 150, int count = 400)
        {
            var random = new Random(1);

            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
                Difficulty = new BeatmapDifficulty { CircleSize = circleSize, ApproachRate = 9, OverallDifficulty = 8 },
                StackLeniency = 0,
            };

            for (int i = 0; i < count; i++)
                beatmap.HitObjects.Add(new HitCircle { StartTime = 1000 + i * spacing, Position = new Vector2(random.NextSingle() * 512, random.NextSingle() * 384) });

            return new TestWorkingBeatmap(beatmap);
        }

        /// <summary>
        /// Random jumps with a circle parked in the centre between every two of them.
        /// </summary>
        private static IWorkingBeatmap parked(int count)
        {
            var random = new Random(7);

            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
                Difficulty = new BeatmapDifficulty { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 8 },
                StackLeniency = 0,
            };

            for (int i = 0; i < count; i++)
                beatmap.HitObjects.Add(new HitCircle { StartTime = 1000 + i * 60, Position = i % 2 == 0 ? new Vector2(256, 192) : new Vector2(random.NextSingle() * 512, random.NextSingle() * 384) });

            return new TestWorkingBeatmap(beatmap);
        }

        /// <summary>
        /// Jumps back and forth between two points: missing every other circle leaves a stack.
        /// </summary>
        private static IWorkingBeatmap backAndForth(double spacing)
        {
            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
                Difficulty = new BeatmapDifficulty { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 8 },
                StackLeniency = 0,
            };

            for (int i = 0; i < 400; i++)
                beatmap.HitObjects.Add(new HitCircle { StartTime = 1000 + i * spacing, Position = i % 2 == 0 ? new Vector2(64, 192) : new Vector2(448, 192) });

            return new TestWorkingBeatmap(beatmap);
        }
    }
}
