// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mods;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaSunnyDifficultyTest
    {
        [Test]
        public void TestSwitchesHandlesDegenerateTimings()
        {
            var single = new List<Difficulty.Calculators.Note> { new Difficulty.Calculators.Note(0, 1000, -1) };
            Assert.That(Difficulty.Calculators.MACalculator.Switches(single, new List<Difficulty.Calculators.Note>(), new double[] { 0, 1000 }, new double[] { 4, 4 }, new double[] { 1, 1 }), Is.EqualTo(1));

            var chord = new List<Difficulty.Calculators.Note>
            {
                new Difficulty.Calculators.Note(0, 1000, -1),
                new Difficulty.Calculators.Note(1, 1000, -1),
                new Difficulty.Calculators.Note(2, 1000, -1),
            };
            Assert.That(Difficulty.Calculators.MACalculator.Switches(chord, new List<Difficulty.Calculators.Note>(), new double[] { 0, 1000 }, new double[] { 4, 4 }, new double[] { 1, 1 }), Is.EqualTo(1));

            // Over 51 simultaneous notes make the earliest moving-average windows identically zero.
            var stackThenMove = new List<Difficulty.Calculators.Note>();
            for (int i = 0; i < 60; i++)
                stackThenMove.Add(new Difficulty.Calculators.Note(i % 4, 1000, -1));
            stackThenMove.Add(new Difficulty.Calculators.Note(0, 2000, -1));

            double result = Difficulty.Calculators.MACalculator.Switches(stackThenMove, new List<Difficulty.Calculators.Note>(), new double[] { 0, 1000, 2000 }, new double[] { 4, 4, 4 }, new double[] { 1, 1, 1 });
            Assert.That(double.IsFinite(result), Is.True);
            Assert.That(result, Is.EqualTo(Math.Sqrt(1.0 / 60) * Math.Pow(4, 0.25) / 2.0 + 0.5).Within(1e-12));

            // Zero weights also produce a zero denominator and must not divide by zero.
            var heads = new List<Difficulty.Calculators.Note>();
            var tails = new List<Difficulty.Calculators.Note>();
            var cornerList = new SortedSet<double>();

            for (int i = 0; i < 120; i++)
            {
                int t = 1000 + i * 100 + (i % 3) * 20;
                cornerList.Add(t);
                int tail = i % 5 == 0 ? t + 200 : -1;
                heads.Add(new Difficulty.Calculators.Note(i % 4, t, tail));
                if (tail >= 0)
                {
                    cornerList.Add(tail);
                    tails.Add(new Difficulty.Calculators.Note(i % 4, t, tail));
                }
            }

            double[] corners = cornerList.ToArray();
            double[] ks = corners.Select((_, i) => 2.0 + i % 4).ToArray();
            double[] weights = corners.Select((_, i) => 0.5 + i * 0.1).ToArray();

            Assert.That(Difficulty.Calculators.MACalculator.Switches(heads, tails, corners, ks, new double[corners.Length]), Is.EqualTo(1));

            // Compare ordinary head + tail sequences (spanning > 100 gaps) against the direct moving-average formula.
            (double sig, double refSig, int count) reference(int[] times)
            {
                int gapCount = times.Length - 1;
                double[] gaps = Enumerable.Range(0, gapCount).Select(i => (double)(times[i + 1] - times[i])).ToArray();
                double sig = 0;
                double sumRef = 0;

                for (int i = 0; i < gapCount; i++)
                {
                    int start = Math.Max(0, i - 50);
                    int end = Math.Min(i + 50, gapCount - 1);
                    double avg = gaps.Skip(start).Take(end - start + 1).Average();
                    int index = Difficulty.Calculators.MACalculator.LowerBound(corners, times[i]);
                    sig += Math.Sqrt(gaps[i] / avg / gapCount * weights[index]) * Math.Pow(ks[index], 0.25);
                    sumRef += gaps[i] / avg * weights[index];
                }

                return (sig, Math.Sqrt(sumRef), gapCount);
            }

            var h = reference(heads.Select(n => n.Head).ToArray());
            var tl = reference(tails.Select(n => n.Tail).ToArray());
            double expected = (h.sig * h.count + tl.sig * tl.count) / (h.refSig * h.count + tl.refSig * tl.count) / 2.0 + 0.5;
            double actual = Difficulty.Calculators.MACalculator.Switches(heads, tails, corners, ks, weights);

            Assert.That(actual, Is.EqualTo(expected).Within(1e-12));
        }

        [Test]
        public void TestMovingBeatmapInTimeChangesNothing()
        {
            double baseline = starRating(pattern(0));

            foreach (double offset in new[] { -3000, 37.0, 250, 401, 999, 5000 })
                Assert.That(starRating(pattern(offset)), Is.EqualTo(baseline).Within(1e-9), $"offset {offset}");
        }

        [Test]
        public void TestFirstNoteCounts()
        {
            var notes = pattern(1000);
            var withoutFirst = notes.Skip(1).ToList();

            var attributes = calculate(notes);
            Assert.That(attributes.TotalNotes, Is.EqualTo(notes.Count));
            Assert.That(attributes.StarRating, Is.Not.EqualTo(calculate(withoutFirst).StarRating));
        }

        [Test]
        public void TestDegenerateBeatmapsAreFinite()
        {
            var cases = new List<List<ManiaHitObject>>
            {
                new List<ManiaHitObject> { new Note { StartTime = 500, Column = 0 } },
                Enumerable.Range(0, 4).Select(c => (ManiaHitObject)new Note { StartTime = 500, Column = c }).ToList(),
                new List<ManiaHitObject> { new HoldNote { StartTime = 500, Duration = 2000, Column = 1 } },
            };

            foreach (var notes in cases)
            {
                var attributes = calculate(notes);
                Assert.That(double.IsFinite(attributes.StarRating), Is.True);
                Assert.That(double.IsFinite(attributes.AccScalar), Is.True);
                Assert.That(double.IsFinite(attributes.Variety), Is.True);
            }
        }

        [Test]
        public void TestLowerOverallDifficultyRatesLower()
        {
            var notes = pattern(1000);
            Assert.That(calculate(notes, od: 0).StarRating, Is.LessThan(calculate(notes, od: 8).StarRating));
        }

        [Test]
        public void TestExtendedOverallDifficultyRatedAtNormalLimit()
        {
            var notes = pattern(1000);

            var extended = new ManiaModDifficultyAdjust { ExtendedLimits = { Value = true } };
            extended.OverallDifficulty.Value = 13;
            var normal = new ManiaModDifficultyAdjust();
            normal.OverallDifficulty.Value = 10;

            Assert.That(calculate(notes, mods: extended).StarRating, Is.EqualTo(calculate(notes, mods: normal).StarRating));
        }

        [Test]
        public void TestWindUpIsRatedBetweenItsRates()
        {
            var notes = pattern(1000);

            double start = calculate(notes, mods: new ManiaModDoubleTime { SpeedChange = { Value = 1.0 } }).StarRating;
            double end = calculate(notes, mods: new ManiaModDoubleTime { SpeedChange = { Value = 1.5 } }).StarRating;
            double ramp = calculate(notes, mods: new ModWindUp { InitialRate = { Value = 1.0 }, FinalRate = { Value = 1.5 } }).StarRating;

            Assert.That(ramp, Is.GreaterThan(start * 1.05));
            Assert.That(ramp, Is.LessThan(end));
        }

        [TestCase(1.5)]
        [TestCase(0.75)]
        public void TestRateMatchesTheSameNotesPlayedAtThatSpeed(double rate)
        {
            // Hit windows stay the same in real time at any rate, so playing a map faster is the same as playing faster notes.
            var notes = pattern(1000);
            var stretched = notes.Select(n => n is HoldNote hold
                ? (ManiaHitObject)new HoldNote { StartTime = hold.StartTime * rate, Duration = hold.Duration * rate, Column = hold.Column }
                : new Note { StartTime = n.StartTime * rate, Column = n.Column }).ToList();

            Mod mod = rate > 1
                ? new ManiaModDoubleTime { SpeedChange = { Value = rate } }
                : new ManiaModHalfTime { SpeedChange = { Value = rate } };

            Assert.That(calculate(stretched, mods: mod).StarRating, Is.EqualTo(calculate(notes).StarRating).Within(0.5).Percent);
        }

        [Test]
        public void TestNoReleaseRatesHoldNotesLower()
        {
            var notes = pattern(1000);
            Assert.That(calculate(notes, mods: new ManiaModNoRelease()).StarRating, Is.LessThan(calculate(notes).StarRating));

            var taps = notes.Select(n => (ManiaHitObject)new Note { StartTime = n.StartTime, Column = n.Column }).ToList();
            Assert.That(calculate(taps, mods: new ManiaModNoRelease()).StarRating, Is.EqualTo(calculate(taps).StarRating));
        }

        [TestCase(0.5)]
        [TestCase(0.37)]
        [TestCase(123.456)]
        public void TestFractionalOffsetDoesNotChangeRating(double offset)
        {
            // Lean V18 counterexample: (0.25, 1.75) shifted by +0.5 used to change the integer gap from 1 ms to 2 ms.
            var pair = new List<ManiaHitObject>
            {
                new Note { StartTime = 1000.25, Column = 0 },
                new Note { StartTime = 1001.75, Column = 1 },
            };
            var pairShifted = pair.Select(n => (ManiaHitObject)new Note { StartTime = n.StartTime + offset, Column = n.Column }).ToList();
            var pairBase = calculate(pair, od: 0);
            var pairAfter = calculate(pairShifted, od: 0);

            Assert.That(pairAfter.StarRating, Is.EqualTo(pairBase.StarRating).Within(1e-12));
            Assert.That(pairAfter.FlooredStarRating, Is.EqualTo(pairBase.FlooredStarRating).Within(1e-12));
            Assert.That(pairAfter.MashCurve, Is.EqualTo(pairBase.MashCurve).Within(1e-12));

            var map = pattern(1000.25);
            var mapShifted = map.Select(n => n is HoldNote hold
                ? (ManiaHitObject)new HoldNote { StartTime = hold.StartTime + offset, Duration = hold.Duration, Column = hold.Column }
                : new Note { StartTime = n.StartTime + offset, Column = n.Column }).ToList();

            var mapBase = calculate(map, od: 0);
            var mapAfter = calculate(mapShifted, od: 0);

            Assert.That(mapAfter.StarRating, Is.EqualTo(mapBase.StarRating).Within(1e-9));
            Assert.That(mapAfter.FlooredStarRating, Is.EqualTo(mapBase.FlooredStarRating).Within(1e-9));
            Assert.That(mapAfter.MashCurve, Is.EqualTo(mapBase.MashCurve).Within(1e-9));
        }

        /// <summary>
        /// About a minute of a varied four key pattern, with some hold notes, starting at <paramref name="start"/>.
        /// </summary>
        private static List<ManiaHitObject> pattern(double start)
        {
            var random = new Random(3);
            var notes = new List<ManiaHitObject>();
            double time = start;

            for (int i = 0; i < 400; i++)
            {
                int column = random.Next(0, 4);

                if (i % 17 == 0)
                    notes.Add(new HoldNote { StartTime = time, Duration = 300, Column = column });
                else
                    notes.Add(new Note { StartTime = time, Column = column });

                if (i % 5 == 0)
                    notes.Add(new Note { StartTime = time, Column = (column + 2) % 4 });

                time += random.Next(0, 3) == 0 ? 75 : 150;
            }

            return notes;
        }

        private static double starRating(List<ManiaHitObject> notes) => calculate(notes).StarRating;

        private static ManiaDifficultyAttributes calculate(List<ManiaHitObject> notes, double od = 8, params Mod[] mods)
        {
            var beatmap = new ManiaBeatmap(new StageDefinition(4))
            {
                HitObjects = notes.Select(clone).ToList(),
                BeatmapInfo =
                {
                    Ruleset = new ManiaRuleset().RulesetInfo,
                    Difficulty = new BeatmapDifficulty { OverallDifficulty = (float)od },
                },
            };

            var working = new TestWorkingBeatmap(beatmap);
            return (ManiaDifficultyAttributes)new ManiaDifficultyCalculator(new ManiaRuleset().RulesetInfo, working).Calculate(mods);
        }

        private static ManiaHitObject clone(ManiaHitObject hitObject) => hitObject switch
        {
            HoldNote hold => new HoldNote { StartTime = hold.StartTime, Duration = hold.Duration, Column = hold.Column },
            _ => new Note { StartTime = hitObject.StartTime, Column = hitObject.Column },
        };
    }
}
