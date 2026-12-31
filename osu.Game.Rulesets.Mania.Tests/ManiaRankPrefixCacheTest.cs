// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mania.Difficulty.Calculators;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaRankPrefixCacheTest
    {
        private static readonly double[] fractions = { 0.945, 0.935, 0.925, 0.915, 0.845, 0.835, 0.825, 0.815, 0 };

        [Test]
        public void TestExactRankBoundariesAndMassLimit()
        {
            var ledger = new ConstantRankLedger();
            Assert.That(ledger.TryAdd(5, 2.5), Is.True);
            Assert.That(ledger.TryAdd(1, 3), Is.True);
            Assert.That(ledger.TryAdd(0, 4), Is.True);
            Assert.That(ledger.ValueAt(Math.BitDecrement(2.5)), Is.EqualTo(5));
            Assert.That(ledger.ValueAt(2.5), Is.EqualTo(1));
            Assert.That(ledger.ValueAt(5.5), Is.Zero);
            Assert.That(ledger.TryAdd(1, 0.25), Is.False);
            Assert.That(ledger.TryAdd(double.NaN, 1), Is.False);
            Assert.That(ledger.TryAdd(1, -1), Is.False);
            Assert.That(ledger.TotalMeasure, Is.EqualTo(9.5));
            ledger.Verify();

            ledger = new ConstantRankLedger();
            double max = Math.Pow(2, 52);
            Assert.That(ledger.TryAdd(10, max - 0.5), Is.True);
            Assert.That(ledger.TryAdd(1, 0.5), Is.True);
            Assert.That(ledger.TryAdd(1, 0.5), Is.False);
            Assert.That(ledger.ValueAt(max - 0.5), Is.EqualTo(1));
            ledger.Verify();
        }

        [TestCase(42)]
        [TestCase(173)]
        public void TestRandomizedRankUpdates(int seed)
        {
            var random = new Random(seed);
            var ledger = new ConstantRankLedger();
            var rows = new (double Level, double Weight)[600];

            (double, double) next()
            {
                double d = random.Next(0, 120) / 17.0;
                return (random.Next(0, 4) == 0 ? Math.BitIncrement(d) : d, random.Next(0, 200) * 0.5);
            }

            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = next();
                Assert.That(ledger.TryAdd(rows[i].Level, rows[i].Weight), Is.True);
            }

            for (int prefix = 0; prefix < 300; prefix++)
            {
                for (int i = 0; i < 10; i++)
                {
                    int index = random.Next(rows.Length);
                    ledger.Remove(rows[index].Level, rows[index].Weight);
                    rows[index] = next();
                    Assert.That(ledger.TryAdd(rows[index].Level, rows[index].Weight), Is.True);
                }

                ledger.Verify();
                var reference = new DecreasingRearrangement();
                foreach (var row in rows)
                    reference.AddConstant(row.Level, row.Weight);
                Assert.That(ledger.TotalMeasure, Is.EqualTo(reference.TotalMeasure));
                foreach (double fraction in fractions)
                    Assert.That(ledger.Percentile(fraction), Is.EqualTo(reference.Percentile(fraction)));
            }
        }

        [Test]
        public void TestSparseGridChangesAndDenseFallback()
        {
            var random = new Random(902);
            var current = new SortedDictionary<int, (double Level, double Weight)>();
            for (int i = 0; i < 800; i++)
                current.Add(i * 4, (random.Next(0, 50) / 3.0, random.Next(0, 100) * 0.5));

            var cache = new RankPrefixCache();
            double[] values = new double[fractions.Length];

            bool query()
            {
                double[] times = current.Keys.Select(k => (double)k).ToArray();
                double[] levels = current.Values.Select(v => v.Level).ToArray();
                double[] weights = current.Values.Select(v => v.Weight).ToArray();
                bool result = cache.TryPercentiles(times, levels, weights, fractions, values);
                if (result)
                {
                    var curve = new DecreasingRearrangement();
                    for (int i = 0; i < times.Length; i++)
                        curve.AddConstant(levels[i], weights[i]);
                    double[] expected = new double[fractions.Length];
                    curve.PercentilesDescending(fractions, expected);
                    Assert.That(values, Is.EqualTo(expected));
                    Assert.That(cache.TotalMeasure, Is.EqualTo(curve.TotalMeasure));
                }
                return result;
            }

            Assert.That(query(), Is.False);
            Assert.That(query(), Is.True);
            for (int i = 0; i < 250; i++)
            {
                int key = current.Keys.ElementAt(random.Next(current.Count));
                current[key] = (random.Next(0, 50), random.Next(0, 100) * 0.5);
                current.Remove(current.Keys.ElementAt(random.Next(current.Count)));
                current[random.Next(0, 8000)] = (random.Next(0, 50), random.Next(0, 100) * 0.5);
                Assert.That(query(), Is.True);
            }

            foreach (int key in current.Keys.ToArray())
                current[key] = (current[key].Level + 1000, 1);
            Assert.That(query(), Is.False, "dense edits must fall back");
            Assert.That(query(), Is.True, "rebuild after dense fallback");

            int invalid = current.Keys.First();
            current[invalid] = (1, 0.25);
            Assert.That(query(), Is.False, "unsupported mass");
            current[invalid] = (1, 1);
            Assert.That(query(), Is.False, "clear invalid snapshot");
            Assert.That(query(), Is.True, "rebuild valid snapshot");
            current[invalid] = (double.NaN, 1);
            Assert.That(query(), Is.False, "unsupported level");
        }
    }
}
