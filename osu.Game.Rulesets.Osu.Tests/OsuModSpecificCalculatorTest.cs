// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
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

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuModSpecificCalculatorTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Osu.Tests";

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

        [Test]
        public void TestRelaxDirectionalOverlap()
        {
            double aim(Vector2 axis, Vector2 velocity, float spacing)
            {
                var map = createPattern(i => new HitCircle
                {
                    Position = new Vector2(256, 192) + velocity * (i - 40) + axis * (i % 2 == 0 ? spacing / 2 : -spacing / 2)
                });
                return ((OsuDifficultyAttributes)CreateDifficultyCalculator(map).Calculate(new Mod[] { new OsuModRelax() })).AimDifficulty;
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
            Mod[] mods = { new OsuModRelax() };
            Assert.That(missScore(beatmap, copy, mods, 25, 3).Total,
                Is.EqualTo(missScore(beatmap, attributes, mods, 25, 3).Total).Within(1e-6));

            var incomplete = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            incomplete.Remove(incomplete.Keys.Max());
            copy.FromDatabaseAttributes(incomplete, onlineInfo);
            Assert.That(copy.RelaxMotionCurve, Is.Null);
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

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap)
            => new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new OsuRuleset();
    }
}
