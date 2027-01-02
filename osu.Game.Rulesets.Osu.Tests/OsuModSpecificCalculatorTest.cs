// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.IO;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;
using osuTK;
using Decoder = osu.Game.Beatmaps.Formats.Decoder;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuModSpecificCalculatorTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Osu.Tests";

        [TestCase(false)]
        [TestCase(true)]
        public void TestAccuracyScalesWithTimedJudgements(bool modSpecific)
        {
            var map = GetBeatmap("diffcalc-test");
            var ruleset = CreateRuleset();
            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();

            double rate(int circles, int sliders = 0, int spinners = 0, params Mod[] mods)
            {
                var attributes = new OsuDifficultyAttributes
                {
                    HitCircleCount = circles,
                    SliderCount = sliders,
                    SpinnerCount = spinners,
                    MaxCombo = circles + sliders * 2 + spinners,
                };
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = 1,
                    MaxCombo = attributes.MaxCombo,
                    Statistics =
                    {
                        [HitResult.Great] = circles + sliders + spinners,
                        [HitResult.SliderTailHit] = sliders,
                    },
                };

                return ((OsuPerformanceAttributes)calculator.Calculate(score, attributes)).Accuracy;
            }

            double reference = rate(1000);
            Assert.That(reference, Is.Positive);
            Assert.That(rate(1), Is.EqualTo(reference * Math.Pow(0.001, 0.3) * 0.029701).Within(1e-6));
            Assert.That(rate(50), Is.EqualTo(reference * Math.Pow(0.05, 0.3) * 0.875).Within(1e-6));
            Assert.That(rate(100), Is.EqualTo(reference * Math.Pow(0.1, 0.3)).Within(1e-6));
            Assert.That(rate(2000), Is.EqualTo(reference * Math.Pow(2, 0.1)).Within(1e-6));

            double previous = 0;
            for (int i = 1; i <= 101; i++)
            {
                double current = rate(i);
                Assert.That(current, Is.GreaterThan(previous), $"timed objects {i}");
                previous = current;
            }

            Assert.That(rate(0, 0, 100), Is.Zero);
            Assert.That(rate(10, 0, 100), Is.EqualTo(rate(10)));
            Assert.That(rate(10, 90), Is.EqualTo(rate(100)));
            Assert.That(rate(10, 90, 0, new OsuModClassic()), Is.EqualTo(rate(10)));
            Assert.That(rate(10, 90, 0, new OsuModScoreV1()), Is.EqualTo(rate(10)));
            Assert.That(rate(10, 90, 0, new OsuModClassic(), new OsuModScoreV2()), Is.EqualTo(rate(100)));
            Assert.That(rate(10, 90, 0, new OsuModClassic { NoSliderHeadAccuracy = { Value = false } }), Is.EqualTo(rate(100)));
            Assert.That(rate(10, 90, 0, new OsuModRelax()), Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestReusedCalculatorClearsSliderBreaks(bool relax)
        {
            var map = GetBeatmap("diffcalc-test");
            var ruleset = CreateRuleset();
            Mod[] mods = relax ? [new OsuModClassic(), new OsuModRelax()] : [new OsuModClassic()];
            var attributes = new OsuDifficultyAttributes
            {
                HitCircleCount = 80,
                SliderCount = 20,
                MaxCombo = 120,
                AimTopWeightedSliderFactor = 1,
                SpeedTopWeightedSliderFactor = 1,
                ReadingDifficulty = 3,
                ReadingDifficultNoteCount = 20,
            };
            var calculator = new OsuPerformanceCalculator();

            OsuPerformanceAttributes rate(int ok, int combo) => (OsuPerformanceAttributes)calculator.Calculate(new ScoreInfo(map.Beatmap.BeatmapInfo, ruleset.RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1 - ok / 150.0,
                MaxCombo = combo,
                Statistics = { [HitResult.Great] = 100 - ok, [HitResult.Ok] = ok },
            }, attributes);

            var first = rate(1, 120);
            var broken = rate(8, 40);
            var repeated = rate(1, 120);

            Assert.That(broken.AimEstimatedSliderBreaks, Is.Positive);
            Assert.That(broken.SpeedEstimatedSliderBreaks, Is.Positive);
            Assert.That(repeated.AimEstimatedSliderBreaks, Is.Zero);
            Assert.That(repeated.SpeedEstimatedSliderBreaks, Is.Zero);
            Assert.That(repeated.Total, Is.EqualTo(first.Total));
        }

        [TestCase(0)]
        [TestCase(12.5)]
        [TestCase(100)]
        public void TestSpeedDeviationCannotImproveWhenReplacingMehWithMiss(double speedNotes)
        {
            double? deviation(int meh, int miss) =>
                OsuPerformanceCalculator.CalculateSpeedDeviation(speedNotes, 100, 0, meh, miss, 32, 76, 120);

            for (int mistakes = 1; mistakes < 100; mistakes++)
            {
                double? before = deviation(1, mistakes - 1);
                Assert.That(before, Is.Positive);
                Assert.That(deviation(0, mistakes), Is.EqualTo(before));
            }

            Assert.That(deviation(0, 100), Is.Null);
        }

        [TestCase(0.1)]
        [TestCase(1.0)]
        [TestCase(5.0)]
        public void TestSliderBreakPenaltyIsMonotone(double sliderFactor)
        {
            const int imperfect_hits = 24;
            double previous = 0;

            for (int combo = 725; combo > 0; combo--)
            {
                double misses = Math.Min(imperfect_hits, 697.5 / combo);
                double extra = OsuPerformanceCalculator.EstimateExtraSliderBreaks(imperfect_hits, misses, sliderFactor, combo, 725);
                double penaltyCount = misses + extra;

                Assert.That(penaltyCount, Is.InRange(previous - 1e-9, imperfect_hits + 1e-9));
                previous = penaltyCount;
            }

            Assert.That(OsuPerformanceCalculator.EstimateExtraSliderBreaks(imperfect_hits, 4, sliderFactor, 180, 725), Is.Positive);
            Assert.That(OsuPerformanceCalculator.EstimateExtraSliderBreaks(4, 4, sliderFactor, 180, 725), Is.Zero);
            Assert.That(OsuPerformanceCalculator.EstimateExtraSliderBreaks(4, 2, sliderFactor, 0, 0), Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void TestManualScoreUsesSameSliderRules(int version)
        {
            var map = GetBeatmap("diffcalc-test");
            Mod[] mods = version switch
            {
                1 => [new OsuModScoreV1()],
                2 => [new OsuModScoreV2()],
                3 => [new OsuModClassic()],
                4 => [new OsuModClassic(), new OsuModScoreV2()],
                _ => []
            };
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
            var score = new ScoreInfo(map.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 0.95,
                MaxCombo = attributes.MaxCombo / 2,
                Statistics =
                {
                    [HitResult.Great] = attributes.HitCircleCount + attributes.SliderCount + attributes.SpinnerCount - 12,
                    [HitResult.Ok] = 12,
                    [HitResult.SliderTailHit] = version == 0 ? attributes.SliderCount : 0,
                },
            };
            var standard = (OsuPerformanceAttributes)new OsuPerformanceCalculator().Calculate(score, attributes);
            var specific = (OsuPerformanceAttributes)new OsuModSpecificPerformanceCalculator().Calculate(score, attributes);

            Assert.That(standard.Total, Is.Positive);
            Assert.That(standard, Is.EqualTo(specific).UsingPropertiesComparer());
            if (version == 0)
                Assert.That(standard.EffectiveMissCount, Is.Zero);
            else
                Assert.That(standard.EffectiveMissCount, Is.Positive);
        }

        [Test]
        public void TestAimAndSpinnerCountsRoundTrip()
        {
            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 80 : 400, 192) });
            ((Beatmap)map.Beatmap).HitObjects.Add(new Spinner { StartTime = 5000, Duration = 50 });
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate();
            var online = new APIBeatmap { CircleCount = attributes.HitCircleCount, SpinnerCount = attributes.SpinnerCount };
            var values = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(values, online);

            Assert.That(copy.AutoSpinnerCount, Is.EqualTo(1));
            Assert.That(copy.AimMovementCount, Is.Positive.And.EqualTo(attributes.AimMovementCount));
            Assert.That(copy.ThinnedDifficulty!.Select(t => t.AutoSpinnerCount), Is.All.EqualTo(1));
            Assert.That(copy.ThinnedDifficulty!.Select(t => t.AimMovementCount), Is.EqualTo(attributes.ThinnedDifficulty!.Select(t => t.AimMovementCount)));
            Assert.That(perfectScore(map, copy, []).Total, Is.EqualTo(perfectScore(map, attributes, []).Total));

            copy.FromDatabaseAttributes(values.Where(pair => pair.Key < 2000).ToDictionary(), online);
            Assert.That(copy.AutoSpinnerCount, Is.Zero);
            Assert.That(copy.AimMovementCount, Is.Null);
            Assert.That(double.IsFinite(perfectScore(map, copy, []).Total), Is.True);
        }

        [Test]
        public void TestRulesetUsesRequestedCalculators()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var ruleset = new OsuRuleset();

            Assert.That(ruleset.CreateDifficultyCalculator(beatmap), Is.TypeOf<OsuDifficultyCalculator>());
            Assert.That(ruleset.CreateModSpecificDifficultyCalculator(beatmap), Is.TypeOf<OsuModSpecificDifficultyCalculator>());
            Assert.That(ruleset.CreatePerformanceCalculator(), Is.TypeOf<OsuPerformanceCalculator>());
            Assert.That(ruleset.CreateModSpecificPerformanceCalculator(), Is.TypeOf<OsuModSpecificPerformanceCalculator>());
        }

        [Test]
        public void TestSettingSelectsBetweenAlgorithms()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var ruleset = new OsuRuleset();
            bool original = ModSpecificCalculation.Enabled;

            try
            {
                ModSpecificCalculation.Enabled = true;

                Assert.That(ModSpecificCalculation.CreateDifficultyCalculator(ruleset, beatmap), Is.TypeOf<OsuModSpecificDifficultyCalculator>());
                Assert.That(ModSpecificCalculation.CreatePerformanceCalculator(ruleset), Is.TypeOf<OsuModSpecificPerformanceCalculator>());

                ModSpecificCalculation.Enabled = false;

                Assert.That(ModSpecificCalculation.CreateDifficultyCalculator(ruleset, beatmap), Is.TypeOf<OsuDifficultyCalculator>());
                Assert.That(ModSpecificCalculation.CreatePerformanceCalculator(ruleset), Is.TypeOf<OsuPerformanceCalculator>());
            }
            finally
            {
                ModSpecificCalculation.Enabled = original;
            }
        }

        [Test]
        public void TestModSpecificDifficultyMatchesUpstreamWithoutRelax()
        {
            var beatmap = GetBeatmap("diffcalc-test");

            var upstream = new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap).Calculate();
            var modSpecific = CreateDifficultyCalculator(beatmap).Calculate();

            Assert.That(modSpecific, Is.EqualTo(upstream).UsingPropertiesComparer());
        }

        [Test]
        public void TestRelaxDifficultyUsesDedicatedRelaxSkill()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var mods = new[] { new OsuModRelax() };

            var upstream = (OsuDifficultyAttributes)new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap).Calculate(mods);
            var modSpecific = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);

            Assert.That(upstream.SpeedDifficulty, Is.Zero);
            Assert.That(modSpecific.SpeedDifficulty, Is.Zero);
            Assert.That(modSpecific.SpeedNoteCount, Is.Zero);
            Assert.That(modSpecific.AimDifficulty, Is.GreaterThan(0));
            Assert.That(modSpecific.AimDifficulty, Is.Not.EqualTo(upstream.AimDifficulty));
            Assert.That(modSpecific.StarRating, Is.Not.EqualTo(upstream.StarRating));
            Assert.That(modSpecific.SliderFactor, Is.InRange(0, 1));
            Assert.That(CreateDifficultyCalculator(beatmap).CalculateTimed(mods).Last().Attributes, Is.EqualTo(modSpecific).UsingPropertiesComparer());
        }

        [TestCase(0, 1, 3.8f)]
        [TestCase(16, 1.5, 3.8f)]
        [TestCase(16, 2, 6.3f)]
        [TestCase(16, 1.99, 2.4f)]
        public void TestStationaryRelax(int offset, double rate, float circleSize)
        {
            // Like 5607055, both centres are reachable without moving from their midpoint.
            var beatmap = createPattern(i => new HitCircle { Position = new Vector2(256 + (i % 2 == 0 ? -offset : offset), 192) });
            var mods = new Mod[]
            {
                new OsuModRelax(), new OsuModHidden(), new OsuModFlashlight(),
                new OsuModDifficultyAdjust
                {
                    ExtendedLimits = { Value = true },
                    CircleSize = { Value = circleSize },
                    OverallDifficulty = { Value = 10.7f },
                    ApproachRate = { Value = rate == 1.99 ? -3.1f : 10 },
                },
            };

            if (rate > 1)
                mods = mods.Append(new OsuModDoubleTime { SpeedChange = { Value = rate } }).ToArray();

            assertStationary(beatmap, mods);
            var noMod = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate();
            Assert.That(noMod.SpeedDifficulty, Is.Positive);
            Assert.That(noMod.ReadingDifficulty, Is.Positive);
        }

        [TestCase(1)]
        [TestCase(1.5)]
        [TestCase(2)]
        public void TestStationarySliders(double rate)
        {
            // Short reversals inside the follow circle, then alternating tickless off-screen
            // sliders shorter than the tail leniency, as in 5607054.
            var beatmap = createPattern(i => new Slider
            {
                Position = new Vector2(256, 192),
                SliderVelocityMultiplier = 10,
                GenerateTicks = false,
                RepeatCount = i < 3 ? 6 : 0,
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2((i % 2 == 0 ? 1 : -1) * (i < 3 ? 80 : 2200), 0) })
            });

            beatmap.Beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 400 });
            beatmap.Beatmap.ControlPointInfo.Add(159, new TimingControlPoint { BeatLength = 6 });
            Mod[] mods = { new OsuModRelax(), new OsuModFlashlight() };
            if (rate > 1)
                mods = mods.Append(new OsuModDoubleTime { SpeedChange = { Value = rate } }).ToArray();

            assertStationary(beatmap, mods);
            var noMod = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate();
            Assert.That(noMod.AimDifficulty, Is.Zero);
            Assert.That(noMod.SpeedDifficulty, Is.Positive);
            Assert.That(noMod.ReadingDifficulty, Is.Positive);
            Assert.That(perfectScore(beatmap, noMod, Array.Empty<Mod>()).Aim, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(1.5)]
        public void TestFastSweepSlidersFromStackedHeads(double rate)
        {
            // 6 px/ms sweeps from one stacked head. 240 px is judged 120 px out and
            // can be tracked from inside the head; 400 px is judged 200 px out.
            IWorkingBeatmap sweep(int length)
            {
                var beatmap = createPattern(i => new Slider
                {
                    Position = new Vector2(256, 192),
                    SliderVelocityMultiplier = 10,
                    GenerateTicks = false,
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2((i % 2 == 0 ? 1 : -1) * length, 0) })
                }, i => i * 100);

                beatmap.Beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 1600 / 6.0 });
                return beatmap;
            }

            Mod[] mods = { new OsuModRelax(), new OsuModFlashlight() };
            if (rate > 1)
                mods = mods.Append(new OsuModDoubleTime { SpeedChange = { Value = rate } }).ToArray();

            assertStationary(sweep(240), mods);

            var followed = (OsuDifficultyAttributes)CreateDifficultyCalculator(sweep(400)).Calculate(mods);
            Assert.That(followed.AimDifficulty, Is.Positive);
            Assert.That(followed.SliderFactor, Is.LessThan(1));
        }

        [Test]
        public void TestSpinnerPaddingDoesNotRaiseRelaxAccuracy()
        {
            // Spinners too short to need spinning are free greats with Relax. Trailing ones change the map's difficulty
            // a little, but must not change how much the same 100s on circles cost aim, reading and flashlight.
            Mod[] mods = { new OsuModRelax(), new OsuModFlashlight() };

            (double aim, double reading, double flashlight) okCost(int spinners)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 136 : 376, 96 + i % 3 * 96) }, i => i * 150);

                for (int i = 0; i < spinners; i++)
                    ((Beatmap)beatmap.Beatmap).HitObjects.Add(new Spinner { StartTime = 80 * 150 + 500 + i * 60, EndTime = 80 * 150 + 550 + i * 60 });

                var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
                var perfect = perfectScore(beatmap, attributes, mods);
                var imperfect = missScore(beatmap, attributes, mods, 0, attributes.MaxCombo, ok: 8);
                return (imperfect.Aim / perfect.Aim, imperfect.Reading / perfect.Reading, imperfect.Flashlight / perfect.Flashlight);
            }

            var control = okCost(0);
            var padded = okCost(200);

            Assert.That(control.aim, Is.InRange(0.1, 0.99));
            Assert.That(control.reading, Is.InRange(0.1, 0.99));
            Assert.That(control.flashlight, Is.InRange(0.1, 0.99));
            Assert.That(padded.aim, Is.EqualTo(control.aim).Within(1e-9).Percent);
            Assert.That(padded.reading, Is.EqualTo(control.reading).Within(1e-9).Percent);
            Assert.That(padded.flashlight, Is.EqualTo(control.flashlight).Within(1e-9).Percent);
        }

        [Test]
        public void TestFreeObjectPaddingDoesNotRaiseRelaxPerformance()
        {
            // 80 jumps, optionally followed by objects Relax gets for free: spinners too
            // short to need spinning, or circles stacked where the cursor rests.
            IWorkingBeatmap jumps(Func<double, OsuHitObject>? pad = null)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 136 : 376, 192) }, i => i * 150);

                for (int i = 0; pad != null && i < 2000; i++)
                    ((Beatmap)beatmap.Beatmap).HitObjects.Add(pad(80 * 150 + 500 + i * 60));

                return beatmap;
            }

            Mod[] mods = { new OsuModRelax() };
            var control = jumps();
            var controlAttributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(control).Calculate(mods);
            double perfect = perfectScore(control, controlAttributes, mods).Total;
            double halfMissed = missScore(control, controlAttributes, mods, 40, 1).Total;
            Assert.That(perfect, Is.Positive);

            var spinners = jumps(t => new Spinner { StartTime = t, EndTime = t + 50 });
            var spinnerAttributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(spinners).Calculate(mods);
            Assert.That(spinnerAttributes.SpinnerCount, Is.EqualTo(2000));
            // Trailing spinners keep the last strain sections decaying, which may add a trace of difficulty.
            Assert.That(perfectScore(spinners, spinnerAttributes, mods).Total, Is.EqualTo(perfect).Within(1).Percent);
            Assert.That(missScore(spinners, spinnerAttributes, mods, 40, 1).Total, Is.LessThanOrEqualTo(halfMissed * 1.001));
            Assert.That(missScore(spinners, spinnerAttributes, mods, 80, 1).Total, Is.Zero);

            var stack = jumps(t => new HitCircle { Position = new Vector2(256, 192), StartTime = t });
            var stackAttributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(stack).Calculate(mods);
            Assert.That(stackAttributes.RelaxMovementCount, Is.LessThan(100));
            Assert.That(perfectScore(stack, stackAttributes, mods).Total, Is.LessThan(perfect * 1.1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestAnglesIgnoreDirectionAtRepeatedPositions(bool relax)
        {
            // Every third object repeats the previous position (a, b, b, c, d, d, ...). An angle
            // with a zero-length leg has no direction, and the following jump must not inherit
            // one either, so mirroring the map must not change aim, reading or flashlight.
            Vector2[] points = { new Vector2(96, 96), new Vector2(416, 128), new Vector2(160, 320), new Vector2(448, 300), new Vector2(256, 48), new Vector2(64, 250), new Vector2(380, 360) };
            Mod[] mods = relax ? new Mod[] { new OsuModRelax(), new OsuModFlashlight() } : new Mod[] { new OsuModFlashlight() };

            OsuDifficultyAttributes calculate(bool mirror)
            {
                var beatmap = createPattern(i =>
                {
                    var p = points[(2 * (i / 3) + Math.Min(i % 3, 1)) % points.Length];
                    return new HitCircle { Position = mirror ? new Vector2(512 - p.X, p.Y) : p };
                }, i => i * 120);

                return (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            }

            var original = calculate(false);
            var mirrored = calculate(true);

            Assert.That(original.AimDifficulty, Is.Positive);
            Assert.That(original.ReadingDifficulty, Is.Positive);
            Assert.That(original.FlashlightDifficulty, Is.Positive);
            Assert.That(mirrored.AimDifficulty, Is.EqualTo(original.AimDifficulty).Within(1e-9).Percent);
            Assert.That(mirrored.ReadingDifficulty, Is.EqualTo(original.ReadingDifficulty).Within(1e-9).Percent);
            Assert.That(mirrored.FlashlightDifficulty, Is.EqualTo(original.FlashlightDifficulty!.Value).Within(1e-9).Percent);
        }

        [TestCase(false, 37)]
        [TestCase(false, 123.456)]
        [TestCase(false, 10399)]
        [TestCase(true, 37)]
        [TestCase(true, 123.456)]
        [TestCase(true, 250)]
        [TestCase(true, 10399)]
        public void TestAimDoesNotDependOnOffset(bool relax, double offset)
        {
            Mod[] mods = relax ? new Mod[] { new OsuModRelax() } : Array.Empty<Mod>();
            double aim(double shift) => ((OsuDifficultyAttributes)CreateDifficultyCalculator(createUnevenJumps(shift)).Calculate(mods)).AimDifficulty;

            Assert.That(aim(0), Is.Positive);
            Assert.That(aim(offset), Is.EqualTo(aim(0)).Within(1e-7).Percent);
        }

        [Test]
        public void TestAimIsContinuousInObjectTimes()
        {
            // Jumps that grow, so that each one is a new peak, about 199.5 ms apart. Spacing them 0.02 ms further makes them
            // slower and lowers aim by about 0.006%, but used to round every peak's length up a whole millisecond and raise it.
            double aim(double gap)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(256 + (i % 2 == 0 ? 1 : -1) * (10 + i % 8 * 25), 192) },
                    i => 1000 + i / 8 * 3000 + i % 8 * gap);
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(Array.Empty<Mod>())).AimDifficulty;
            }

            Assert.That(aim(199.49), Is.Positive);
            Assert.That(aim(199.51), Is.LessThan(aim(199.49)));
        }

        [TestCase(0.3)]
        [TestCase(123.456)]
        [TestCase(10000.1)]
        public void TestAimRhythmTiesDoNotDependOnOffset(double offset)
        {
            // Gaps in exact 1.25 and 1.1 ratios, which a fractional offset rounds either way.
            double[] gaps = { 100, 80, 100, 80, 110, 100, 110, 100 };

            double aim(double shift)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 96 : 416, 96 + i % 3 * 96) },
                    i => 1000 + shift + timeAfterGaps(gaps, i));
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(Array.Empty<Mod>())).AimDifficulty;
            }

            Assert.That(aim(0), Is.Positive);
            Assert.That(aim(offset), Is.EqualTo(aim(0)).Within(1e-7).Percent);
        }

        [Test]
        public void TestRhythmIgnoresRoundingOfWholeDeltas()
        {
            // Fractional times put whole-millisecond gaps a rounding error either side, as a fractional offset does past 4096 ms.
            double[] gaps = { 50, 25, 150 };

            double speed(double jitter)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 160 : 352, 96 + i % 3 * 96) },
                    i => 1000 + timeAfterGaps(gaps, i) - jitter * (i % 3), overallDifficulty: 5);
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(Array.Empty<Mod>())).SpeedDifficulty;
            }

            Assert.That(speed(0), Is.Positive);
            Assert.That(speed(1e-9), Is.EqualTo(speed(0)).Within(1e-6).Percent);
        }

        [TestCase(false, 10, new double[] { 200, 50, 40 }, new double[] { 1, 1, -1 })]
        [TestCase(false, 5, new double[] { 75, 40, 200, 25, 30, 150 }, new double[] { 0, 1, -1, 1, 0, -1 })]
        [TestCase(true, 8, new double[] { 150, 25 }, new double[] { 0, -1 })]
        [TestCase(true, 8, new double[] { 50, 200, 25, 200, 50 }, new double[] { -1, -1, -1, 1, 1 })]
        public void TestUnsnappingByAMillisecondGainsNoRhythm(bool relax, float overallDifficulty, double[] gaps, double[] nudges)
        {
            // Moving objects a millisecond off the beat changes nothing a player can hear, but takes ratios
            // of gaps away from whole multiples, for example 150 and 25 ms to 149 and 26 ms.
            double difficulty(double scale)
            {
                var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 160 : 352, 96 + i % 3 * 96) },
                    i => 1000 + timeAfterGaps(gaps, i) + nudges[i % nudges.Length] * scale, overallDifficulty);
                var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(relax ? new Mod[] { new OsuModRelax() } : Array.Empty<Mod>());
                return relax ? attributes.AimDifficulty : attributes.SpeedDifficulty;
            }

            // A gap that becomes shorter is really faster (25 ms to 24 ms gains 1.5% speed without any rhythm).
            // A rhythm bonus for the new ratios used to gain 27% to 37%.
            Assert.That(difficulty(0), Is.Positive);
            Assert.That(difficulty(1), Is.LessThan(difficulty(0) * 1.02));
        }

        [Test]
        public void TestFlashlightSizeScalesOnlyMemoryBonus([Values] bool relax, [Values] bool comboBased)
        {
            var beatmap = createUnevenJumps(0);

            OsuPerformanceAttributes evaluate(float size, bool shrink)
            {
                var flashlight = new OsuModFlashlight { SizeMultiplier = { Value = size }, ComboBasedSize = { Value = shrink } };
                Mod[] mods = relax ? [new OsuModRelax(), flashlight] : [flashlight];
                var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
                return perfectScore(beatmap, attributes, mods);
            }

            var baseline = evaluate(1, true);
            Assert.That(baseline.Flashlight, Is.Positive);

            var standardSize = evaluate(1, comboBased);
            double comboFactor = comboBased ? 1 : 0.2;
            Assert.That(standardSize.Flashlight, Is.EqualTo(baseline.Flashlight * comboFactor).Within(1e-9));
            Assert.That(evaluate(0.5f, comboBased).Total, Is.EqualTo(standardSize.Total));
            if (!comboBased)
                Assert.That(standardSize.Total, Is.LessThan(baseline.Total));

            double previous = standardSize.Total;
            for (int step = 1; step <= 10; step++)
            {
                var result = evaluate(1 + step / 10f, comboBased);
                Assert.That(result.Flashlight / baseline.Flashlight, Is.EqualTo(comboFactor * Math.Pow(0.1, step / 10.0)).Within(1e-6));
                Assert.That(result.Total, Is.LessThan(previous));
                Assert.That(result.Aim, Is.EqualTo(baseline.Aim));
                Assert.That(result.Speed, Is.EqualTo(baseline.Speed));
                Assert.That(result.Accuracy, Is.EqualTo(baseline.Accuracy));
                Assert.That(result.Reading, Is.EqualTo(baseline.Reading));
                previous = result.Total;
            }
        }

        [TestCase(false, 37)]
        [TestCase(false, 123.456)]
        [TestCase(true, 250)]
        [TestCase(true, 10399)]
        public void TestFlashlightDoesNotDependOnOffset(bool relax, double offset)
        {
            Mod[] mods = relax ? new Mod[] { new OsuModRelax(), new OsuModFlashlight() } : new Mod[] { new OsuModFlashlight() };
            double flashlight(double shift) => ((OsuDifficultyAttributes)CreateDifficultyCalculator(createUnevenJumps(shift)).Calculate(mods)).FlashlightDifficulty!.Value;

            Assert.That(flashlight(0), Is.Positive);
            Assert.That(flashlight(offset), Is.EqualTo(flashlight(0)).Within(1e-7).Percent);
        }

        [Test]
        public void TestSparseJumpsScoreLessThanSustainedRelaxAim()
        {
            var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i == 40 ? 480 : 256, 192) });
            var control = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 480 : 256, 192) });
            Mod[] mods = { new OsuModRelax(), new OsuModDoubleTime() };
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            var controlAttributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(control).Calculate(mods);

            Assert.That(attributes.AimDifficulty, Is.Positive);
            Assert.That(attributes.AimDifficultStrainCount, Is.LessThanOrEqualTo(2));
            Assert.That(perfectScore(beatmap, attributes, mods).Aim, Is.LessThan(perfectScore(control, controlAttributes, mods).Aim));
            Assert.That(missScore(beatmap, attributes, mods, 1, 40).Total, Is.Zero);
        }

        [Test]
        public void TestSlowlyMovingOverlap()
        {
            double aim(float step, int offset)
            {
                var map = createPattern(i => new HitCircle { Position = new Vector2(96 + i * step, 192 + (i % 2 == 0 ? offset : -offset)) });
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(new Mod[] { new OsuModRelax() })).AimDifficulty;
            }

            Assert.That(aim(0, 34), Is.Zero);
            Assert.That(aim(0.25f, 16), Is.Zero);
            Assert.That(aim(1, 0), Is.Positive);
            Assert.That(aim(3, 16), Is.GreaterThan(aim(1, 16)));
            Assert.That(aim(3, 27), Is.GreaterThan(aim(3, 16)));

            // Crossing equivalent CS 10 must not trigger a step change.
            Assert.That(aim(3, 28), Is.InRange(aim(3, 27), 1.2 * aim(3, 27)));
            Assert.That(aim(3, 34), Is.GreaterThan(aim(3, 28)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestDirectionalOverlap(bool relax)
        {
            double aim(Vector2 axis, Vector2 velocity, float spacing)
            {
                var map = createPattern(i => new HitCircle
                {
                    Position = new Vector2(256, 192) + velocity * (i - 40) + axis * (i % 2 == 0 ? spacing / 2 : -spacing / 2)
                });
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(relax ? new Mod[] { new OsuModRelax() } : Array.Empty<Mod>())).AimDifficulty;
            }

            var horizontal = new Vector2(3, 0);
            var vertical = new Vector2(0, 3);
            double across = aim(Vector2.UnitY, horizontal, 74);
            double along = aim(Vector2.UnitX, horizontal, 74);
            Assert.That(aim(Vector2.UnitX, Vector2.Zero, 74), Is.Zero);
            Assert.That(across, Is.Positive.And.LessThan(along));
            Assert.That(aim(Vector2.UnitX, vertical, 74), Is.EqualTo(across).Within(1e-5));

            // Losing the common hit point should never make the moving pattern easier.
            foreach (Vector2 axis in new[] { Vector2.UnitX, Vector2.UnitY })
            {
                double previous = 0;

                foreach (float spacing in new[] { 68f, 70f, 72f, 74f, 75f, 76f, 78f, 80f })
                {
                    double current = aim(axis, horizontal, spacing);
                    Assert.That(current, Is.GreaterThan(previous), $"spacing {spacing}, axis {axis}");
                    previous = current;
                }
            }
        }

        [Test]
        public void TestFixedSmallCircleAlternationUsesRegularMovement()
        {
            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 240 : 272, 192) });
            Mod[] mods =
            {
                new OsuModRelax(), new OsuModDifficultyAdjust { CircleSize = { Value = 10 } },
                new OsuModDoubleTime { SpeedChange = { Value = 2 } },
            };

            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
            Assert.That(attributes.AimDifficulty, Is.InRange(0.01, 3));
        }

        [Test]
        public void TestMovingStreamWithOverlappingCircles()
        {
            var beatmap = createPattern(i => new HitCircle { Position = new Vector2(256 + 32 * (Math.Abs(i % 12 - 6) - 3), 192) });
            Mod[] mods = { new OsuModRelax(), new OsuModDoubleTime(), new OsuModFlashlight() };
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            var performance = perfectScore(beatmap, attributes, mods);

            Assert.That(attributes.AimDifficulty, Is.Positive);
            Assert.That(attributes.ReadingDifficulty, Is.Positive);
            Assert.That(attributes.FlashlightDifficulty, Is.Positive);
            Assert.That(performance.Aim, Is.Positive);
            Assert.That(performance.Accuracy, Is.Zero);
            Assert.That(performance.Speed, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestExtendedDifficultyAdjustUsesBoundedCopy(bool relax)
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var extended = new OsuModDifficultyAdjust
            {
                ExtendedLimits = { Value = true },
                CircleSize = { Value = 11 },
                ApproachRate = { Value = -3.1f },
                OverallDifficulty = { Value = 10.7f },
            };
            var bounded = new OsuModDifficultyAdjust { CircleSize = { Value = 10 }, ApproachRate = { Value = 0 }, OverallDifficulty = { Value = 10 } };

            Mod[] mods = relax ? [new OsuModRelax(), extended] : [extended];
            Mod[] control = relax ? [new OsuModRelax(), bounded] : [bounded];
            var actual = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            var expected = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(control);

            Assert.That(actual.StarRating, Is.EqualTo(expected.StarRating).Within(CHECK_PRECISION));
            Assert.That(perfectScore(beatmap, actual, mods).Total, Is.EqualTo(perfectScore(beatmap, expected, control).Total).Within(CHECK_PRECISION));
            Assert.That(extended.CircleSize.Value, Is.EqualTo(11));
            Assert.That(extended.ApproachRate.Value, Is.EqualTo(-3.1f).Within(CHECK_PRECISION));
            Assert.That(extended.OverallDifficulty.Value, Is.EqualTo(10.7f).Within(CHECK_PRECISION));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestAccuracyUsesBoundedEffectiveDifficulty(bool modSpecific)
        {
            var map = GetBeatmap("diffcalc-test");
            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();
            var attributes = new OsuDifficultyAttributes { HitCircleCount = 1000, MaxCombo = 1000 };

            double rate(float od, double speed, int ok = 0)
            {
                var da = new OsuModDifficultyAdjust { ExtendedLimits = { Value = true }, OverallDifficulty = { Value = od } };
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
                {
                    Mods = speed == 1 ? [da] : [da, new OsuModDoubleTime { SpeedChange = { Value = speed } }],
                    Accuracy = 1 - ok / 1500.0,
                    MaxCombo = 1000,
                    Statistics = { [HitResult.Great] = 1000 - ok, [HitResult.Ok] = ok }
                };

                return ((OsuPerformanceAttributes)calculator.Calculate(score, attributes)).Accuracy;
            }

            double normal = rate(10, 1);
            double fast = rate(10, 1.5);
            double fastest = rate(11, 2);
            Assert.That(normal, Is.EqualTo(2.83 * Math.Pow(1.52163, 10)).Within(1e-6));
            Assert.That(fast, Is.GreaterThan(normal));
            Assert.That(fastest, Is.GreaterThan(fast).And.LessThan(normal * 1.24));
            Assert.That(fastest, Is.EqualTo(rate(10, 2)));
            Assert.That(rate(11, 2, 1), Is.LessThan(fastest));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestStationaryMixedHeads(bool relax)
        {
            Mod[] mods = relax ? [new OsuModRelax()] : [];

            double aim(int offset, bool slidersOnly)
            {
                var map = createPattern(i =>
                {
                    int sign = i % 2 == 0 ? 1 : -1;
                    var position = new Vector2(256 + sign * offset, 192);
                    if (sign == 1 && !slidersOnly)
                        return new HitCircle { Position = position };

                    return new Slider
                    {
                        Position = position,
                        SliderVelocityMultiplier = 10,
                        GenerateTicks = false,
                        Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(-sign * 20, 0) })
                    };
                }, i => i * 100);

                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods)).AimDifficulty;
            }

            Assert.That(aim(32, false), Is.Zero);
            Assert.That(aim(32, true), Is.Zero);
            Assert.That(aim(120, false), Is.Positive);
            Assert.That(aim(120, true), Is.Positive);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestSliderTrackingNeedsOneCommonPosition(bool relax)
        {
            Mod[] mods = relax ? [new OsuModRelax()] : [];

            double aim(int length, bool alternate)
            {
                var map = createPattern(i => new Slider
                {
                    Position = new Vector2(256, 192),
                    SliderVelocityMultiplier = 10,
                    GenerateTicks = false,
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(alternate && i % 2 == 0 ? -length : length, 0) })
                }, i => i * 100);

                map.Beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 1600 / 6.0 });
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods)).AimDifficulty;
            }

            // The ball is judged 78 or 114 px from the head, with a 90 px follow radius.
            // At 114 px each slider alone is stationary, but opposite sweeps need different points.
            Assert.That(aim(294, true), Is.Zero);
            Assert.That(aim(330, false), Is.Zero);
            Assert.That(aim(330, true), Is.Positive.And.LessThan(aim(400, true)));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TestPaddingDoesNotImprovePerformance(bool relax, bool blinds)
        {
            Mod[] mods = blinds ? [new OsuModBlinds()] : [new OsuModFlashlight()];
            if (relax)
                mods = mods.Append<Mod>(new OsuModRelax()).ToArray();

            OsuPerformanceAttributes rate(int pad, bool stack, int ok)
            {
                var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 96 : 416, 192) }, i => i * 100);
                for (int i = 0; i < pad; i++)
                {
                    double time = 8500 + i * 60;
                    ((Beatmap)map.Beatmap).HitObjects.Add(stack
                        ? new HitCircle { StartTime = time, Position = new Vector2(416, 192) }
                        : new Spinner { StartTime = time, Duration = 50 });
                }

                var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
                return missScore(map, attributes, mods, 0, attributes.MaxCombo, ok: ok);
            }

            foreach (int ok in new[] { 0, 8 })
            {
                var control = rate(0, false, ok);
                var padded = rate(2000, false, ok);
                Assert.That(control.Total, Is.Positive);
                Assert.That(padded.Aim, Is.EqualTo(control.Aim).Within(1e-6));
                Assert.That(padded.Speed, Is.EqualTo(control.Speed).Within(1e-6));
                Assert.That(padded.Flashlight, Is.EqualTo(control.Flashlight).Within(1e-6));
                Assert.That(padded.Total, Is.EqualTo(control.Total).Within(1e-6));
            }

            if (relax)
            {
                // With the same eight mistimed heads the 2000 free greats used
                // to dilute the error, raising PP more than fourfold.
                var control = rate(0, false, 8);
                var stacked = rate(2000, true, 8);
                Assert.That(stacked.Total, Is.LessThan(control.Total * 1.1));
                Assert.That(stacked.Flashlight, Is.LessThanOrEqualTo(control.Flashlight * 1.1));
            }

            // Stacks still require tapping on manual play, but cannot sustain an aim length bonus.
            Assert.That(rate(2000, true, 0).Aim, Is.LessThan(rate(0, false, 0).Aim * 1.1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestLosingAnotherSliderTailCannotImproveSpeed(bool modSpecific)
        {
            var map = GetBeatmap("diffcalc-test");
            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();
            var attributes = new OsuDifficultyAttributes
            {
                HitCircleCount = 60,
                SliderCount = 20,
                MaxCombo = 120,
                SpeedDifficulty = 5,
                SpeedNoteCount = 60,
                SpeedDifficultStrainCount = 30,
            };

            OsuPerformanceAttributes rate(int tails)
            {
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
                {
                    MaxCombo = 72,
                    Accuracy = 1 - (60 + tails * 150) / 27600.0,
                    Statistics =
                    {
                        [HitResult.Great] = 80, [HitResult.LargeTickHit] = 18,
                        [HitResult.LargeTickMiss] = 2, [HitResult.SliderTailHit] = 20 - tails
                    }
                };
                return (OsuPerformanceAttributes)calculator.Calculate(score, attributes);
            }

            var control = rate(0);
            var worse = rate(1);
            Assert.That(control.Speed, Is.Positive);
            Assert.That(worse.Speed, Is.LessThanOrEqualTo(control.Speed));
            Assert.That(worse.Total, Is.LessThanOrEqualTo(control.Total));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestClassicWithSliderHeadAccuracyUsesLazerSliderBreaks(bool modSpecific)
        {
            var map = GetBeatmap("diffcalc-test");
            PerformanceCalculator calculator = modSpecific ? new OsuModSpecificPerformanceCalculator() : new OsuPerformanceCalculator();
            var attributes = new OsuDifficultyAttributes
            {
                HitCircleCount = 425,
                SliderCount = 363,
                MaxCombo = 1184,
                AimDifficulty = 5,
                AimDifficultStrainCount = 100,
                AimTopWeightedSliderFactor = 0.5,
                SpeedDifficulty = 4,
                SpeedNoteCount = 300,
                SpeedDifficultStrainCount = 80,
                SliderFactor = 0.9,
            };

            OsuPerformanceAttributes rate(params Mod[] mods)
            {
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
                {
                    Mods = mods,
                    MaxCombo = 566,
                    Accuracy = 0.89,
                    Statistics =
                    {
                        [HitResult.Great] = 650,
                        [HitResult.Ok] = 125,
                        [HitResult.Meh] = 2,
                        [HitResult.Miss] = 11,
                        [HitResult.LargeTickMiss] = 1,
                        [HitResult.LargeTickHit] = 32,
                        [HitResult.SliderTailHit] = 341,
                    },
                };
                return (OsuPerformanceAttributes)calculator.Calculate(score, attributes);
            }

            var lazer = rate();
            var classicWithHeads = rate(new OsuModClassic { NoSliderHeadAccuracy = { Value = false } });
            var classicDefault = rate(new OsuModClassic());

            Assert.That(classicWithHeads.AimEstimatedSliderBreaks, Is.Zero);
            Assert.That(classicWithHeads.EffectiveMissCount, Is.EqualTo(lazer.EffectiveMissCount));
            Assert.That(classicWithHeads.Aim, Is.EqualTo(lazer.Aim).Within(1e-9));
            Assert.That(classicDefault.AimEstimatedSliderBreaks, Is.Positive);
        }

        [Test]
        public void TestOnlyRelaxDropsAccuracyPerformanceAtHighOD()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var adjust = new OsuModDifficultyAdjust { OverallDifficulty = { Value = 10 } };
            Mod[] mods = { new OsuModRelax(), adjust };
            Mod[] fast = { new OsuModRelax(), adjust, new OsuModDoubleTime { SpeedChange = { Value = 2 } } };
            var normal = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            var doubleTime = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(fast);
            var noMod = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate();

            Assert.That(perfectScore(beatmap, normal, mods).Accuracy, Is.Zero);
            Assert.That(perfectScore(beatmap, doubleTime, fast).Accuracy, Is.Zero);
            Assert.That(perfectScore(beatmap, noMod, Array.Empty<Mod>()).Accuracy, Is.Positive);
        }

        [Test]
        public void TestNoAutomaticMissesForRapidJumps()
        {
            Mod[] mods = { new OsuModRelax() };

            // ~4.7 px/ms sustained is within ranked RX + DT 1.5x; ~19 px/ms is not.
            var possible = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 32 : 480, 192) }, i => i * 80);
            var impossible = createPattern(i => new HitCircle { Position = new Vector2(i < 30 ? i % 2 == 0 ? 160 : 352 : i % 2 == 0 ? 32 : 480, 192) }, i => i < 30 ? i * 80 : 2400 + (i - 30) * 20);

            var possibleAttributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(possible).Calculate(mods);
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(impossible).Calculate(mods);

            Assert.That(possibleAttributes.RelaxMotionCurve, Is.Not.Empty);
            Assert.That(attributes.RelaxMotionCurve, Is.Not.Empty);
            Assert.That(attributes.HitCircleCount, Is.EqualTo(80));
            Assert.That(attributes.MaxCombo, Is.EqualTo(80));
            var perfect = perfectScore(impossible, attributes, mods);
            Assert.That(perfect.EffectiveMissCount, Is.Zero);
            Assert.That(perfect.Total, Is.Positive);
            var oneMiss = missScore(impossible, attributes, mods, 1, 79);
            Assert.That(oneMiss.EffectiveMissCount, Is.EqualTo(1));
            Assert.That(oneMiss.Total, Is.LessThan(perfect.Total));

            // Without Relax nothing changes.
            var noMod = (OsuDifficultyAttributes)CreateDifficultyCalculator(impossible).Calculate();
            Assert.That(noMod.RelaxMotionCurve, Is.Null);
        }

        [Test]
        public void TestNearSimultaneousPairsUseHitWindow()
        {
            // 2B pairs 3 ms apart on opposite sides. Relax can hit the second one late,
            // so a lenient great window leaves enough time; a strict one does not.
            OsuDifficultyAttributes calculate(float overallDifficulty)
            {
                var map = createPattern(i => new HitCircle { Position = i % 2 == 0 ? new Vector2(16, 16) : new Vector2(496, 368) }, i => (i >> 1) * 300 + i % 2 * 3, overallDifficulty);
                return (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(new Mod[] { new OsuModRelax() });
            }

            var lenient = calculate(5);
            var strict = calculate(10);

            Assert.That(lenient.AimDifficulty, Is.Positive);
            Assert.That(strict.AimDifficulty, Is.GreaterThan(lenient.AimDifficulty));
            double ok = RelaxRoute.Fraction(strict.RelaxMotionCurve, 0, 1, 0);
            double meh = RelaxRoute.Fraction(strict.RelaxMotionCurve, 0, 0, 1);
            Assert.That(ok, Is.InRange(0.01, 0.99999));
            Assert.That(meh, Is.Positive.And.LessThan(ok));
            Assert.That(RelaxRoute.Fraction(strict.RelaxMotionCurve, 0, 0, 0), Is.EqualTo(1));
        }

        [Test]
        public void TestTouchDeviceRelaxPaysOnlyForTwoFingerMotion()
        {
            // Like 5325430, two opposite corners alternate. Two fingers can each stay on one corner.
            var corners = createPattern(i => new HitCircle { Position = i % 2 == 0 ? new Vector2(0, 384) : new Vector2(512, 0) }, i => i * 100);
            var relax = new Mod[] { new OsuModRelax() };
            var touch = new Mod[] { new OsuModRelax(), new OsuModTouchDevice() };

            var mouse = (OsuDifficultyAttributes)CreateDifficultyCalculator(corners).Calculate(relax);
            var fingers = (OsuDifficultyAttributes)CreateDifficultyCalculator(corners).Calculate(touch);

            Assert.That(mouse.RelaxTouchMotion, Is.Null);
            Assert.That(fingers.RelaxTouchMotion, Is.LessThan(0.01));
            Assert.That(perfectScore(corners, fingers, touch).Total, Is.LessThan(perfectScore(corners, mouse, relax).Total * 0.1));

            var onlineInfo = new APIBeatmap { CircleCount = fingers.HitCircleCount, SliderCount = fingers.SliderCount, SpinnerCount = fingers.SpinnerCount };
            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(fingers.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), onlineInfo);
            Assert.That(copy.RelaxTouchMotion, Is.EqualTo(fingers.RelaxTouchMotion));

            // Around a ring every head is new, so the second finger saves only part of the motion.
            var ring = createPattern(i => new HitCircle { Position = new Vector2(256 + 170 * MathF.Cos(i * 0.9f), 192 + 170 * MathF.Sin(i * 0.9f)) }, i => i * 100);
            var ringFingers = (OsuDifficultyAttributes)CreateDifficultyCalculator(ring).Calculate(touch);
            Assert.That(ringFingers.RelaxTouchMotion, Is.InRange(0.3, 1));
        }

        [Test]
        public void TestRelaxDatabaseIdsDoNotOverlap()
        {
            // A motion curve of the longest length used to share its last ID with the touch motion.
            var attributes = new OsuDifficultyAttributes
            {
                Mods = new Mod[] { new OsuModRelax(), new OsuModTouchDevice() },
                RelaxMotionCurve = new double[2 * RelaxRoute.MAX_POINTS + RelaxRoute.TIMING_SIZE],
                RelaxMovementCount = 3,
                RelaxTouchMotion = 0.5,
            };

            var ids = attributes.ToDatabaseAttributes().Select(v => v.attributeId).ToList();
            Assert.That(ids, Is.Unique);
        }

        [Test]
        public void TestTouchDeviceEasesOnlyJumpsAFingerCanTapDirectly()
        {
            var touch = new Mod[] { new OsuModTouchDevice() };
            double aimShare(IWorkingBeatmap map) => ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(touch)).AimDifficulty
                                             / ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(Array.Empty<Mod>())).AimDifficulty;

            // Two corners alternate: each of two fingers stays on its corner, so there is almost no aim left.
            var corners = createPattern(i => new HitCircle { Position = i % 2 == 0 ? new Vector2(0, 384) : new Vector2(512, 0) }, i => i * 200);
            Assert.That(aimShare(corners), Is.LessThan(0.1));

            // When both corners wander, the tapping finger still has to travel and land, though less far than the cursor.
            var wandering = createPattern(i => new HitCircle { Position = new Vector2((i % 2 == 0 ? 40 : 472), 192 + 150 * MathF.Sin(i * 0.8f)) }, i => i * 200);
            Assert.That(aimShare(wandering), Is.InRange(0.1, 0.9));
            Assert.That(aimShare(wandering), Is.GreaterThan(aimShare(corners)));

            // A stream is dragged, so it keeps its aim instead of taking the flat Touch Device nerf.
            var stream = createPattern(i => new HitCircle { Position = new Vector2(100 + Math.Abs(i % 80 - 40) * 8, 192 + 30 * MathF.Sin(i * 0.3f)) }, i => i * 75);
            Assert.That(aimShare(stream), Is.GreaterThan(0.9));
        }

        [Test]
        public void TestRelaxRouteRoundTrip()
        {
            var beatmap = createPattern(i => new HitCircle { Position = new Vector2(i < 30 ? i % 2 == 0 ? 160 : 352 : i % 2 == 0 ? 32 : 480, 192) }, i => i < 30 ? i * 80 : 2400 + (i - 30) * 20);
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(new Mod[] { new OsuModRelax() });
            var onlineInfo = new APIBeatmap { CircleCount = attributes.HitCircleCount, SliderCount = attributes.SliderCount, SpinnerCount = attributes.SpinnerCount };

            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value)), onlineInfo);

            Assert.That(copy.AimDifficulty, Is.EqualTo(attributes.AimDifficulty));
            Assert.That(copy.StarRating, Is.EqualTo(attributes.StarRating));
            Assert.That(copy.RelaxMotionCurve, Is.EqualTo(attributes.RelaxMotionCurve));
            Assert.That(attributes.RelaxMovementCount, Is.Positive);
            Assert.That(copy.RelaxMovementCount, Is.EqualTo(attributes.RelaxMovementCount));
            Mod[] mods = { new OsuModRelax() };
            Assert.That(missScore(beatmap, copy, mods, 25, 3).Total,
                Is.EqualTo(missScore(beatmap, attributes, mods, 25, 3).Total).Within(1e-6));

            // Drop the last motion curve entry and the movement count, as from an older cache.
            var incomplete = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            incomplete.Remove(2050 + (int)incomplete[2050]);
            incomplete.Remove(2099);
            copy.FromDatabaseAttributes(incomplete, onlineInfo);
            Assert.That(copy.RelaxMotionCurve, Is.Null);
            Assert.That(copy.RelaxMovementCount, Is.Null);
            Assert.That(RelaxRoute.Fraction(copy.RelaxMotionCurve, 1, 1, 1), Is.EqualTo(1));
        }

        [Test]
        public void TestLateJudgementsNeverBecomeComboBreaks()
        {
            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 16 : 496, 192) }, i => (i >> 1) * 300 + i % 2 * 3);
            Mod[] mods = { new OsuModRelax() };
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
            double ss = perfectScore(map, attributes, mods).Total;

            for (int i = 1; i <= 16; i++)
            {
                var ok = missScore(map, attributes, mods, 0, 80, i);
                var meh = missScore(map, attributes, mods, 0, 80, 0, i);
                var miss = missScore(map, attributes, mods, i, 80 - i);
                Assert.That(ok.EffectiveMissCount, Is.Zero);
                Assert.That(meh.EffectiveMissCount, Is.Zero);
                Assert.That(ok.Accuracy, Is.Zero);
                Assert.That(ok.Total, Is.LessThan(ss));
                Assert.That(meh.Total, Is.Positive.And.LessThan(ok.Total));
                Assert.That(miss.Total, Is.LessThanOrEqualTo(meh.Total));
            }
        }

        [Test]
        public void TestMissingIsolatedPeaksLeavesLittleMotion()
        {
            var map = createPattern(i => new HitCircle
            {
                Position = i == 41 ? new Vector2(22, 15) : new Vector2(i % 2 == 0 ? 216 : 296, 192),
            }, i => i == 41 ? 4010 : i * 100);
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(new Mod[] { new OsuModRelax() });
            Assert.That(RelaxRoute.Fraction(attributes.RelaxMotionCurve, 1, 0, 0), Is.LessThan(0.1));
        }

        [Test]
        public void TestRelaxRouteBudgetMonotonicity()
        {
            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 16 : 496, 192) }, i => (i >> 1) * 300 + i % 2 * 3);
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(new Mod[] { new OsuModRelax() });
            double fraction(int m, int ok, int meh) => RelaxRoute.Fraction(attributes.RelaxMotionCurve, m, ok, meh);

            for (int m = 0; m < 10; m++)
            {
                for (int ok = 0; ok < 10; ok++)
                {
                    for (int meh = 0; meh < 10; meh++)
                    {
                        double current = fraction(m, ok, meh);
                        Assert.That(current, Is.InRange(0, 1));
                        Assert.That(fraction(m, ok + 1, meh), Is.LessThanOrEqualTo(current));
                        Assert.That(fraction(m, ok, meh + 1), Is.LessThanOrEqualTo(fraction(m, ok + 1, meh)));
                        Assert.That(fraction(m + 1, ok, meh), Is.LessThanOrEqualTo(fraction(m, ok, meh + 1)));
                    }
                }
            }
        }

        [Test]
        public void TestRelaxSkippedAlternation()
        {
            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 32 : 480, 192) },
                i => i < 10 ? i * 80 : 800 + (i - 10) * 20);
            Mod[] mods = { new OsuModRelax() };
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
            Assert.That(attributes.RelaxMotionCurve, Is.Not.Empty);
            double perfect = perfectScore(map, attributes, mods).Total;
            Assert.That(perfect, Is.Positive);
            double previous = perfect;

            for (int misses = 1; misses <= 40; misses++)
            {
                double pp = missScore(map, attributes, mods, misses, 80 / (misses + 1)).Total;
                Assert.That(pp, Is.InRange(0, previous + 1e-7));
                previous = pp;
            }

            Assert.That(previous, Is.Zero.Within(1e-6));
            Assert.That(RelaxRoute.Fraction(attributes.RelaxMotionCurve, 39, 0, 0), Is.Positive);
            Assert.That(RelaxRoute.Fraction(attributes.RelaxMotionCurve, 40, 0, 0), Is.Zero);
            attributes.RelaxMotionCurve = null;
            Assert.That(perfectScore(map, attributes, mods).Total, Is.EqualTo(perfect));
            Assert.That(missScore(map, attributes, mods, 40, 1).Total, Is.GreaterThan(previous));
        }

        private OsuPerformanceAttributes missScore(IWorkingBeatmap beatmap, OsuDifficultyAttributes attributes, Mod[] mods, int misses, int combo, int ok = 0, int meh = 0)
        {
            int objects = attributes.HitCircleCount + attributes.SliderCount + attributes.SpinnerCount;
            var score = new ScoreInfo(beatmap.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1 - (6 * misses + 4 * ok + 5 * meh) / (6.0 * objects),
                MaxCombo = combo,
                Statistics =
                {
                    [HitResult.Great] = objects - misses - ok - meh,
                    [HitResult.Ok] = ok,
                    [HitResult.Meh] = meh,
                    [HitResult.Miss] = misses,
                    [HitResult.SliderTailHit] = attributes.SliderCount,
                },
            };

            return (OsuPerformanceAttributes)new OsuModSpecificPerformanceCalculator().Calculate(score, attributes);
        }

        private void assertStationary(IWorkingBeatmap beatmap, Mod[] mods)
        {
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(beatmap).Calculate(mods);
            var performance = perfectScore(beatmap, attributes, mods);

            Assert.That(attributes.AimDifficulty, Is.Zero);
            Assert.That(attributes.SpeedDifficulty, Is.Zero);
            Assert.That(attributes.ReadingDifficulty, Is.Zero);
            Assert.That(attributes.FlashlightDifficulty, Is.Zero);
            Assert.That(attributes.StarRating, Is.Zero);
            Assert.That(performance.Accuracy, Is.Zero);
            Assert.That(performance.Total, Is.Zero);
            Assert.That(new OsuDifficultyCalculator(CreateRuleset().RulesetInfo, beatmap).Calculate(mods).StarRating, Is.Zero);
        }

        private IWorkingBeatmap createPattern(Func<int, OsuHitObject> createObject, Func<int, double>? time = null, float overallDifficulty = 10)
        {
            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = CreateRuleset().RulesetInfo },
                Difficulty = new BeatmapDifficulty { CircleSize = 3.8f, ApproachRate = 10, OverallDifficulty = overallDifficulty, SliderMultiplier = 1.6 },
                StackLeniency = 0,
            };

            for (int i = 0; i < 80; i++)
            {
                var hitObject = createObject(i);
                hitObject.StartTime = time?.Invoke(i) ?? i * 53;
                beatmap.HitObjects.Add(hitObject);
            }

            return new TestWorkingBeatmap(beatmap);
        }

        /// <summary>
        /// Uneven jumps, so that where sections aligned to absolute time fall changes their peaks.
        /// </summary>
        private IWorkingBeatmap createUnevenJumps(double shift) =>
            createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 64 + i * 3 : 448 - i * 2, i % 3 == 0 ? 96 : 288) },
                i => 1000 + shift + i * 97 + i % 3 * 31 + (i % 7 == 0 ? 180 : 0));

        /// <summary>
        /// The time after the first <paramref name="count"/> gaps, repeating <paramref name="gaps"/>.
        /// </summary>
        private static double timeAfterGaps(double[] gaps, int count) => Enumerable.Range(0, count).Sum(k => gaps[k % gaps.Length]);

        private OsuPerformanceAttributes perfectScore(IWorkingBeatmap beatmap, OsuDifficultyAttributes attributes, Mod[] mods)
        {
            var score = new ScoreInfo(beatmap.Beatmap.BeatmapInfo, CreateRuleset().RulesetInfo)
            {
                Mods = mods,
                Accuracy = 1,
                MaxCombo = attributes.MaxCombo,
                Statistics =
                {
                    [HitResult.Great] = attributes.HitCircleCount + attributes.SliderCount + attributes.SpinnerCount,
                    [HitResult.SliderTailHit] = attributes.SliderCount,
                },
            };

            return (OsuPerformanceAttributes)new OsuModSpecificPerformanceCalculator().Calculate(score, attributes);
        }

        [Test]
        public void TestSpeedDeviationMonotonicityAcrossClassicAndNormalModes()
        {
            var ruleset = new OsuRuleset();
            const int count = 1000;

            foreach (int gap in new[] { 50, 75, 100, 150 })
            {
                foreach (int span in new[] { 100, 240, 400 })
                {
                    foreach (int od in new[] { 0, 2, 5 })
                    {
                        var beatmap = new Beatmap
                        {
                            BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                            Difficulty = new BeatmapDifficulty { CircleSize = 4, ApproachRate = 8, OverallDifficulty = od, DrainRate = 5, SliderMultiplier = 1.4 },
                            StackLeniency = 0,
                        };

                        for (int i = 0; i < count; i++)
                            beatmap.HitObjects.Add(new HitCircle { StartTime = 1000 + i * gap, Position = new Vector2(256 + (i % 2 == 0 ? -span : span) / 2f, 96 + (i % 3) * 96) });

                        var map = new TestWorkingBeatmap(beatmap);

                        for (int mode = 0; mode < 4; mode++)
                        {
                            Mod[] mods = mode switch
                            {
                                0 => [],
                                1 => [new OsuModClassic()],
                                2 => [new OsuModClassic(), new OsuModScoreV1()],
                                _ => [new OsuModClassic(), new OsuModScoreV2()],
                            };

                            var attrs = (OsuDifficultyAttributes)new OsuModSpecificDifficultyCalculator(ruleset.RulesetInfo, map).Calculate(mods);

                            double calc(bool worse)
                            {
                                int ok = worse ? 0 : 1;
                                int meh = worse ? 1 : 0;
                                double acc = ((count - 1) * 300d + ok * 100d + meh * 50d) / (count * 300d);
                                int basePoint = worse ? 50 : 100;
                                long? legacy = mode == 2
                                    ? (long)(attrs.MaximumLegacyComboScore + count * 300) - (300 - basePoint)
                                      - (int)((count - 2) * (300 / 25 * attrs.LegacyScoreBaseMultiplier))
                                      + (int)((count - 2) * (basePoint / 25 * attrs.LegacyScoreBaseMultiplier))
                                    : null;

                                var score = new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo)
                                {
                                    Mods = mods,
                                    Accuracy = acc,
                                    MaxCombo = count,
                                    LegacyTotalScore = legacy,
                                    Statistics = { [HitResult.Great] = count - 1, [HitResult.Ok] = ok, [HitResult.Meh] = meh },
                                    MaximumStatistics = { [HitResult.Great] = count },
                                };
                                return new OsuModSpecificPerformanceCalculator().Calculate(score, attrs).Total;
                            }

                            double better = calc(false);
                            double worse = calc(true);
                            Assert.That(double.IsFinite(better) && double.IsFinite(worse), Is.True);
                            Assert.That(worse, Is.LessThanOrEqualTo(better + 1e-9), $"gap={gap}, span={span}, od={od}, mode={mode}");
                        }
                    }
                }
            }

            // Direct sweep across the pLowerBound = 0.01 threshold for OD 0, 5, 10.
            foreach (int od in new[] { 0, 5, 10 })
            {
                double greatW = 80 - 6 * od - 0.5;
                double okW = 140 - 8 * od - 0.5;
                double mehW = 200 - 10 * od - 0.5;
                double cap = okW / Math.Sqrt(3);

                double previous = 0;

                for (int ok = 0; ok <= 100; ok++)
                {
                    double? d = OsuPerformanceCalculator.CalculateSpeedDeviation(100, 100, ok, 0, 0, greatW, okW, mehW);
                    Assert.That(d, Is.Not.Null);
                    Assert.That(d!.Value, Is.InRange(previous - 1e-12, cap + 1e-12), $"od={od}, ok={ok}");
                    previous = d.Value;
                }

                for (int meh = 1; meh <= 100; meh++)
                {
                    double? d = OsuPerformanceCalculator.CalculateSpeedDeviation(100, 100, 100 - meh, meh, 0, greatW, okW, mehW);
                    Assert.That(d, Is.Not.Null);
                    Assert.That(d!.Value, Is.GreaterThanOrEqualTo(previous - 1e-12), $"od={od}, ok={100 - meh}, meh={meh}");
                    previous = d.Value;
                }
            }
        }

        [Test]
        public void TestClassicSliderScoreOrderWithLegacyScore()
        {
            var ruleset = new OsuRuleset();
            var beatmap = new Beatmap
            {
                BeatmapInfo = { Ruleset = ruleset.RulesetInfo },
                Difficulty = new BeatmapDifficulty { CircleSize = 4, ApproachRate = 9, OverallDifficulty = 5, SliderMultiplier = 1.4, SliderTickRate = 1 },
                StackLeniency = 0,
            };
            beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 500 });

            for (int i = 0; i < 50; i++)
            {
                double t = 1000 + i * 250;
                beatmap.HitObjects.Add(new HitCircle { StartTime = t, Position = new Vector2(i % 2 == 0 ? 120 : 392, 192) });
                beatmap.HitObjects.Add(new Slider
                {
                    StartTime = t + 125,
                    Position = new Vector2(i % 2 == 0 ? 392 : 120, 192),
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(i % 2 == 0 ? -120 : 120, 0) }),
                });
            }

            var map = new TestWorkingBeatmap(beatmap);
            Mod[] mods = [new OsuModClassic(), new OsuModScoreV1()];
            var attrs = (OsuDifficultyAttributes)new OsuModSpecificDifficultyCalculator(ruleset.RulesetInfo, map).Calculate(mods);
            Assert.That(attrs.SliderCount, Is.EqualTo(50));

            OsuPerformanceAttributes rate(int ok, int meh, int miss, long legacy)
            {
                int great = 100 - ok - meh - miss;
                var score = new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = (great * 300d + ok * 100d + meh * 50d) / 30000d,
                    MaxCombo = attrs.MaxCombo / 2,
                    LegacyTotalScore = legacy,
                    Statistics = { [HitResult.Great] = great, [HitResult.Ok] = ok, [HitResult.Meh] = meh, [HitResult.Miss] = miss },
                    MaximumStatistics = { [HitResult.Great] = 100 },
                };
                return (OsuPerformanceAttributes)new OsuModSpecificPerformanceCalculator().Calculate(score, attrs);
            }

            const long base_legacy = 450000;
            var best = rate(9, 0, 1, base_legacy);
            var worseMeh = rate(8, 1, 1, base_legacy - 50);
            var worseMiss = rate(8, 0, 2, base_legacy - 100);

            Assert.That(best.ScoreBasedEstimatedMissCount, Is.Null);
            Assert.That(worseMeh.ScoreBasedEstimatedMissCount, Is.Null);
            Assert.That(worseMiss.ScoreBasedEstimatedMissCount, Is.Null);
            Assert.That(worseMeh.EffectiveMissCount, Is.GreaterThanOrEqualTo(best.EffectiveMissCount));
            Assert.That(worseMiss.EffectiveMissCount, Is.GreaterThanOrEqualTo(worseMeh.EffectiveMissCount));
            Assert.That(worseMeh.Total, Is.LessThanOrEqualTo(best.Total + 1e-9));
            Assert.That(worseMiss.Total, Is.LessThanOrEqualTo(worseMeh.Total + 1e-9));
        }

        [Test]
        public void TestRelaxManualSpinnerJudgementOrder()
        {
            var ruleset = new OsuRuleset();
            Mod[] mods = [new OsuModRelax()];

            foreach (int gap in new[] { 80, 120, 200, 400 })
            {
                foreach (int span in new[] { 100, 200, 340 })
                {
                    foreach (int length in new[] { 600, 1200, 2000 })
                    {
                        var sb = new StringBuilder();
                        sb.Append("osu file format v14\n\n[General]\nMode:0\nStackLeniency:0\n\n[Metadata]\nTitle:RX spinner audit\nArtist:Local\nCreator:Local\nVersion:Audit\n\n[Difficulty]\nHPDrainRate:5\nCircleSize:4\nOverallDifficulty:8\nApproachRate:9\nSliderMultiplier:1.4\nSliderTickRate:1\n\n[TimingPoints]\n0,500,4,1,0,100,1,0\n\n[HitObjects]\n");
                        int t = 1000;
                        int k = 0;

                        for (int group = 0; group < 4; group++)
                        {
                            if (group == 0)
                            {
                                sb.Append($"256,192,{t},8,0,{t + length},0:0:0:0:\n");
                                t += length + gap;
                            }

                            for (int i = 0; i < (group == 0 ? 3 : 4); i++)
                            {
                                sb.Append($"{256 + (k % 2 == 0 ? -span : span) / 2},{96 + (k % 3) * 96},{t},1,0,0:0:0:0:\n");
                                t += gap;
                                k++;
                            }

                            sb.Append($"256,192,{t},8,0,{t + length},0:0:0:0:\n");
                            t += length + gap;
                        }

                        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(sb.ToString()));
                        using var reader = new LineBufferedReader(stream);
                        var decoded = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
                        decoded.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
                        var wb = new TestWorkingBeatmap(decoded);
                        var playable = wb.GetPlayableBeatmap(ruleset.RulesetInfo, mods);
                        var spinners = playable.HitObjects.OfType<Spinner>().ToArray();

                        Assert.That(spinners, Has.Length.EqualTo(5));
                        Assert.That(spinners.All(s => s.SpinsRequired > 0), Is.True);

                        var attrs = (OsuDifficultyAttributes)new OsuModSpecificDifficultyCalculator(ruleset.RulesetInfo, wb).Calculate(mods);
                        Assert.That(attrs.AutoSpinnerCount, Is.Zero);

                        double calc(int g)
                        {
                            int ok = 16 - g;
                            var score = new ScoreInfo(decoded.BeatmapInfo, ruleset.RulesetInfo)
                            {
                                Mods = mods,
                                Accuracy = (g * 300d + ok * 100d) / 6000d,
                                MaxCombo = 4,
                                Statistics = { [HitResult.Great] = g, [HitResult.Ok] = ok, [HitResult.Miss] = 4 },
                                MaximumStatistics = { [HitResult.Great] = 20 },
                            };
                            return new OsuModSpecificPerformanceCalculator().Calculate(score, attrs).Total;
                        }

                        double before = calc(1);
                        double after = calc(2);
                        Assert.That(after, Is.GreaterThanOrEqualTo(before), $"gap={gap}, span={span}, length={length}");
                    }
                }
            }

            // Positive-PP regime where countGreat < SpinnerCount (3 -> 4 vs 5 manual spinners),
            // so the old Math.Min(SpinnerCount, countGreat) removal would have decreased accuracy and PP.
            var posBuilder = new StringBuilder();
            posBuilder.Append("osu file format v14\n\n[General]\nMode:0\nStackLeniency:0\n\n[Metadata]\nTitle:RX spinner positive\nArtist:Local\nCreator:Local\nVersion:Audit\n\n[Difficulty]\nHPDrainRate:5\nCircleSize:4\nOverallDifficulty:8\nApproachRate:9\nSliderMultiplier:1.4\nSliderTickRate:1\n\n[TimingPoints]\n0,500,4,1,0,100,1,0\n\n[HitObjects]\n");
            int pt = 1000;

            for (int i = 0; i < 40; i++)
            {
                posBuilder.Append($"{256 + (i % 2 == 0 ? -170 : 170)},{96 + (i % 3) * 96},{pt},1,0,0:0:0:0:\n");
                pt += 120;
            }

            for (int s = 0; s < 5; s++)
            {
                posBuilder.Append($"256,192,{pt},8,0,{pt + 1200},0:0:0:0:\n");
                pt += 1320;
            }

            using var posStream = new MemoryStream(Encoding.UTF8.GetBytes(posBuilder.ToString()));
            using var posReader = new LineBufferedReader(posStream);
            var posDecoded = Decoder.GetDecoder<Beatmap>(posReader).Decode(posReader);
            posDecoded.BeatmapInfo.Ruleset = ruleset.RulesetInfo;
            var posWb = new TestWorkingBeatmap(posDecoded);
            var posSpinners = posWb.GetPlayableBeatmap(ruleset.RulesetInfo, mods).HitObjects.OfType<Spinner>().ToArray();
            Assert.That(posSpinners, Has.Length.EqualTo(5));
            Assert.That(posSpinners.All(s => s.SpinsRequired > 0), Is.True);

            var posAttrs = (OsuDifficultyAttributes)new OsuModSpecificDifficultyCalculator(ruleset.RulesetInfo, posWb).Calculate(mods);
            Assert.That(posAttrs.AutoSpinnerCount, Is.Zero);

            double posCalc(int g)
            {
                int ok = 41 - g;
                var score = new ScoreInfo(posDecoded.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = (g * 300d + ok * 100d) / (45 * 300d),
                    MaxCombo = 20,
                    Statistics = { [HitResult.Great] = g, [HitResult.Ok] = ok, [HitResult.Miss] = 4 },
                    MaximumStatistics = { [HitResult.Great] = 45 },
                };
                return new OsuModSpecificPerformanceCalculator().Calculate(score, posAttrs).Total;
            }

            double posBefore = posCalc(3);
            double posAfter = posCalc(4);
            Assert.That(posBefore, Is.Positive);
            Assert.That(posAfter, Is.GreaterThan(posBefore));
        }

        [Test]
        public void TestTouchDeviceRelaxIncludesSliderTracking()
        {
            Mod[] relax = [new OsuModRelax()];
            Mod[] touch = [new OsuModRelax(), new OsuModTouchDevice()];

            var circles = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 56 : 456, 192) }, i => i * 100);
            var circleAttrs = (OsuDifficultyAttributes)CreateDifficultyCalculator(circles).Calculate(touch);
            Assert.That(circleAttrs.RelaxTouchMotion, Is.Zero);
            Assert.That(perfectScore(circles, circleAttrs, touch).Total, Is.Zero);

            var stationarySliders = createPattern(i => new Slider
            {
                Position = new Vector2(i % 2 == 0 ? 56 : 456, 192),
                SliderVelocityMultiplier = 10,
                GenerateTicks = false,
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(i % 2 == 0 ? 20 : -20, 0) }),
            }, i => i * 100);
            var stationaryAttrs = (OsuDifficultyAttributes)CreateDifficultyCalculator(stationarySliders).Calculate(touch);
            Assert.That(stationaryAttrs.RelaxTouchMotion, Is.Zero);
            Assert.That(perfectScore(stationarySliders, stationaryAttrs, touch).Total, Is.Zero);

            var sweepingSliders = createPattern(i => new Slider
            {
                Position = new Vector2(i % 2 == 0 ? 56 : 456, 192),
                SliderVelocityMultiplier = 10,
                GenerateTicks = false,
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(i % 2 == 0 ? 400 : -400, 0) }),
            }, i => i * 100);
            sweepingSliders.Beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 1600 / 6.0 });

            var rxAttrs = (OsuDifficultyAttributes)CreateDifficultyCalculator(sweepingSliders).Calculate(relax);
            var tdAttrs = (OsuDifficultyAttributes)CreateDifficultyCalculator(sweepingSliders).Calculate(touch);

            Assert.That(tdAttrs.RelaxTouchMotion, Is.GreaterThan(0).And.LessThanOrEqualTo(1));
            Assert.That(perfectScore(sweepingSliders, rxAttrs, relax).Total, Is.Positive);
            Assert.That(perfectScore(sweepingSliders, tdAttrs, touch).Total, Is.Positive);
        }

        [Test]
        public void TestOsuLegacyScoreSimulatorReuseIsPure()
        {
            var map = GetBeatmap("diffcalc-test");
            var playable = map.GetPlayableBeatmap(CreateRuleset().RulesetInfo);
            var simulator = new OsuLegacyScoreSimulator();

            var first = simulator.Simulate(map, playable);
            var second = simulator.Simulate(map, playable);

            Assert.That(second.MaxCombo, Is.EqualTo(first.MaxCombo));
            Assert.That(second.BonusScore, Is.EqualTo(first.BonusScore));
            Assert.That(second.ComboScore, Is.EqualTo(first.ComboScore));
            Assert.That(second.AccuracyScore, Is.EqualTo(first.AccuracyScore));
        }

        [Test]
        public void TestWindDownBonusFollowsMovementAndSurvivesAttributeCache()
        {
            var ramp = new ModWindDown { InitialRate = { Value = 2 }, FinalRate = { Value = 0.5 } };
            Mod[] mods = [new OsuModRelax(), ramp];
            var early = createPattern(i => new HitCircle { Position = new Vector2(i < 16 && i % 2 == 1 ? 420 : 80, 192) });
            var late = createPattern(i => new HitCircle { Position = new Vector2(i >= 64 && i % 2 == 1 ? 420 : 80, 192) });
            var fast = (OsuDifficultyAttributes)CreateDifficultyCalculator(early).Calculate(mods);
            var slow = (OsuDifficultyAttributes)CreateDifficultyCalculator(late).Calculate(mods);

            Assert.That(fast.RelaxWindDownBonusFraction, Is.Zero);
            Assert.That(slow.RelaxWindDownBonusFraction, Is.EqualTo(1).Within(1e-9));

            var map = createPattern(i => new HitCircle { Position = new Vector2(i % 2 == 0 ? 80 : 420, 192) });
            var attributes = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
            Assert.That(attributes.RelaxWindDownBonusFraction, Is.GreaterThan(0).And.LessThan(1));
            var values = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            var online = new APIBeatmap { CircleCount = attributes.HitCircleCount };
            var copy = new OsuDifficultyAttributes();
            copy.FromDatabaseAttributes(values, online);
            double pp = perfectScore(map, attributes, mods).Total;

            Assert.That(copy.RelaxWindDownBonusFraction, Is.EqualTo(attributes.RelaxWindDownBonusFraction));
            Assert.That(perfectScore(map, copy, mods).Total, Is.EqualTo(pp).Within(1e-8));
            copy.RelaxWindDownBonusFraction = 1;
            Assert.That(perfectScore(map, copy, mods).Total, Is.GreaterThan(pp));
            values.Remove(2105);
            copy.FromDatabaseAttributes(values, online);
            Assert.That(copy.RelaxWindDownBonusFraction, Is.Null);
            Assert.That(perfectScore(map, copy, mods).Total, Is.LessThan(pp));

            Mod[] steady = [new OsuModRelax(), new OsuModDoubleTime()];
            var fixedRate = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(steady);
            Assert.That(fixedRate.RelaxWindDownBonusFraction, Is.Null);
        }

        [Test]
        public void TestRelaxMultiMissPenaltyHarshnessAndMonotonicity()
        {
            var map = GetBeatmap("diffcalc-test");
            var ruleset = CreateRuleset();
            Mod[] mods = [new OsuModRelax()];
            var calculator = new OsuModSpecificPerformanceCalculator();

            double rate(int targets, double aimStrains, int misses)
            {
                var attributes = new OsuDifficultyAttributes
                {
                    HitCircleCount = targets,
                    MaxCombo = targets,
                    AimDifficulty = 5,
                    AimDifficultStrainCount = aimStrains,
                    AimMovementCount = targets,
                    RelaxMovementCount = targets,
                };
                var score = new ScoreInfo(map.Beatmap.BeatmapInfo, ruleset.RulesetInfo)
                {
                    Mods = mods,
                    Accuracy = 1.0 - (double)misses / targets,
                    MaxCombo = Math.Max(1, targets / (misses + 1)),
                    Statistics =
                    {
                        [HitResult.Great] = targets - misses,
                        [HitResult.Miss] = misses,
                    },
                };
                return ((OsuPerformanceAttributes)calculator.Calculate(score, attributes)).Total;
            }

            double fc = rate(1000, 90, 0);
            Assert.That(fc, Is.Positive);

            double previous = fc;
            for (int m = 1; m <= 40; m++)
            {
                double current = rate(1000, 90, m);
                Assert.That(double.IsFinite(current), Is.True);
                Assert.That(current, Is.GreaterThan(0).And.LessThan(previous));
                previous = current;
            }

            // Gentle on 1-2 miss chokes, harsh on 20-40 misses with no 0.5 floor.
            Assert.That(rate(1000, 90, 1) / fc, Is.InRange(0.90, 0.99));
            Assert.That(rate(1000, 90, 20) / fc, Is.LessThan(0.12));
            Assert.That(rate(1000, 90, 40) / fc, Is.LessThan(0.005));

            // Higher difficult strain count gives slightly more miss budget, and zero strains stays finite.
            Assert.That(rate(1000, 350, 15), Is.GreaterThan(rate(1000, 45, 15)));
            Assert.That(double.IsFinite(rate(1000, 0, 10)), Is.True);
            Assert.That(rate(1000, 0, 10), Is.Positive.And.LessThan(rate(1000, 45, 10)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestLowPrecisionCompressionTargetsHighDifficultyAndPreservesInvariants(bool relax)
        {
            Mod[] baseMods = relax ? [new OsuModRelax()] : [];

            IWorkingBeatmap makeJumps(double gapMs, float spacing, float cs, float od)
            {
                var beatmap = new Beatmap
                {
                    BeatmapInfo = { Ruleset = CreateRuleset().RulesetInfo },
                    Difficulty = new BeatmapDifficulty { CircleSize = cs, ApproachRate = 10, OverallDifficulty = od, SliderMultiplier = 1.6 },
                    StackLeniency = 0,
                };

                for (int i = 0; i < 80; i++)
                {
                    float x = i % 2 == 0 ? 256 - spacing / 2 : 256 + spacing / 2;
                    float y = i % 4 < 2 ? 140 : 244;
                    beatmap.HitObjects.Add(new HitCircle
                    {
                        StartTime = 1000 + i * gapMs,
                        Position = new Vector2(x, y),
                    });
                }

                return new TestWorkingBeatmap(beatmap);
            }

            (OsuDifficultyAttributes diff, OsuPerformanceAttributes perf) eval(IWorkingBeatmap map, Mod[] mods)
            {
                var attrs = (OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(mods);
                return (attrs, perfectScore(map, attrs, mods));
            }

            // 1. Easy/slow jumps under CS=0, OD=0 remain virtually untouched relative to OD=7 at CS=0.
            var slowOd0 = eval(makeJumps(260, 160, 0, 0), baseMods);
            var slowOd7 = eval(makeJumps(260, 160, 0, 7), baseMods);
            Assert.That(slowOd0.diff.AimDifficulty, Is.EqualTo(slowOd7.diff.AimDifficulty).Within(relax ? 1e-6 : 0.05));

            // 2. High-velocity jumps suffer substantial SR and PP drop from CS<3 alone, OD<7 alone, and both combined.
            var fastCs4Od10 = eval(makeJumps(75, 360, 4, 10), baseMods);
            var fastCs4Od7 = eval(makeJumps(75, 360, 4, 7), baseMods);
            var fastCs4Od0 = eval(makeJumps(75, 360, 4, 0), baseMods);
            var fastCs0Od10 = eval(makeJumps(75, 360, 0, 10), baseMods);
            var fastCs0Od0 = eval(makeJumps(75, 360, 0, 0), baseMods);

            Assert.That(fastCs4Od0.diff.StarRating, Is.LessThan(fastCs4Od7.diff.StarRating * 0.85));
            Assert.That(fastCs4Od0.perf.Total, Is.LessThan(fastCs4Od7.perf.Total * 0.65));
            Assert.That(fastCs0Od10.diff.StarRating, Is.LessThan(fastCs4Od10.diff.StarRating * 0.72));
            Assert.That(fastCs0Od0.diff.StarRating, Is.LessThan(fastCs0Od10.diff.StarRating * 0.94));
            Assert.That(fastCs0Od0.perf.Total, Is.LessThan(fastCs0Od10.perf.Total * 0.80));
            Assert.That(fastCs0Od0.diff.StarRating, Is.LessThan(fastCs4Od10.diff.StarRating * 0.65));

            // 3. Strict monotonicity across CS (0 -> 4), OD (0 -> 7), distance, and BPM (1/gap) even at CS=0, OD=0.
            double prevCsSr = 0;
            foreach (float cs in new[] { 0f, 1f, 2f, 3f, 4f })
            {
                double sr = eval(makeJumps(75, 360, cs, 10), baseMods).diff.StarRating;
                Assert.That(sr, Is.GreaterThan(prevCsSr), $"CS={cs}");
                prevCsSr = sr;
            }

            double prevOdSr = 0;
            foreach (float od in new[] { 0f, 2f, 4f, 6f, 7f })
            {
                double sr = eval(makeJumps(75, 360, 4, od), baseMods).diff.StarRating;
                Assert.That(sr, Is.GreaterThan(prevOdSr), $"OD={od}");
                prevOdSr = sr;
            }

            double prevDistSr = 0;
            foreach (float spacing in new[] { 160f, 240f, 320f, 400f })
            {
                double sr = eval(makeJumps(75, spacing, 0, 0), baseMods).diff.StarRating;
                Assert.That(sr, Is.GreaterThan(prevDistSr), $"spacing={spacing}");
                prevDistSr = sr;
            }

            double prevSpeedSr = 0;
            foreach (double gap in new[] { 150.0, 110.0, 85.0, 65.0 })
            {
                double sr = eval(makeJumps(gap, 340, 0, 0), baseMods).diff.StarRating;
                Assert.That(sr, Is.GreaterThan(prevSpeedSr), $"gap={gap}");
                prevSpeedSr = sr;
            }

            // 4. Exact rate-time invariance: 105 ms @ DT 1.4x (OD 1 -> 73.5 / 1.4 = 52.5 ms) matches 75 ms @ NM (OD 4.5 -> 52.5 ms).
            var dt = new OsuModDoubleTime { SpeedChange = { Value = 1.4 } };
            Mod[] dtMods = relax ? [new OsuModRelax(), dt] : [dt];
            var dtMap = eval(makeJumps(105.0, 360, 0, 1), dtMods);
            var nmMap = eval(makeJumps(75.0, 360, 0, 4.5f), baseMods);
            Assert.That(dtMap.diff.AimDifficulty, Is.EqualTo(nmMap.diff.AimDifficulty).Within(1e-6));
        }

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap)
            => new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new OsuRuleset();
    }
}
