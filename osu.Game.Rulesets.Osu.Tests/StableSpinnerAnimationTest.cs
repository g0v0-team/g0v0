// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Rulesets.Osu.Skinning.Legacy;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class StableSpinnerAnimationTest
    {
        [TestCase(0f, 1, 0)]
        [TestCase(0.5f, 6, 5)]
        [TestCase(0.55f, 6, 5)]
        [TestCase(0.95f, 10, 9)]
        [TestCase(1f, 10, 10)]
        public void TestSpinnerNoBlink(float progress, int stable, int original)
        {
            Assert.That(LegacyOldStyleSpinner.GetBarCount(progress, false, true), Is.EqualTo(stable));
            Assert.That(LegacyOldStyleSpinner.GetBarCount(progress, false, false), Is.EqualTo(original));
        }

        [TestCase(500, true, 500, 400, 240)]
        [TestCase(700, true, 700, 300, 240)]
        [TestCase(900, true, 900, 100, 100)]
        [TestCase(1000, true, 1000, 0, 0)]
        [TestCase(900, false, 600, 400, 240)]
        public void TestClearTiming(double reached, bool stable, double start, double fade, double shrink)
        {
            Assert.That(LegacySpinner.GetClearTiming(reached, 1000, stable), Is.EqualTo((start, fade, shrink)));
        }
    }
}
