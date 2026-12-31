// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators.Speed;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuPpStressRegressionTest
    {
        [TestCase(false, 0.37)]
        [TestCase(false, 10000.1)]
        [TestCase(true, 0.37)]
        [TestCase(true, 10000.1)]
        public void TestReadingAngleWindowDoesNotDependOnFractionalOffset(bool relax, double offset)
        {
            OsuDifficultyAttributes calculate(double shift)
            {
                var ruleset = new OsuRuleset();
                var map = new OsuBeatmap
                {
                    BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                    Difficulty = { CircleSize = 7, ApproachRate = 10, OverallDifficulty = 10 },
                    StackLeniency = 0,
                };
                var random = new Random(11);
                for (int i = 0; i < 120; i++)
                    map.HitObjects.Add(new HitCircle
                    {
                        StartTime = 1000 + shift + i * 62.5,
                        Position = new Vector2(20 + random.Next(472), 20 + random.Next(344))
                    });
                Mod[] mods = relax ? [new OsuModRelax(), new OsuModDoubleTime()] : [new OsuModDoubleTime()];
                return (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(new TestWorkingBeatmap(map)).Calculate(mods);
            }

            var original = calculate(0);
            var shifted = calculate(offset);
            Assert.That(shifted.ReadingDifficulty, Is.EqualTo(original.ReadingDifficulty).Within(1e-10));
            Assert.That(shifted.StarRating, Is.EqualTo(original.StarRating).Within(1e-10));
        }

        [Test]
        public void TestShortLongStationaryPairChangesSpeedButNotRegularSpacing()
        {
            var difficulty = new BeatmapDifficulty { OverallDifficulty = 9 };
            (OsuDifficultyHitObject current, OsuDifficultyHitObject next) create(double first, double second, Vector2 position)
            {
                var past = new HitCircle { StartTime = 100, Position = new Vector2(128, 128) };
                var head = new HitCircle { StartTime = 100 + first, Position = position };
                var following = new HitCircle { StartTime = 100 + first + second, Position = position };
                foreach (var hit in new[] { past, head, following })
                    hit.ApplyDefaults(new ControlPointInfo(), difficulty);

                var objects = new List<DifficultyHitObject>();
                var current = new OsuDifficultyHitObject(head, past, 1, objects, 0, following);
                objects.Add(current);
                var next = new OsuDifficultyHitObject(following, head, 1, objects, 1);
                objects.Add(next);
                return (current, next);
            }

            double oldSpeed(OsuDifficultyHitObject current, OsuDifficultyHitObject next)
            {
                double raw = current.AdjustedDeltaTime;
                double t = raw / Math.Clamp((raw / current.HitWindowGreat) / 0.93, 0.92, 1);
                double bonus = DiffUtils.MillisecondsToBPM(t) > 200 ? 0.75 * DiffUtils.Pow((75 - t) / 40, 2) : 0;
                return (1 + bonus) * 1000 / t / (1 - DiffUtils.Pow(0.3, raw / 1000)) * (1 - current.CalculateDoubleTapFeasibility(next));
            }

            var paired = create(5, 145, new Vector2(128, 128));
            Assert.That(paired.current.StationaryTapPairFactor, Is.GreaterThan(0.9));
            Assert.That(paired.current.CalculateDoubleTapFeasibility(paired.next), Is.Positive);
            Assert.That(SpeedEvaluator.EvaluateDifficultyOf(paired.current), Is.LessThan(oldSpeed(paired.current, paired.next)));
            var regular = create(75, 75, new Vector2(128, 128));
            Assert.That(regular.current.StationaryTapPairFactor, Is.Zero);
            Assert.That(SpeedEvaluator.EvaluateDifficultyOf(regular.current), Is.EqualTo(oldSpeed(regular.current, regular.next)).Within(1e-9));
            var ordinaryRhythm = create(30, 61, new Vector2(128, 128));
            Assert.That(ordinaryRhythm.current.StationaryTapPairFactor, Is.LessThan(0.05));
            var ordinaryStop = create(117, 234, new Vector2(128, 128));
            Assert.That(ordinaryStop.current.DeltaTime, Is.GreaterThan(ordinaryStop.current.HitWindowGreat));
            Assert.That(ordinaryStop.current.StationaryTapPairFactor, Is.Zero);
            var spatial = create(5, 145, new Vector2(400, 300));
            Assert.That(spatial.current.StationaryTapPairFactor, Is.Zero);
        }

        [Test]
        public void TestBriefFastSliderUsesWeightedDistanceWithoutChangingSustainedSlider()
        {
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = 333.3333333333333 });
            var slider = new Slider
            {
                Position = new Vector2(128, 128),
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(2000, 0) }),
                SliderVelocityMultiplier = 10,
                GenerateTicks = false,
            };
            var difficulty = new BeatmapDifficulty { CircleSize = 3.8f, SliderMultiplier = 2 };
            slider.ApplyDefaults(points, difficulty);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 2, new List<DifficultyHitObject>(), 0);

            Assert.That(current.TravelDistance / current.TravelTime, Is.GreaterThanOrEqualTo(2.5));
            double interval = current.TravelTime * 10;
            double distance = current.TravelDistance * 0.5;
            Assert.That(current.SliderBurstWeight(interval), Is.EqualTo(1).Within(1e-9));
            Assert.That(current.EffectiveSliderVelocity(distance, interval), Is.EqualTo(distance / interval).Within(1e-9));
            Assert.That(current.SliderBurstWeight(current.TravelTime), Is.Zero);
            Assert.That(current.EffectiveSliderVelocity(distance, current.TravelTime), Is.EqualTo(distance / current.TravelTime).Within(1e-9));
            Assert.That(current.EffectiveSliderVelocity(0, interval), Is.Zero);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void TestAutomaticSpinnerPaddingCannotIncreasePP(bool relax, bool ordinaryCalculator)
        {
            var ruleset = new OsuRuleset();
            Mod[] mods = relax ? [new OsuModRelax()] : [];

            (OsuDifficultyAttributes attributes, double perfect, double imperfect) calculate(bool padded)
            {
                var map = new OsuBeatmap { BeatmapInfo = { Ruleset = ruleset.RulesetInfo }, Difficulty = { OverallDifficulty = 9 } };
                for (int i = 0; i < 80; i++)
                    map.HitObjects.Add(new HitCircle
                    {
                        Position = new Vector2(i % 2 == 0 ? 120 : 390, 100 + i % 3 * 60),
                        StartTime = 1000 + i * 150
                    });

                // Place padding in a break to avoid changing the timing/geometry of the actual targets.
                if (padded)
                    for (int i = 0; i < 512; i++)
                        map.HitObjects.Add(new Spinner { StartTime = 20000 + i * 35, Duration = 17 });

                var beatmap = new TestWorkingBeatmap(map);
                var calculator = ordinaryCalculator ? ruleset.CreateDifficultyCalculator(beatmap) : ruleset.CreateModSpecificDifficultyCalculator(beatmap);
                var attributes = (OsuDifficultyAttributes)calculator.Calculate(mods);
                int count = attributes.HitCircleCount + attributes.SpinnerCount;

                double performance(int ok)
                {
                    PerformanceCalculator pc = ordinaryCalculator ? ruleset.CreatePerformanceCalculator() : ruleset.CreateModSpecificPerformanceCalculator();
                    var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
                    {
                        Mods = mods,
                        Accuracy = 1 - (4.0 * ok) / (6 * count),
                        MaxCombo = attributes.MaxCombo,
                        Statistics = { [HitResult.Great] = count - ok, [HitResult.Ok] = ok }
                    };
                    return pc.Calculate(score, attributes).Total;
                }

                return (attributes, performance(0), performance(8));
            }

            var a = calculate(false);
            var b = calculate(true);
            Assert.That(a.attributes.AutoSpinnerCount, Is.Zero);
            Assert.That(b.attributes.AutoSpinnerCount, Is.EqualTo(512));
            Assert.That(b.attributes.MaxCombo, Is.EqualTo(a.attributes.MaxCombo + 512));
            Assert.That(b.perfect, Is.EqualTo(a.perfect).Within(1).Percent);
            Assert.That(b.imperfect, Is.EqualTo(a.imperfect).Within(1).Percent);
        }

        [Test]
        public void TestAutomaticSpinnersDoNotZeroLongestManualCombo()
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { OverallDifficulty = 9 },
                StackLeniency = 0,
            };

            for (int i = 0; i < 100; i++)
                map.HitObjects.Add(new Spinner { StartTime = 1000 + i * 35, Duration = 17 });

            for (int i = 0; i < 100; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 5000 + i * 150,
                    Position = new Vector2(i % 2 == 0 ? 120 : 390, 100 + i % 3 * 60),
                });
            }

            Mod[] mods = [new OsuModFlashlight()];
            var attributes = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(map)).Calculate(mods);
            Assert.That(attributes.AutoSpinnerCount, Is.EqualTo(100));

            // 100 automatic spinners run before the missed circle, then 99 circles are hit.
            var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1,
                MaxCombo = 100,
                Statistics = { [HitResult.Great] = 199, [HitResult.Miss] = 1 },
            };

            var performance = (OsuPerformanceAttributes)ruleset.CreatePerformanceCalculator().Calculate(score, attributes);
            Assert.That(performance.Flashlight, Is.GreaterThan(0));
        }

        [Test]
        public void TestOnlyAutomaticSpinnersAreCounted()
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap { BeatmapInfo = { Ruleset = ruleset.RulesetInfo }, Difficulty = { OverallDifficulty = 9 } };
            map.HitObjects.Add(new HitCircle { StartTime = 1000, Position = new Vector2(100, 100) });
            map.HitObjects.Add(new Spinner { StartTime = 2000, Duration = 17 });
            map.HitObjects.Add(new Spinner { StartTime = 3000, Duration = 2000 });
            map.HitObjects.Add(new HitCircle { StartTime = 6000, Position = new Vector2(400, 200) });

            var attributes = (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(new TestWorkingBeatmap(map)).Calculate([new OsuModRelax()]);
            Assert.That(attributes.SpinnerCount, Is.EqualTo(2));
            Assert.That(attributes.AutoSpinnerCount, Is.EqualTo(1));

            var info = new APIBeatmap { CircleCount = attributes.HitCircleCount, SliderCount = attributes.SliderCount, SpinnerCount = attributes.SpinnerCount };
            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), info);
            Assert.That(copy.AutoSpinnerCount, Is.EqualTo(1));
            Assert.That(copy.SpinnerCount, Is.EqualTo(2));
        }

        [TestCase("coincident")]
        [TestCase("control-points")]
        [TestCase("expected-distance")]
        [TestCase("negative-beat-length")]
        [TestCase("duration")]
        [TestCase("ticks")]
        public void TestAspireSlidersAreCalculatedAsCirclesWithoutMutatingBeatmap(string kind)
        {
            var ruleset = new OsuRuleset();
            var points = new ControlPointInfo();
            double beatLength = kind == "negative-beat-length" ? -250 : kind == "ticks" ? 100 : 300;
            points.Add(0, new TimingControlPoint { BeatLength = beatLength, LegacyBeatLength = beatLength });

            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                ControlPointInfo = points,
                Difficulty =
                {
                    CircleSize = 5,
                    ApproachRate = 9,
                    OverallDifficulty = 9,
                    SliderMultiplier = kind == "duration" ? 0.4f : 1.4f,
                    SliderTickRate = kind == "ticks" ? 8f : 1f,
                },
            };

            Slider createSlider(double startTime, int controlPoints, double expectedDistance, double sv = 1, int repeats = 0, bool generateTicks = true)
            {
                var pts = new PathControlPoint[controlPoints];
                for (int i = 0; i < controlPoints; i++)
                    pts[i] = new PathControlPoint(new Vector2(i, i % 2), i == 0 ? PathType.BEZIER : null);

                return new Slider
                {
                    StartTime = startTime,
                    Position = new Vector2(128, 128),
                    Path = new SliderPath(pts, expectedDistance),
                    SliderVelocityMultiplier = sv,
                    RepeatCount = repeats,
                    GenerateTicks = generateTicks,
                };
            }

            switch (kind)
            {
                case "coincident":
                    map.HitObjects.Add(createSlider(1000, 10, 500, 0.1));
                    map.HitObjects.Add(createSlider(1000, 10, 500, 0.1));
                    break;

                case "control-points":
                    map.HitObjects.Add(createSlider(1000, 501, 200));
                    break;

                case "expected-distance":
                    map.HitObjects.Add(createSlider(1000, 2, 10_001));
                    break;

                case "negative-beat-length":
                    map.HitObjects.Add(createSlider(1000, 2, 200));
                    break;

                case "duration":
                    map.HitObjects.Add(createSlider(1000, 2, 2000, 0.1, generateTicks: false));
                    break;

                case "ticks":
                    map.HitObjects.Add(createSlider(1000, 2, 2000, 0.5));
                    break;
            }

            int expectedCount = map.HitObjects.Count;
            var working = new TestWorkingBeatmap(map);

            var standard = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(working).Calculate();
            Assert.That(standard.SliderCount, Is.Zero);
            Assert.That(standard.HitCircleCount, Is.EqualTo(expectedCount));
            Assert.That(standard.MaxCombo, Is.EqualTo(expectedCount));
            Assert.That(double.IsFinite(standard.StarRating), Is.True);

            var relax = (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(working).Calculate([new OsuModRelax()]);
            Assert.That(relax.SliderCount, Is.Zero);
            Assert.That(relax.HitCircleCount, Is.EqualTo(expectedCount));
            Assert.That(double.IsFinite(relax.StarRating), Is.True);

            var timed = ruleset.CreateDifficultyCalculator(working).CalculateTimed();
            Assert.That(timed, Has.Count.EqualTo(expectedCount));
            Assert.That(((OsuDifficultyAttributes)timed.Last().Attributes).SliderCount, Is.Zero);

            Assert.That(map.HitObjects.All(h => h is Slider), Is.True);

            var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
            {
                Accuracy = 1,
                MaxCombo = expectedCount + 10,
                Statistics =
                {
                    [HitResult.Great] = expectedCount,
                    [HitResult.SliderTailHit] = expectedCount,
                    [HitResult.LargeTickHit] = 50,
                    [HitResult.LargeTickMiss] = 5,
                }
            };
            double pp = ruleset.CreatePerformanceCalculator().Calculate(score, standard).Total;
            Assert.That(double.IsFinite(pp) && pp >= 0, Is.True);
        }

        [Test]
        public void TestNormalRankedStyleSliderRemainsSlider()
        {
            var ruleset = new OsuRuleset();
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = 300, LegacyBeatLength = 300 });

            var pts = new PathControlPoint[209];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PathControlPoint(new Vector2(i, i % 4), i == 0 ? PathType.BEZIER : null);

            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                ControlPointInfo = points,
                Difficulty = { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 9, SliderMultiplier = 1.4f, SliderTickRate = 1f },
            };
            map.HitObjects.Add(new Slider
            {
                StartTime = 1000,
                Position = new Vector2(100, 100),
                Path = new SliderPath(pts, 2782),
                SliderVelocityMultiplier = 0.5,
            });
            map.HitObjects.Add(new HitCircle { StartTime = 15_000, Position = new Vector2(400, 300) });

            var attributes = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(map)).Calculate();
            Assert.That(attributes.SliderCount, Is.EqualTo(1));
            Assert.That(attributes.HitCircleCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestStationaryStackCannotFarmHiddenOrEasyHiddenReading(bool microDrift)
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { CircleSize = 4, ApproachRate = 10, OverallDifficulty = 0 },
                StackLeniency = 0,
            };

            for (int i = 0; i < 400; i++)
            {
                // Micro-drift (12 px back and forth) keeps objects within the deathstack pattern
                // used by 4667075 / 4950672 / 1508255 without creating 1100 BPM cross-screen jumps.
                Vector2 pos = microDrift ? new Vector2(256 + (i % 2) * 12, 192) : new Vector2(256, 192);
                map.HitObjects.Add(new HitCircle { StartTime = 1000 + i * 27, Position = pos });
            }

            var working = new TestWorkingBeatmap(map);
            var calc = ruleset.CreateModSpecificDifficultyCalculator(working);
            var pc = ruleset.CreateModSpecificPerformanceCalculator();

            double readingPp(Mod[] mods)
            {
                var a = (OsuDifficultyAttributes)calc.Calculate(mods);
                var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = 1,
                    MaxCombo = a.MaxCombo,
                    Statistics = { [HitResult.Great] = a.HitCircleCount },
                };
                return ((OsuPerformanceAttributes)pc.Calculate(score, a)).Reading;
            }

            Assert.That(readingPp([new OsuModHidden()]), Is.LessThan(2));
            Assert.That(readingPp([new OsuModEasy(), new OsuModHidden()]), Is.LessThan(2));
        }

        [Test]
        public void TestFastSliderDummyCircleDoesNotSumSequentialVelocities()
        {
            var ruleset = new OsuRuleset();
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = 300 });
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                ControlPointInfo = points,
                Difficulty = { CircleSize = 4, ApproachRate = 10, OverallDifficulty = 9, SliderMultiplier = 2.0 },
                StackLeniency = 0,
            };

            double t = 1000;
            for (int i = 0; i < 120; i++)
            {
                const float len = 350;
                const float sv = 8;
                map.HitObjects.Add(new Slider
                {
                    StartTime = t,
                    Position = new Vector2(100, 192),
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(len, 0) }),
                    SliderVelocityMultiplier = sv,
                });
                double dur = len / (2.0 * 100.0 * sv / 300.0);
                map.HitObjects.Add(new HitCircle { StartTime = t + Math.Max(26, dur + 2), Position = new Vector2(100, 192) });
                t += 300;
            }

            Mod[] mods = [new OsuModRelax()];
            var working = new TestWorkingBeatmap(map);
            var a = (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(working).Calculate(mods);
            int n = a.HitCircleCount + a.SliderCount;
            var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1,
                MaxCombo = a.MaxCombo,
                Statistics = { [HitResult.Great] = n, [HitResult.SliderTailHit] = a.SliderCount },
            };
            var p = (OsuPerformanceAttributes)ruleset.CreateModSpecificPerformanceCalculator().Calculate(score, a);
            Assert.That(double.IsFinite(p.Total), Is.True);
            Assert.That(p.Total, Is.LessThan(185));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TestMemoryModOrderingBlindsOverEasyHiddenFlashlight(bool doubleTime, bool relax)
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { CircleSize = 4, ApproachRate = 9.6f, OverallDifficulty = 9, DrainRate = 6 },
                StackLeniency = 0,
            };

            var random = new Random(42);
            for (int i = 0; i < 160; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 1000 + i * 150,
                    Position = new Vector2(40 + random.Next(432), 40 + random.Next(304)),
                });
            }

            var working = new TestWorkingBeatmap(map);
            var calc = ruleset.CreateModSpecificDifficultyCalculator(working);
            var pc = ruleset.CreateModSpecificPerformanceCalculator();

            Mod[] withBase(params Mod[] extra)
            {
                var list = new List<Mod>(extra);
                if (doubleTime) list.Add(new OsuModDoubleTime());
                if (relax) list.Add(new OsuModRelax());
                return list.ToArray();
            }

            (double sr, double pp) eval(Mod[] mods)
            {
                var a = (OsuDifficultyAttributes)calc.Calculate(mods);
                var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = 1,
                    MaxCombo = a.MaxCombo,
                    Statistics = { [HitResult.Great] = a.HitCircleCount },
                };
                return (a.StarRating, pc.Calculate(score, a).Total);
            }

            var fl = eval(withBase(new OsuModFlashlight()));
            var flhd = eval(withBase(new OsuModFlashlight(), new OsuModHidden()));
            var flezhd = eval(withBase(new OsuModFlashlight(), new OsuModEasy(), new OsuModHidden()));
            var bl = eval(withBase(new OsuModBlinds()));

            Assert.That(flhd.sr, Is.GreaterThan(fl.sr));
            Assert.That(flezhd.sr, Is.GreaterThan(flhd.sr));
            Assert.That(bl.sr, Is.GreaterThan(flezhd.sr));

            Assert.That(flhd.pp, Is.GreaterThan(fl.pp));
            Assert.That(flezhd.pp, Is.GreaterThan(flhd.pp));
            Assert.That(bl.pp, Is.GreaterThan(flezhd.pp));
        }

        [Test]
        public void TestFlashlightAccuracyScalingPunishesMehSpam()
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 9 },
                StackLeniency = 0,
            };

            var random = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 1000 + i * 150,
                    Position = new Vector2(40 + random.Next(432), 40 + random.Next(304)),
                });
            }

            Mod[] mods = [new OsuModFlashlight()];
            var working = new TestWorkingBeatmap(map);
            var a = (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(working).Calculate(mods);
            var pc = ruleset.CreateModSpecificPerformanceCalculator();

            double flPp(int meh)
            {
                int great = a.HitCircleCount - meh;
                double acc = (6.0 * great + meh) / (6.0 * a.HitCircleCount);
                var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = acc,
                    MaxCombo = a.MaxCombo,
                    Statistics = { [HitResult.Great] = great, [HitResult.Meh] = meh },
                };
                return ((OsuPerformanceAttributes)pc.Calculate(score, a)).Flashlight;
            }

            double ss = flPp(0);
            double meh40 = flPp(80);
            Assert.That(ss, Is.Positive);
            Assert.That(meh40, Is.LessThan(ss * 0.5));
        }

        [Test]
        public void TestAspireSanitizationIsolatesObjectsAvoidsDoubleModdingAndRoundTripsCounts()
        {
            var ruleset = new OsuRuleset();
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = 300, LegacyBeatLength = 300 });

            var pts = new PathControlPoint[501];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PathControlPoint(new Vector2(i, i % 2), i == 0 ? PathType.BEZIER : null);

            var rawMap = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                ControlPointInfo = points,
                Difficulty = { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 9, SliderMultiplier = 1.4f, SliderTickRate = 1f },
                StackLeniency = 0,
            };
            var circleA = new HitCircle { StartTime = 1000, Position = new Vector2(100, 80) };
            var aspireSlider = new Slider
            {
                StartTime = 1300,
                Position = new Vector2(300, 120),
                Path = new SliderPath(pts, 200),
            };
            var circleB = new HitCircle { StartTime = 1600, Position = new Vector2(400, 300) };
            rawMap.HitObjects.Add(circleA);
            rawMap.HitObjects.Add(aspireSlider);
            rawMap.HitObjects.Add(circleB);

            Mod[] mods = [new OsuModHardRock()];
            var rawWorking = new TestWorkingBeatmap(rawMap);
            var first = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(rawWorking).Calculate(mods);
            var second = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(rawWorking).Calculate(mods);

            // Live objects on the source beatmap must never be mutated by HR reflection or ApplyDefaults.
            Assert.That(circleA.Position, Is.EqualTo(new Vector2(100, 80)));
            Assert.That(circleB.Position, Is.EqualTo(new Vector2(400, 300)));
            Assert.That(second.StarRating, Is.EqualTo(first.StarRating).Within(1e-12));
            Assert.That(first.HitCircleCount, Is.EqualTo(3));
            Assert.That(first.SliderCount, Is.Zero);

            // Database round-trip preserves Aspire-converted counts instead of reverting to original online counts,
            // while older records lacking those IDs still fall back to online metadata.
            var dbDict = first.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            var onlineInfo = new APIBeatmap { CircleCount = 2, SliderCount = 1, SpinnerCount = 0 };
            var restored = new OsuDifficultyAttributes { Mods = mods };
            restored.FromDatabaseAttributes(dbDict, onlineInfo);
            Assert.That(restored.HitCircleCount, Is.EqualTo(3));
            Assert.That(restored.SliderCount, Is.Zero);

            var legacyDict = dbDict.Where(kv => kv.Key != 2103 && kv.Key != 2104).ToDictionary(kv => kv.Key, kv => kv.Value);
            var legacyRestored = new OsuDifficultyAttributes { Mods = mods };
            legacyRestored.FromDatabaseAttributes(legacyDict, onlineInfo);
            Assert.That(legacyRestored.HitCircleCount, Is.EqualTo(2));
            Assert.That(legacyRestored.SliderCount, Is.EqualTo(1));

            // Already-playable beatmaps (like GameplayWorkingBeatmap) must not be double-modded or mutated.
            var playableMap = (OsuBeatmap)rawWorking.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            float playableCircleAY = playableMap.HitObjects[0].Position.Y;
            float playableCs = playableMap.Difficulty.CircleSize;
            var playableWorking = new PlayablePassthroughWorkingBeatmap(playableMap);
            var fromPlayable = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(playableWorking).Calculate(mods);

            Assert.That(playableMap.HitObjects[0].Position.Y, Is.EqualTo(playableCircleAY));
            Assert.That(playableMap.Difficulty.CircleSize, Is.EqualTo(playableCs));
            Assert.That(fromPlayable.HitCircleCount, Is.EqualTo(3));
            Assert.That(fromPlayable.SliderCount, Is.Zero);
            Assert.That(fromPlayable.StarRating, Is.EqualTo(first.StarRating).Within(1e-6));
        }

        [Test]
        public void TestAspirePlayableSourceAppliesRequestedMods()
        {
            var ruleset = new OsuRuleset();
            Mod[] mods = [new OsuModHardRock()];
            var expected = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(createAspireMap(ruleset))).Calculate(mods);

            // A defaulted playable map is not stated to have mods applied; requested mods must still take effect.
            var noModPlayable = (OsuBeatmap)new TestWorkingBeatmap(createAspireMap(ruleset)).GetPlayableBeatmap(ruleset.RulesetInfo);
            float originalY = noModPlayable.HitObjects[0].Position.Y;
            var actual = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new FlatWorkingBeatmap(noModPlayable)).Calculate(mods);

            Assert.That(actual.StarRating, Is.EqualTo(expected.StarRating).Within(1e-6));
            Assert.That(actual.HitCircleCount, Is.EqualTo(3));
            Assert.That(actual.SliderCount, Is.Zero);
            Assert.That(noModPlayable.HitObjects[0].Position.Y, Is.EqualTo(originalY));
        }

        [Test]
        public void TestAspirePlayableHiddenTimingMatchesRaw()
        {
            var ruleset = new OsuRuleset();
            Mod[] mods = [new OsuModHidden(), new OsuModFlashlight()];
            var expected = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(createAspireMap(ruleset))).Calculate(mods);

            var playable = (OsuBeatmap)new TestWorkingBeatmap(createAspireMap(ruleset)).GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            var actual = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new PlayablePassthroughWorkingBeatmap(playable)).Calculate(mods);

            Assert.That(actual.StarRating, Is.EqualTo(expected.StarRating).Within(1e-6));
        }

        private static OsuBeatmap createAspireMap(OsuRuleset ruleset)
        {
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = 300, LegacyBeatLength = 300 });

            var pts = new PathControlPoint[501];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PathControlPoint(new Vector2(i, i % 2), i == 0 ? PathType.BEZIER : null);

            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                ControlPointInfo = points,
                Difficulty = { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 9, SliderMultiplier = 1.4f, SliderTickRate = 1f },
                StackLeniency = 0,
            };
            map.HitObjects.Add(new HitCircle { StartTime = 1000, Position = new Vector2(100, 80) });
            map.HitObjects.Add(new Slider { StartTime = 1300, Position = new Vector2(300, 120), Path = new SliderPath(pts, 200) });
            map.HitObjects.Add(new HitCircle { StartTime = 1600, Position = new Vector2(400, 300) });
            return map;
        }

        [Test]
        public void TestCalculateTimedAppliesMemoryModOrderingToMatchFullCalculation()
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { CircleSize = 4, ApproachRate = 9.6f, OverallDifficulty = 9, DrainRate = 6 },
                StackLeniency = 0,
            };

            var random = new Random(42);
            for (int i = 0; i < 80; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 1000 + i * 150,
                    Position = new Vector2(40 + random.Next(432), 40 + random.Next(304)),
                });
            }

            var working = new TestWorkingBeatmap(map);
            var calc = ruleset.CreateModSpecificDifficultyCalculator(working);
            var pc = ruleset.CreateModSpecificPerformanceCalculator();

            foreach (Mod[] mods in new Mod[][]
            {
                [new OsuModBlinds()],
                [new OsuModFlashlight(), new OsuModHidden()],
                [new OsuModFlashlight(), new OsuModEasy(), new OsuModHidden()],
            })
            {
                var full = (OsuDifficultyAttributes)calc.Calculate(mods);
                var timed = calc.CalculateTimed(mods);
                var last = (OsuDifficultyAttributes)timed[^1].Attributes;

                Assert.That(last.FlashlightDifficulty, Is.EqualTo(full.FlashlightDifficulty).Within(1e-9));
                Assert.That(last.StarRating, Is.EqualTo(full.StarRating).Within(1e-9));

                var score = new ScoreInfo(map.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = 1,
                    MaxCombo = full.MaxCombo,
                    Statistics = { [HitResult.Great] = full.HitCircleCount },
                };
                Assert.That(pc.Calculate(score, last).Total, Is.EqualTo(pc.Calculate(score, full).Total).Within(1e-6));
            }
        }

        [Test]
        public void TestEquilateralTriangleWithoutCommonHitPointHasPositiveAim()
        {
            var ruleset = new OsuRuleset();

            OsuDifficultyAttributes evalTriangle(float sideOverRadius)
            {
                var map = new OsuBeatmap
                {
                    BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                    Difficulty = { CircleSize = 5, ApproachRate = 9, OverallDifficulty = 9 },
                    StackLeniency = 0,
                };

                // CS 5 radius is ~32.013 px.
                const float r = 32.0131f;
                float side = sideOverRadius * r;
                float height = side * MathF.Sqrt(3) / 2;
                Vector2[] vertices =
                [
                    new Vector2(256 - side / 2, 192 - height / 3),
                    new Vector2(256 + side / 2, 192 - height / 3),
                    new Vector2(256, 192 + 2 * height / 3),
                ];

                for (int i = 0; i < 60; i++)
                    map.HitObjects.Add(new HitCircle { StartTime = 1000 + i * 100, Position = vertices[i % 3] });

                return (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(new TestWorkingBeatmap(map)).Calculate();
            }

            // Pairwise distance 1.9R <= 2R, but circumradius is 1.9R / sqrt(3) ~= 1.097R > R (no single hit point).
            Assert.That(evalTriangle(1.9f).AimDifficulty, Is.Positive);

            // Side 1.6R has circumradius 1.6R / sqrt(3) ~= 0.924R < R (common hit point covers all 3 circles).
            Assert.That(evalTriangle(1.6f).AimDifficulty, Is.Zero);
        }

        [Test]
        public void TestAutopilotPreservesMovementCountForFlashlight()
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 9 },
                StackLeniency = 0,
            };

            var random = new Random(9);
            for (int i = 0; i < 250; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 1000 + i * 150,
                    Position = new Vector2(40 + random.Next(432), 40 + random.Next(304)),
                });
            }

            var working = new TestWorkingBeatmap(map);
            var flOnly = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(working).Calculate([new OsuModFlashlight()]);
            var apFl = (OsuDifficultyAttributes)ruleset.CreateDifficultyCalculator(working).Calculate([new OsuModAutopilot(), new OsuModFlashlight()]);

            Assert.That(apFl.AimDifficulty, Is.Zero);
            Assert.That(apFl.AimMovementCount, Is.EqualTo(flOnly.AimMovementCount).Within(1e-9));
            Assert.That(apFl.FlashlightDifficulty, Is.GreaterThan(0));
            // Under Autopilot, Flashlight strain is scaled by 0.4; with preserved movementCount,
            // FlashlightDifficulty must equal sqrt(0.4) * flOnly.FlashlightDifficulty (not shrunk by 0.7x targets).
            Assert.That(apFl.FlashlightDifficulty, Is.EqualTo(flOnly.FlashlightDifficulty!.Value * Math.Sqrt(0.4)).Within(1e-6));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestWindDownInitialisesClonedClockOnAlreadyPlayableBeatmap(bool relax)
        {
            var ruleset = new OsuRuleset();
            var map = new OsuBeatmap { BeatmapInfo = { Ruleset = ruleset.RulesetInfo } };

            for (int i = 0; i < 80; i++)
            {
                map.HitObjects.Add(new HitCircle
                {
                    StartTime = 1500 + i * 95,
                    Position = new Vector2(i % 2 == 0 ? 64 : 448, 192),
                });
            }

            var working = new TestWorkingBeatmap(map);
            var ramp = new ModWindDown { InitialRate = { Value = 2 }, FinalRate = { Value = 0.5 } };
            Mod[] mods = relax ? [new OsuModRelax(), ramp] : [ramp];
            var playable = working.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            var cached = new PlayablePassthroughWorkingBeatmap(playable);
            var original = (OsuDifficultyAttributes)ruleset.CreateModSpecificDifficultyCalculator(working).Calculate(mods);
            var calculator = ruleset.CreateModSpecificDifficultyCalculator(cached);
            var preview = (OsuDifficultyAttributes)calculator.Calculate(mods);
            var hud = (OsuDifficultyAttributes)calculator.CalculateTimed(mods)[^1].Attributes;

            Assert.That(original.StarRating, Is.Positive);

            foreach (var attributes in new[] { preview, hud })
            {
                Assert.That(attributes.StarRating, Is.EqualTo(original.StarRating).Within(1e-8));
                Assert.That(attributes.RelaxWindDownBonusFraction, Is.EqualTo(original.RelaxWindDownBonusFraction));
            }
        }

        private sealed class PlayablePassthroughWorkingBeatmap : TestWorkingBeatmap, IAlreadyPlayableWorkingBeatmap
        {
            public bool ModsAlreadyApplied => true;

            private readonly IBeatmap playable;

            public PlayablePassthroughWorkingBeatmap(IBeatmap playable)
                : base(playable)
            {
                this.playable = playable;
            }

            public override IBeatmap GetPlayableBeatmap(IRulesetInfo ruleset, IReadOnlyList<Mod> mods, System.Threading.CancellationToken token) => playable;
        }
    }
}
