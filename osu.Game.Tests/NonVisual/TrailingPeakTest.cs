// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class TrailingPeakTest
    {
        [Test]
        public void TestEmptyAndSimultaneousObjects()
        {
            Assert.That(TrailingPeak.Curve(Array.Empty<double>(), Array.Empty<double>(), 0.4, 400).WeightedSum(400, _ => 1), Is.Zero);
            Assert.That(TrailingPeak.Curve(new double[] { 5, 5 }, new double[] { 7, 3 }, 0.4, 400).WeightedSum(400, _ => 1), Is.EqualTo(7));
        }

        [Test]
        public void TestNoCarryAcrossSilentGap()
        {
            double value = TrailingPeak.Curve(new double[] { 0, 2000 }, new double[] { 3, 7 }, 0, 400).WeightedSum(400, rank => Math.Pow(0.9, rank));
            Assert.That(value, Is.EqualTo(7 + 0.9 * 3).Within(1e-10));
        }

        [Test]
        public void TestPartialRank()
        {
            var curve = new DecreasingRearrangement();
            curve.AddConstant(4, 200);
            curve.AddConstant(8, 300);
            Assert.That(curve.WeightedSum(400, rank => Math.Pow(0.9, rank)), Is.EqualTo(0.75 * 8 + 0.25 * 4 + 0.25 * 0.9 * 4).Within(1e-10));
        }

        [TestCase(0.2, 750, 0.94)]
        [TestCase(0.4, 400, 0.9)]
        [TestCase(0.15, 400, 0.9)]
        public void TestDecayBetweenHits(double decay, double window, double weight)
        {
            // A single impulse followed by silence holds its peak for one window, then decays for two.
            double actual = TrailingPeak.Curve(new[] { 0, 2 * window }, new double[] { 1, 0 }, decay, window).WeightedSum(window, rank => Math.Pow(weight, rank));
            double rate = -Math.Log(decay) * window / 1000;
            double factor = Math.Exp(-rate);
            double expected = 1 + weight * (1 - factor) / rate * (1 + weight * factor);
            Assert.That(actual, Is.EqualTo(expected).Within(1e-10));
        }
    }
}
