// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Rulesets.Osu.Skinning.Legacy;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class LegacyFollowCircleTimingTest
    {
        private static readonly int[] checkpoints = { 1500, 2000, 2464 };

        [TestCase(1200, 1400, 100, 1f)]
        [TestCase(1400, 1400, 100, 1f)]
        [TestCase(1470, 1470, 30, 0.3f)]
        [TestCase(1500, 1900, 100, 1f)]
        [TestCase(2454, 2454, 10, 0.1f)]
        public void TestBreakEndsAtNextCheckpoint(double releaseTime, double start, double duration, float alpha)
        {
            var fade = LegacyFollowCircle.GetReleaseAnimation(checkpoints, releaseTime);
            Assert.That(fade, Is.EqualTo((start, duration, alpha)));
        }

        [TestCase(2464)]
        [TestCase(2499)]
        public void TestReleaseAfterFinalCheckpointKeepsEndAnimation(double releaseTime)
        {
            Assert.That(LegacyFollowCircle.GetReleaseAnimation(checkpoints, releaseTime), Is.Null);
        }
    }
}
