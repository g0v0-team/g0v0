// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaMashingTest
    {
        [TestCase(8)]
        [TestCase(10)]
        public void TestNothingChangesAtOrAboveOverallDifficultyEight(double od)
        {
            var attributes = calculate(splitHolds(), od);

            Assert.That(attributes.ReferenceWindowRatio, Is.EqualTo(1));
            Assert.That(attributes.FlooredStarRating, Is.EqualTo(attributes.StarRating));
            Assert.That(attributes.MashCurve.All(v => v == 0), Is.True);

            var score = score98();
            Assert.That(performance(score, attributes), Is.EqualTo(performance(score, withoutMashing(attributes))).Within(1e-9));
        }

        [Test]
        public void TestShortGapsInOneColumnAreFlooredBelowOverallDifficultyEight()
        {
            var attributes = calculate(splitHolds(), 0);

            Assert.That(attributes.ReferenceWindowRatio, Is.LessThan(1));
            Assert.That(attributes.FlooredStarRating, Is.LessThan(attributes.StarRating * 0.8));
        }

        [Test]
        public void TestOrdinaryPatternKeepsItsRating()
        {
            // Nothing in one column is closer than the great window, so the floor changes nothing.
            var attributes = calculate(stream(), 0);
            Assert.That(attributes.FlooredStarRating, Is.EqualTo(attributes.StarRating).Within(1e-9));
        }

        [Test]
        public void TestFloorCutGivesThePpOfTheFlooredRating()
        {
            var attributes = calculate(splitHolds(), 0);
            var score = score98(perfectOnly: true);

            // No judgement below perfect, so the mash curve takes nothing; only the floor cut acts.
            var asFloored = withoutMashing(attributes);
            asFloored.StarRating = attributes.FlooredStarRating;

            double cut = performance(score, attributes);
            Assert.That(cut, Is.LessThan(performance(score, withoutMashing(attributes)) * 0.8));
            // The length multiplier still reads the shown rating, which keeps the two a little apart.
            Assert.That(cut, Is.EqualTo(performance(score, asFloored)).Within(2).Percent);
        }

        [Test]
        public void TestCutEasesInFromEightToFive()
        {
            var attributes = calculate(splitHolds(), 0);
            var score = score98(perfectOnly: true);

            double ppAt(double ratio)
            {
                var copy = withoutMashing(attributes);
                copy.FlooredStarRating = attributes.FlooredStarRating;
                copy.ReferenceWindowRatio = ratio;
                return performance(score, copy);
            }

            double at8 = ppAt(1), at6 = ppAt(ratioAt(6.5)), at5 = ppAt(ratioAt(5)), at0 = ppAt(ratioAt(0));

            Assert.That(at6, Is.LessThan(at8));
            Assert.That(at5, Is.LessThan(at6));
            Assert.That(at0, Is.EqualTo(at5).Within(1e-9));
        }

        [Test]
        public void TestMashCurveTakesLessWithMorePerfects()
        {
            var attributes = calculate(chords(), 0);
            Assert.That(attributes.MashCurve[100], Is.GreaterThan(0));

            double previous = -1;

            foreach (int greats in new[] { 400, 200, 100, 0 })
            {
                double pp = performance(new ScoreInfo
                {
                    Ruleset = new ManiaRuleset().RulesetInfo,
                    Statistics = new Dictionary<HitResult, int> { { HitResult.Perfect, 1000 - greats }, { HitResult.Great, greats } },
                }, attributes);

                Assert.That(pp, Is.GreaterThan(previous));
                Assert.That(double.IsFinite(pp) && pp > 0, Is.True);
                previous = pp;
            }
        }

        [Test]
        public void TestMashCurveNeverCrossesEightyPercent()
        {
            var attributes = calculate(chords(), -10, new ManiaModDifficultyAdjust { ExtendedLimits = { Value = true }, OverallDifficulty = { Value = -10 } });
            double pp = performance(new ScoreInfo
            {
                Ruleset = new ManiaRuleset().RulesetInfo,
                Statistics = new Dictionary<HitResult, int> { { HitResult.Perfect, 100 }, { HitResult.Great, 800 }, { HitResult.Good, 100 } },
            }, attributes);

            Assert.That(pp, Is.GreaterThan(0));
        }

        [TestCase(0)]
        [TestCase(8)]
        public void TestPerformanceSurvivesDatabaseRoundTrip(double od)
        {
            var attributes = calculate(chords(), od);
            var values = attributes.ToDatabaseAttributes().ToDictionary(v => v.attributeId, v => Convert.ToDouble(v.value));
            var copy = new ManiaDifficultyAttributes();
            copy.FromDatabaseAttributes(values, new APIBeatmap());

            Assert.That(copy.TotalNotes, Is.EqualTo(attributes.TotalNotes));
            Assert.That(copy.MashCurve, Is.EqualTo(attributes.MashCurve));
            Assert.That(copy.ReferenceWindowRatio, Is.EqualTo(attributes.ReferenceWindowRatio));
            Assert.That(copy.FlooredStarRating, Is.EqualTo(attributes.FlooredStarRating));
            Assert.That(performance(score98(), attributes), Is.Positive);
            Assert.That(performance(score98(), copy), Is.EqualTo(performance(score98(), attributes)).Within(1e-8));

            if (attributes.ReferenceWindowRatio < 1)
            {
                values.Remove(values.Keys.Max());
                copy.FromDatabaseAttributes(values, new APIBeatmap());
                Assert.That(copy.TotalNotes, Is.Zero);
                Assert.That(copy.MashCurve, Is.All.Zero);
            }

            // A reused attribute instance must not carry a previous map's length or mash curve.
            var legacy = values.Where(pair => pair.Key < 2000).ToDictionary();
            copy.FromDatabaseAttributes(legacy, new APIBeatmap());
            Assert.That(copy.TotalNotes, Is.Zero);
            Assert.That(copy.MashCurve, Is.All.Zero);
            Assert.That(copy.ReferenceWindowRatio, Is.EqualTo(1));
        }

        [Test]
        public void TestOverallDifficultyBelowNormalLimitRatedAsSet()
        {
            var notes = stream();

            var low = new ManiaModDifficultyAdjust { ExtendedLimits = { Value = true } };
            low.OverallDifficulty.Value = -10;
            var zero = new ManiaModDifficultyAdjust();
            zero.OverallDifficulty.Value = 0;

            var atLow = calculate(notes, 8, low);
            var atZero = calculate(notes, 8, zero);

            Assert.That(atLow.StarRating, Is.LessThan(atZero.StarRating));
            Assert.That(atLow.ReferenceWindowRatio, Is.LessThan(atZero.ReferenceWindowRatio));
        }

        [Test]
        public void TestExtendedLowOverallDifficultyMashOrder()
        {
            var notes = Enumerable.Range(0, 150).Select(i => (ManiaHitObject)new Note { StartTime = 1000 + i * 54, Column = i % 4 }).ToList();
            var da = new ManiaModDifficultyAdjust { ExtendedLimits = { Value = true }, OverallDifficulty = { Value = -10 } };
            var attributes = calculate(notes, -10, da);

            double scorePP(int p, int g, int gd, int ok, int meh, int miss) => performance(new ScoreInfo
            {
                Ruleset = new ManiaRuleset().RulesetInfo,
                Statistics = new Dictionary<HitResult, int>
                {
                    { HitResult.Perfect, p },
                    { HitResult.Great, g },
                    { HitResult.Good, gd },
                    { HitResult.Ok, ok },
                    { HitResult.Meh, meh },
                    { HitResult.Miss, miss },
                },
            }, attributes);

            // Exact Lean V07 counterexample at n=150, DA OD=-10 (149P+1Miss -> 149P+1Great).
            double withMiss = scorePP(149, 0, 0, 0, 0, 1);
            double withGreat = scorePP(149, 1, 0, 0, 0, 0);
            Assert.That(withGreat, Is.GreaterThanOrEqualTo(withMiss));

            double[] ladder =
            {
                scorePP(149, 0, 0, 0, 0, 1),
                scorePP(149, 0, 0, 0, 1, 0),
                scorePP(149, 0, 0, 1, 0, 0),
                scorePP(149, 0, 1, 0, 0, 0),
                scorePP(149, 1, 0, 0, 0, 0),
                scorePP(150, 0, 0, 0, 0, 0),
            };

            for (int i = 1; i < ladder.Length; i++)
                Assert.That(ladder[i], Is.GreaterThanOrEqualTo(ladder[i - 1]), $"step {i}");
        }

        [Test]
        public void TestActiveFloorCutIsMonotone()
        {
            var attributes = calculate(splitHolds(), 0);
            int total = (int)attributes.TotalNotes;
            Assert.That(attributes.FlooredStarRating, Is.LessThan(attributes.StarRating));

            double previous = -1;

            for (int greats = 150; greats >= 0; greats--)
            {
                double pp = performance(new ScoreInfo
                {
                    Ruleset = new ManiaRuleset().RulesetInfo,
                    Statistics = new Dictionary<HitResult, int>
                    {
                        { HitResult.Perfect, total - greats },
                        { HitResult.Great, greats },
                    },
                }, attributes);

                Assert.That(double.IsFinite(pp), Is.True);
                Assert.That(pp, Is.GreaterThanOrEqualTo(previous), $"greats={greats}");
                previous = pp;
            }

            // Active floor must never raise PP above the unfloored score.
            var perfectOnly = new ScoreInfo
            {
                Ruleset = new ManiaRuleset().RulesetInfo,
                Statistics = new Dictionary<HitResult, int> { { HitResult.Perfect, total } },
            };
            Assert.That(performance(perfectOnly, attributes), Is.LessThanOrEqualTo(performance(perfectOnly, withoutMashing(attributes))));
        }

        [Test]
        public void TestMashCurveCountsHoldJudgements()
        {
            var holdsAndTaps = new List<ManiaHitObject>();
            var taps = new List<ManiaHitObject>();

            for (int i = 0; i < 9; i++)
            {
                double time = 1000 + i * 40;
                int weight = i < 7 ? 2 : 1;

                if (i < 7)
                    holdsAndTaps.Add(new HoldNote { StartTime = time, Column = i % 4, Duration = 500 });
                else
                    holdsAndTaps.Add(new Note { StartTime = time, Column = i % 4 });

                for (int j = 0; j < weight; j++)
                    taps.Add(new Note { StartTime = time, Column = (i + j) % 4 });
            }

            var withHolds = calculate(holdsAndTaps, 0);
            var withoutHolds = calculate(taps, 0);

            Assert.That(withHolds.ReferenceWindowRatio, Is.LessThan(1));
            Assert.That(withHolds.MashCurve, Is.EqualTo(withoutHolds.MashCurve).Within(1e-12));
        }

        private static double ratioAt(double od)
        {
            var atReference = new Scoring.ManiaHitWindows();
            atReference.SetDifficulty(8);
            var atOd = new Scoring.ManiaHitWindows();
            atOd.SetDifficulty(od);
            return Math.Min(1, atReference.WindowFor(HitResult.Great) / atOd.WindowFor(HitResult.Great));
        }

        private static ScoreInfo score98(bool perfectOnly = false) => new ScoreInfo
        {
            Ruleset = new ManiaRuleset().RulesetInfo,
            Statistics = perfectOnly
                ? new Dictionary<HitResult, int> { { HitResult.Perfect, 980 }, { HitResult.Miss, 20 } }
                : new Dictionary<HitResult, int> { { HitResult.Perfect, 900 }, { HitResult.Great, 80 }, { HitResult.Good, 15 }, { HitResult.Miss, 5 } },
        };

        private static ManiaDifficultyAttributes withoutMashing(ManiaDifficultyAttributes a) => new ManiaDifficultyAttributes
        {
            StarRating = a.StarRating,
            Variety = a.Variety,
            AccScalar = a.AccScalar,
            TotalNotes = a.TotalNotes,
            MaxCombo = a.MaxCombo,
            Mods = a.Mods,
            FlooredStarRating = a.StarRating,
            ReferenceWindowRatio = 1,
        };

        private static double performance(ScoreInfo score, ManiaDifficultyAttributes attributes)
            => new ManiaPerformanceCalculator().Calculate(score, attributes).Total;

        /// <summary>
        /// What Invert makes of short hold notes: in every column, two notes 20 ms apart every 120 ms, columns staggered by 30 ms.
        /// </summary>
        private static List<ManiaHitObject> splitHolds()
        {
            var notes = new List<ManiaHitObject>();

            for (int i = 0; i < 200; i++)
            {
                for (int column = 0; column < 4; column++)
                {
                    double t = 1000 + i * 120 + column * 30;
                    notes.Add(new Note { StartTime = t, Column = column });
                    notes.Add(new Note { StartTime = t + 20, Column = column });
                }
            }

            return notes;
        }

        /// <summary>
        /// A stream over four columns, a note every 90 ms, so each column has a note every 360 ms.
        /// </summary>
        private static List<ManiaHitObject> stream()
            => Enumerable.Range(0, 800).Select(i => (ManiaHitObject)new Note { StartTime = 1000 + i * 90, Column = i % 4 }).ToList();

        /// <summary>
        /// Single notes 25 ms apart over four columns, which wide windows let one press take two at a time.
        /// </summary>
        private static List<ManiaHitObject> chords()
            => Enumerable.Range(0, 1000).Select(i => (ManiaHitObject)new Note { StartTime = 1000 + i * 25 + (i / 2) * 100, Column = i % 4 }).ToList();

        private static ManiaDifficultyAttributes calculate(List<ManiaHitObject> notes, double od, params Mod[] mods)
        {
            var beatmap = new ManiaBeatmap(new StageDefinition(4))
            {
                HitObjects = notes,
                BeatmapInfo =
                {
                    Ruleset = new ManiaRuleset().RulesetInfo,
                    Difficulty = new BeatmapDifficulty { OverallDifficulty = (float)od },
                },
            };

            var working = new TestWorkingBeatmap(beatmap);
            return (ManiaDifficultyAttributes)new ManiaDifficultyCalculator(new ManiaRuleset().RulesetInfo, working).Calculate(mods);
        }
    }
}
