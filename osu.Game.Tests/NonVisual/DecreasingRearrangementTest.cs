// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Rulesets.Difficulty.Utils;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class DecreasingRearrangementTest
    {
        [Test]
        public void TestConstantPiecesMatchWeightedPercentiles()
        {
            var random = new Random(1);

            for (int run = 0; run < 50; run++)
            {
                int count = random.Next(1, 200);
                double[] levels = Enumerable.Range(0, count).Select(_ => random.Next(0, 4) == 0 ? 0 : random.NextDouble() * 10).ToArray();
                double[] measures = Enumerable.Range(0, count).Select(_ => random.NextDouble() * 50).ToArray();

                var curve = new DecreasingRearrangement();
                for (int i = 0; i < count; i++)
                    curve.AddConstant(levels[i], measures[i]);

                // The first value, sorted upwards, at which the running share of the measure reaches the fraction.
                var sorted = levels.Zip(measures).OrderBy(p => p.First).ToArray();
                double total = measures.Sum();

                foreach (double fraction in new[] { 0.1, 0.5, 0.815, 0.835, 0.925, 0.945 })
                {
                    double running = 0;
                    double expected = sorted[^1].First;

                    foreach (var (level, measure) in sorted)
                    {
                        running += measure;

                        if (running / total >= fraction)
                        {
                            expected = level;
                            break;
                        }
                    }

                    Assert.That(curve.Percentile(fraction), Is.EqualTo(expected).Within(1e-12), $"run {run}, fraction {fraction}");
                }

                double expectedMean = Math.Pow(levels.Zip(measures).Sum(p => Math.Pow(p.First, 5) * p.Second) / total, 0.2);
                Assert.That(curve.PowerMean(5), Is.EqualTo(expectedMean).Within(1e-9 * expectedMean));
            }
        }

        [Test]
        public void TestOrderDoesNotMatter()
        {
            var random = new Random(2);
            var pieces = Enumerable.Range(0, 100).Select(_ => (level: random.NextDouble() * 5, measure: random.NextDouble() * 10, kappa: random.Next(0, 2) * 200.0)).ToArray();

            var forwards = build(pieces);
            var backwards = build(pieces.Reverse().ToArray());

            for (double tau = 0; tau < forwards.TotalMeasure; tau += 7)
                Assert.That(backwards.ValueAt(tau), Is.EqualTo(forwards.ValueAt(tau)).Within(1e-9));

            static DecreasingRearrangement build((double level, double measure, double kappa)[] pieces)
            {
                var curve = new DecreasingRearrangement();

                foreach (var (level, measure, kappa) in pieces)
                {
                    if (kappa == 0)
                        curve.AddConstant(level, measure);
                    else
                        curve.AddDecaying(level, measure, kappa);
                }

                return curve;
            }
        }

        [Test]
        public void TestDecayingPiece()
        {
            var curve = new DecreasingRearrangement();
            curve.AddDecaying(4, 300, 100);

            for (double tau = 0; tau < 300; tau += 10)
                Assert.That(curve.ValueAt(tau), Is.EqualTo(4 * Math.Exp(-tau / 100)).Within(1e-9));

            Assert.That(curve.ValueAt(300), Is.Zero);
            Assert.That(curve.Integrate(x => x), Is.EqualTo(4 * 100 * (1 - Math.Exp(-3))).Within(1e-6));
        }

        [Test]
        public void TestDecayingPieceAboveConstant()
        {
            var curve = new DecreasingRearrangement();
            curve.AddConstant(2, 50);
            curve.AddDecaying(4, 300, 100);

            // The decaying piece spends 100 ln 2 above 2, then the constant piece adds its 50.
            double above = 100 * Math.Log(2);
            Assert.That(curve.ValueAt(above - 1), Is.EqualTo(4 * Math.Exp(-(above - 1) / 100)).Within(1e-9));
            Assert.That(curve.ValueAt(above + 25), Is.EqualTo(2));
            Assert.That(curve.ValueAt(above + 51), Is.EqualTo(2 * Math.Exp(-1 / 100.0)).Within(1e-9));
        }

        [Test]
        public void TestZeroLevelCountsTowardsMeasure()
        {
            var curve = new DecreasingRearrangement();
            curve.AddConstant(0, 90);
            curve.AddConstant(3, 10);

            Assert.That(curve.TotalMeasure, Is.EqualTo(100));
            Assert.That(curve.Percentile(0.85), Is.Zero);
            Assert.That(curve.Percentile(0.95), Is.EqualTo(3));
            Assert.That(curve.Mean(x => x), Is.EqualTo(0.3).Within(1e-12));
        }
    }
}
