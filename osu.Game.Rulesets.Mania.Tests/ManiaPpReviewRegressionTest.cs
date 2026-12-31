// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.Difficulty.Calculators;
using osu.Game.Rulesets.Mania.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Scoring;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using ManiaNote = osu.Game.Rulesets.Mania.Objects.Note;
using SunnyNote = osu.Game.Rulesets.Mania.Difficulty.Calculators.Note;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaPpReviewRegressionTest
    {
        [Test]
        public void TestStepInterpolationRetainsExactGridCorners()
        {
            double[] grid = [0, 10, 20, 30];
            double[] values = [1, 7, 13, 19];
            double[] queries = [-1, 0, 5, 10, 14, 20, 25, 30, 31];
            Assert.That(MACalculator.StepInterp(queries, grid, values), Is.EqualTo(new double[] { 1, 1, 1, 7, 7, 13, 13, 19, 19 }));
        }

        [TestCase(30, 23)]
        [TestCase(65, 34.5)]
        [TestCase(135, 23)]
        public void TestIncrementalMashCurveMatchesEveryPrefix(double window, double reference)
        {
            var random = new Random(174927);
            var prefix = new SunnySkill.MashPrefix(window, reference);
            var heads = new List<(double head, int weight)>();
            double head = 1000;
            for (int i = 0; i < 450; i++)
            {
                head += i % 5 == 0 || i % 7 == 0 ? 0 : random.NextDouble() * 200;
                int weight = i % 3 == 0 ? 2 : 1;
                heads.Add((head, weight));
                Assert.That(prefix.TryAppend(head, weight), Is.True);
                var groups = heads.GroupBy(x => x.head).Select(g => (time: g.Key, count: g.Sum(x => x.weight))).OrderBy(g => g.time).ToArray();
                var advantages = new List<double>(heads.Sum(x => x.weight));
                for (int g = 0; g < groups.Length; g++)
                {
                    double gap = double.MaxValue;
                    if (g > 0) gap = Math.Min(gap, groups[g].time - groups[g - 1].time);
                    if (g + 1 < groups.Length) gap = Math.Min(gap, groups[g + 1].time - groups[g].time);
                    double a = 0;
                    if (gap < 2 * window)
                    {
                        double room = 1 - Math.Max(0, 2 * reference - gap) / (2 * window - gap);
                        double reach = Math.Pow(Math.Min(1, (window - reference) / Math.Max(gap, 1)), 5);
                        a = Math.Min(Math.Clamp(room, 0, 1), reach);
                    }
                    for (int j = 0; j < groups[g].count; j++) advantages.Add(a);
                }

                advantages.Sort((a, b) => b.CompareTo(a));
                double[] expected = new double[101];
                double sum = 0;
                int taken = 0;
                for (int q = 0; q < expected.Length; q++)
                {
                    double exact = q / (double)(expected.Length - 1) * advantages.Count;
                    int whole = Math.Min(advantages.Count, (int)Math.Floor(exact));
                    while (taken < whole) sum += advantages[taken++];
                    double fraction = exact - whole;
                    expected[q] = (sum + (whole < advantages.Count ? advantages[whole] * fraction : 0)) / advantages.Count;
                }

                Assert.That(prefix.Curve(), Is.EqualTo(expected), $"prefix {i}");
            }

            Assert.That(prefix.TryAppend(head - 1, 1), Is.False);
            Assert.That(prefix.TryAppend(head + 1, 0), Is.False);
        }

        [Test]
        public void TestPersistentCornerGridMatchesDirectPrefix()
        {
            var random = new Random(57691);
            var grid = new MACalculator.CornerGrid();
            var times = new List<int>();
            int head = 1000;
            for (int i = 0; i < 500; i++)
            {
                head += i % 7 == 0 ? 0 : random.Next(1, 95);
                int tail = i % 3 == 0 ? head + random.Next(0, 2500) : -1;
                if (i % 17 == 0) tail = 100000 + i;
                Assert.That(grid.TryAppend(new SunnyNote(i % 4, head, tail)), Is.True);
                times.Add(head);
                if (tail >= 0) times.Add(tail);
                int T = times.Max() + 1;
                Assert.That(grid.EndTime, Is.EqualTo(T));
                double[] direct(int[] offsets) => times.SelectMany(t => offsets.Select(d => t + d))
                                                      .Append(0).Append(T).Where(t => t >= 0 && t <= T)
                                                      .Distinct().OrderBy(t => t).Select(t => (double)t).ToArray();
                double[] expectedBase = direct([0, 501, -499, 1]);
                double[] expectedA = direct([0, 1000, -1000]);
                var actual = grid.Build();
                Assert.That(actual.Base, Is.EqualTo(expectedBase));
                Assert.That(actual.A, Is.EqualTo(expectedA));
                Assert.That(actual.All, Is.EqualTo(expectedBase.Concat(expectedA).Distinct().OrderBy(t => t).ToArray()));
                Assert.That(grid.Build().All, Is.SameAs(actual.All), "unchanged prefix cache");
            }

            Assert.That(grid.TryAppend(new SunnyNote(0, int.MaxValue, -1)), Is.False);
        }

        [Test]
        public void TestBatchedPercentileInputGuards()
        {
            var curve = new DecreasingRearrangement();
            curve.AddConstant(3, 1);
            double[] aliased = new[] { 0.9, 0.1 };
            Assert.Throws<ArgumentException>(() => curve.PercentilesDescending(aliased, aliased));
            Assert.Throws<ArgumentException>(() => curve.PercentilesDescending(new[] { 0.1, 0.9 }, new double[2]));
            Assert.Throws<ArgumentException>(() => curve.PercentilesDescending(new[] { double.NaN }, new double[1]));

            // A malformed NaN level must not make the shared batch cursor stall.
            curve.AddConstant(double.NaN, 1);
            double[] actual = new double[1];
            curve.PercentilesDescending(new[] { 0.5 }, actual);
            Assert.That(actual[0], Is.NaN);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestBatchedPercentilesMatchEachScalarQuery(bool decaying)
        {
            var random = new Random(decaying ? 5817 : 7628);
            for (int trial = 0; trial < 80; trial++)
            {
                var curve = new DecreasingRearrangement();
                if (trial > 0)
                {
                    for (int i = 0; i < 80; i++)
                    {
                        double level = i % 9 == 0 ? 0 : random.Next(1, 20) / 3.0;
                        double weight = random.Next(1, 40) / 2.0;
                        if (decaying && i % 3 == 0)
                            curve.AddDecaying(level, weight, random.Next(1, 30));
                        else
                            curve.AddConstant(level, weight);
                    }
                }

                double[] fractions = Enumerable.Range(0, 100).Select(i => i / 99.0)
                                               .Concat(new[] { 1.0, 0.5, 0.5, 0.0 })
                                               .OrderByDescending(x => x).ToArray();
                double[] actual = new double[fractions.Length];
                curve.PercentilesDescending(fractions, actual);
                Assert.That(actual, Is.EqualTo(fractions.Select(curve.Percentile).ToArray()));
            }
        }

        [Test]
        public void TestSortedSweepsMatchBinarySearchReference()
        {
            var random = new Random(32849);
            for (int trial = 0; trial < 100; trial++)
            {
                double[] grid = Enumerable.Range(0, 100).Select(_ => (double)random.Next(0, 10000)).Distinct().OrderBy(x => x).ToArray();
                double[] values = grid.Select(_ => random.NextDouble() * 100).ToArray();
                double[] queries = grid.Concat(Enumerable.Range(0, 50).Select(_ => (double)random.Next(-10, 10010))).Distinct().OrderBy(x => x).ToArray();
                Assert.That(MACalculator.StepInterpSorted(queries, grid, values), Is.EqualTo(MACalculator.StepInterp(queries, grid, values)));

                double interpolate(double q)
                {
                    if (q <= grid[0]) return values[0];
                    if (q >= grid[^1]) return values[^1];
                    int i = Array.BinarySearch(grid, q);
                    if (i < 0) i = ~i;
                    int j = i - 1;
                    double t = (q - grid[j]) / (grid[j + 1] - grid[j]);
                    return values[j] + t * (values[j + 1] - values[j]);
                }

                Assert.That(MACalculator.InterpValues(queries, grid, values), Is.EqualTo(queries.Select(interpolate).ToArray()));
                double[] cumsum = new double[grid.Length];
                for (int i = 1; i < grid.Length; i++)
                    cumsum[i] = cumsum[i - 1] + values[i - 1] * (grid[i] - grid[i - 1]);

                double integral(double q)
                {
                    if (q <= grid[0]) return 0;
                    if (q >= grid[^1]) return cumsum[^1];
                    int i = Array.BinarySearch(grid, q);
                    if (i < 0) i = ~i;
                    int j = i - 1;
                    return cumsum[j] + values[j] * (q - grid[j]);
                }

                double[] expected = grid.Select(x => 0.001 * (integral(Math.Min(x + 500, grid[^1])) - integral(Math.Max(x - 500, grid[0])))).ToArray();
                Assert.That(MACalculator.SmoothOnCorners(grid, values, 500, 0.001, "sum"), Is.EqualTo(expected));
                var times = Enumerable.Range(0, 300).Select(_ => random.Next(0, 10000)).Concat(grid.Select(x => (int)x)).OrderBy(x => x).ToList();
                Assert.That(MACalculator.CountWindowSorted(grid, times), Is.EqualTo(grid.Select(t => (double)times.Count(time => time >= t - 500 && time < t + 500)).ToArray()));
            }
        }

        [TestCase(4, 34.5 / 47.5)]
        [TestCase(5, 1)]
        [TestCase(7, 1)]
        [TestCase(8, 1)]
        public void TestClassicConvertUsesActualWindow(double od, double ratio)
        {
            var beatmap = new ManiaBeatmap(new StageDefinition(4))
            {
                BeatmapInfo = { Ruleset = new OsuRuleset().RulesetInfo },
                Difficulty = { OverallDifficulty = (float)od },
            };
            var note = new ManiaNote { StartTime = 1000 };
            note.ApplyDefaults(new ControlPointInfo(), beatmap.Difficulty);
            beatmap.HitObjects.Add(note);
            new ManiaModClassic().ApplyToBeatmap(beatmap);
            var windows = (ManiaHitWindows)note.HitWindows;

            Assert.That(windows.ClassicModActive && windows.IsConvert, Is.True);
            Assert.That(ManiaDifficultyCalculator.ReferenceWindowRatioFor(beatmap), Is.EqualTo(ratio).Within(1e-12));
            windows.SpeedMultiplier = 1.5;
            var reference = new ManiaHitWindows { ClassicModActive = true, IsConvert = true, SpeedMultiplier = 1.5 };
            reference.SetDifficulty(8);
            Assert.That(ManiaDifficultyCalculator.ReferenceWindowRatioFor(beatmap), Is.EqualTo(Math.Min(1, reference.WindowFor(HitResult.Great) / windows.WindowFor(HitResult.Great))).Within(1e-12));
        }

        [Test]
        public void TestHoldIntervalMatchesDenseReferenceAtEachPrefix()
        {
            var sparse = new MACalculator.HoldBodyIntegral();
            var random = new Random(58751);
            const int length = 1600;
            double[] dense = new double[length];

            for (int note = 0; note < 80; note++)
            {
                int head = random.Next(0, length - 300);
                int tail = Math.Min(length, head + random.Next(0, 300));
                sparse.Add(head, tail);
                int start = Math.Min(head + 60, tail);
                int mid = Math.Min(head + 120, tail);
                for (int i = start; i < mid; i++)
                    dense[i] += 1.3;
                for (int i = mid; i < tail; i++)
                    dense[i] += 1.0;

                for (int query = 0; query < 20; query++)
                {
                    int a = random.Next(0, length);
                    int b = random.Next(a, length + 1);
                    double expected = dense.Skip(a).Take(b - a).Sum(v => Math.Min(v, 2.5 + 0.5 * v));
                    Assert.That(sparse.Sum(a, b), Is.EqualTo(expected).Within(1e-8));
                }
            }

            var distant = new MACalculator.HoldBodyIntegral();
            distant.Add(100000000, 100000200);
            Assert.That(distant.Sum(0, 100000200), Is.EqualTo(158).Within(1e-9));
        }

        [TestCase(7, 0)]
        [TestCase(17, 37)]
        [TestCase(783, 90)]
        public void TestIncrementalVarietyMatchesEveryPrefix(int seed, int firstQuery)
        {
            var rng = new Random(seed);
            var prefix = new MACalculator.PrefixState(4);
            var source = new List<SunnyNote>();
            int head = 1000;

            for (int i = 0; i < 500; i++)
            {
                // Include chords, repeated tails, out-of-order releases and tap sentinel gaps.
                head += i % 5 == 0 ? 0 : rng.Next(1, 160);
                int column = rng.Next(4);
                int tail = i % 3 == 0 ? head + rng.Next(0, 1200) : -1;
                if (i % 11 == 0)
                    tail = 100000;
                var note = new SunnyNote(column, head, tail);
                source.Add(note);
                prefix.Append(new SunnyNote(column, head, tail));

                if (i < firstQuery)
                    continue;

                var cols = Enumerable.Range(0, 4).Select(k => source.Where(n => n.Column == k).ToList()).ToList();
                double expected = MACalculator.Variety(source, cols);
                double actual = prefix.Variety();
                Assert.That(actual, Is.EqualTo(expected).Within(1e-10), $"prefix {i}");
                Assert.That(prefix.Variety(), Is.EqualTo(actual), "same-prefix cache");
                if (i % 29 == 0 || i == 499)
                    Assert.That(prefix.Variety(true), Is.EqualTo(expected), "exact final/reference path");
            }
        }

        [Test]
        public void TestIncrementalVarietyFallsBackOnOutOfOrderInput()
        {
            var source = new List<SunnyNote>
            {
                new SunnyNote(0, 1000, -1),
                new SunnyNote(1, 1100, 1500),
                new SunnyNote(0, 1050, -1),
                new SunnyNote(1, 1200, 1300)
            };
            var prefix = new MACalculator.PrefixState(2);
            var seen = new List<SunnyNote>();
            foreach (var note in source)
            {
                seen.Add(note);
                prefix.Append(new SunnyNote(note.Column, note.Head, note.Tail));
                var columns = Enumerable.Range(0, 2).Select(k => seen.Where(n => n.Column == k).ToList()).ToList();
                Assert.That(prefix.Variety(), Is.EqualTo(MACalculator.Variety(seen, columns)));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestIncrementalPrefixMatchesFreshCalculation(bool classic)
        {
            var prefix = new MACalculator.PrefixState(4);
            var source = new List<(int column, int head, int tail)>();
            for (int i = 0; i < 48; i++)
            {
                int h = 1000 + i * 43;
                int c = i % 4;
                int t = i % 3 == 0 ? h + 170 + i : -1;
                source.Add((c, h, t));
                prefix.Append(new SunnyNote(c, h, t));
                foreach (double floor in new[] { 0.0, 0.05 })
                {
                    var notes = source.Select(n => new SunnyNote(n.column, n.head, n.tail)).ToList();
                    var columns = Enumerable.Range(0, 4).Select(k => notes.Where(n => n.Column == k).ToList()).ToList();
                    var direct = MACalculator.Calculate(notes, columns, 4, 0.08, classic, true, floor);
                    var incremental = prefix.Calculate(0.08, classic, true, floor);
                    Assert.That(incremental.SR, Is.EqualTo(direct.SR).Within(1e-10), $"prefix {i}");
                    Assert.That(incremental.Spikiness, Is.EqualTo(direct.Spikiness).Within(1e-9));
                    Assert.That(incremental.Switches, Is.EqualTo(direct.Switches).Within(1e-9));
                }
            }
        }

        [Test]
        public void TestIdenticalStackedHoldsAreOrderStable()
        {
            var notes = new List<SunnyNote>();
            for (int i = 0; i < 30; i++)
                notes.Add(new SunnyNote(i % 4, 1000 + i * 90, i % 3 == 0 ? 1000 + i * 90 + 250 : -1));

            int head = 1000 + 4 * 90;
            notes.Add(new SunnyNote(0, head, head + 300));
            notes.Add(new SunnyNote(0, head, head + 300));

            var columns = Enumerable.Range(0, 4).Select(k => notes.Where(n => n.Column == k).ToList()).ToList();
            SRParams expected = MACalculator.Calculate(notes, columns, 4, 0.08, false);

            for (int i = 0; i < 8; i++)
            {
                SRParams actual = MACalculator.Calculate(notes, columns, 4, 0.08, false);
                Assert.That(actual.SR, Is.EqualTo(expected.SR).Within(1e-12));
            }
        }

        [Test]
        public void TestStackedTapAndHoldMatchesPrefixAndRepeatedCalls()
        {
            var prefix = new MACalculator.PrefixState(4);
            var source = new List<(int column, int head, int tail)>();

            // Build >16 notes (triggers introsort partitioning in List.Sort) including a stacked tap + hold at the same (head, column).
            for (int i = 0; i < 24; i++)
            {
                int head = 1000 + i * 90;
                int col = i % 4;
                int tail = i % 5 == 0 ? head + 220 : -1;
                source.Add((col, head, tail));
                prefix.Append(new SunnyNote(col, head, tail));

                if (i == 8)
                {
                    // Stacked hold + tap on column 0 at the exact same head timestamp.
                    source.Add((0, head, head + 260));
                    prefix.Append(new SunnyNote(0, head, head + 260));
                    source.Add((0, head, -1));
                    prefix.Append(new SunnyNote(0, head, -1));
                }
            }

            var notes = source.Select(n => new SunnyNote(n.column, n.head, n.tail)).ToList();
            var columns = Enumerable.Range(0, 4).Select(k => notes.Where(n => n.Column == k).ToList()).ToList();

            SRParams first = MACalculator.Calculate(notes, columns, 4, 0.08, false);
            SRParams second = MACalculator.Calculate(notes, columns, 4, 0.08, false);
            SRParams incremental = prefix.Calculate(0.08, false, true);

            Assert.That(second.SR, Is.EqualTo(first.SR).Within(1e-12));
            Assert.That(incremental.SR, Is.EqualTo(first.SR).Within(1e-10));
            Assert.That(incremental.Spikiness, Is.EqualTo(first.Spikiness).Within(1e-9));
            Assert.That(incremental.Switches, Is.EqualTo(first.Switches).Within(1e-9));
        }
    }
}
