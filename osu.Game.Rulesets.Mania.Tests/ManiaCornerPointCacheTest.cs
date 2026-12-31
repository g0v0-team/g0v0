// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets.Mania.Difficulty.Calculators;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaCornerPointCacheTest
    {
        [Test]
        public void TestGridInsertionAndExactOperands()
        {
            var cache = new CornerPointCache();
            double[] oldTimes = [0, 10, 30];
            double[][] oldInputs = [[1, 2, 3], [4, 5, 6]];
            double[][] oldOther = [[7, 8, 9]];
            cache.Capture(oldTimes, oldInputs, oldOther, [100, 200, 300]);

            double[][] inputs = [[1, 9, 2, 3], [4, 8, 5, 6]];
            double[][] other = [[7, 7, 8, 8]];
            int cursor = 0;

            Assert.That(cache.TryReuse(0, 0, inputs, other, ref cursor, out double a), Is.True);
            Assert.That(a, Is.EqualTo(100));
            Assert.That(cache.TryReuse(5, 1, inputs, other, ref cursor, out _), Is.False);
            Assert.That(cache.TryReuse(10, 2, inputs, other, ref cursor, out double b), Is.True);
            Assert.That(b, Is.EqualTo(200));
            Assert.That(cache.TryReuse(30, 3, inputs, other, ref cursor, out _), Is.False, "other operand changed");
        }

        [Test]
        public void TestBinary64DistinctionAndShape()
        {
            var cache = new CornerPointCache();
            cache.Capture([0, 1], [[0.0, 1.0]], null, [7, 8]);
            int cursor = 0;
            Assert.That(cache.TryReuse(0, 0, [[-0.0, 1.0]], null, ref cursor, out _), Is.False);
            Assert.That(cache.TryReuse(1, 1, [[0.0, Math.BitIncrement(1.0)]], null, ref cursor, out _), Is.False);
            cursor = 0;
            Assert.That(cache.TryReuse(0, 0, [[0.0, 1.0]], [], ref cursor, out _), Is.False);
            Assert.That(cache.TryReuse(0, 0, [[0.0, 1.0]], null, ref cursor, out double value), Is.True);
            Assert.That(value, Is.EqualTo(7));
        }

        [TestCase(421)]
        [TestCase(759)]
        public void TestSortedGridMergeMatchesIndependentLookup(int seed)
        {
            var random = new Random(seed);
            var cache = new CornerPointCache();
            double[] oldTimes = Enumerable.Range(0, 1000).Select(i => i * 3d).ToArray();
            double[][] oldInputs = [oldTimes.Select(t => t * 0.25).ToArray(), oldTimes.Select(t => t * 0.1).ToArray()];
            double[] oldResults = oldTimes.Select(t => Math.Sqrt(t)).ToArray();
            cache.Capture(oldTimes, oldInputs, null, oldResults);

            double[] times = oldTimes.Where(_ => random.Next(5) != 0)
                                     .Concat(Enumerable.Range(0, 200).Select(_ => (double)random.Next(4000)))
                                     .Distinct().Order().ToArray();
            double[][] inputs = [times.Select(t => t * 0.25).ToArray(), times.Select(t => t * 0.1).ToArray()];
            int cursor = 0;
            for (int i = 0; i < times.Length; i++)
            {
                if (random.Next(7) == 0)
                    inputs[0][i] = Math.BitIncrement(inputs[0][i]);

                int index = Array.BinarySearch(oldTimes, times[i]);
                bool expected = index >= 0
                                && BitConverter.DoubleToInt64Bits(oldInputs[0][index]) == BitConverter.DoubleToInt64Bits(inputs[0][i])
                                && BitConverter.DoubleToInt64Bits(oldInputs[1][index]) == BitConverter.DoubleToInt64Bits(inputs[1][i]);
                bool reused = cache.TryReuse(times[i], i, inputs, null, ref cursor, out double result);
                Assert.That(reused, Is.EqualTo(expected));
                if (reused)
                    Assert.That(BitConverter.DoubleToInt64Bits(result), Is.EqualTo(BitConverter.DoubleToInt64Bits(oldResults[index])));
            }
        }
    }
}
