// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RhythmEstimatorTest
    {
        [Test]
        public void TestScoresBeforeUpdating()
        {
            var estimator = new RhythmEstimator();
            Assert.That(estimator.Process(100, 100, 25), Is.Zero);
            Assert.That(estimator.Process(225, 125, 25), Is.EqualTo(1 - Math.Exp(-1)).Within(1e-5));
        }

        [TestCase(0.75)]
        [TestCase(1.0)]
        [TestCase(1.5)]
        public void TestPlayTimeAndWindowRadius(double rate)
        {
            var fromObject = new RhythmEstimator();
            var fromTiming = new RhythmEstimator();
            var objects = new List<DifficultyHitObject>();
            var controls = new ControlPointInfo();
            var difficulty = new BeatmapDifficulty();
            var previous = new HitObject();

            foreach (double time in new double[] { 150, 330, 480, 660, 790, 1020, 1940, 2120 })
            {
                var hit = new HitObject { StartTime = time };
                hit.ApplyDefaults(controls, difficulty);
                var current = new DifficultyHitObject(hit, previous, rate, objects, objects.Count);
                objects.Add(current);
                double expected = fromTiming.Process(time / rate, (time - previous.StartTime) / rate, hit.HitWindows.WindowFor(HitResult.Great) / rate);
                Assert.That(fromObject.Process(current), Is.EqualTo(expected).Within(1e-5));
                previous = hit;
            }
        }

        [Test]
        public void TestAlternatingIntervals()
        {
            var estimator = new RhythmEstimator();
            double time = 0;
            double value = 0;

            for (int i = 0; i < 64; i++)
            {
                double gap = i % 2 == 0 ? 167 : 500;
                time += gap;
                value = estimator.Process(time, gap, 35);
            }

            Assert.That(value, Is.LessThan(0.01));
        }

        [TestCase(0)]
        [TestCase(20)]
        [TestCase(800)]
        [TestCase(1000)]
        [TestCase(1200)]
        public void TestSmoothReset(double gap)
        {
            double score(double interval)
            {
                var estimator = new RhythmEstimator();
                for (int i = 1; i <= 32; i++)
                    estimator.Process(i * 125, 125, 35);

                return estimator.Process(4000 + interval, interval, 35);
            }

            Assert.That(score(gap + 1), Is.EqualTo(score(gap)).Within(0.01));
            Assert.That(score(gap - 1), Is.EqualTo(score(gap)).Within(0.01));
        }

        [Test]
        public void TestHistoryReuseAndTimeShift()
        {
            var estimator = new RhythmEstimator();
            var shifted = new RhythmEstimator();
            double time = 0;

            // Repeated partial resets exhaust the pool and force history merges.
            for (int i = 0; i < 512; i++)
            {
                double gap = 801 + i % 11;
                time += gap;
                double score = estimator.Process(time, gap, 35);
                Assert.That(score, Is.InRange(0d, 1d));
                Assert.That(shifted.Process(time + 3600000, gap, 35), Is.EqualTo(score).Within(1e-5));
            }

            estimator.Reset();
            var fresh = new RhythmEstimator();

            for (int i = 0; i < 64; i++)
            {
                double gap = i % 3 == 0 ? 810 : 123;
                time += gap;
                Assert.That(estimator.Process(time, gap, 35), Is.EqualTo(fresh.Process(time, gap, 35)));
            }
        }

        [TestCase(double.NaN, 100, 35)]
        [TestCase(200, double.PositiveInfinity, 35)]
        [TestCase(200, 100, double.NaN)]
        [TestCase(200, 0, 35)]
        [TestCase(200, -1, 35)]
        [TestCase(2000, 1900, 35)]
        public void TestInvalidInputAndBreaks(double time, double gap, double radius)
        {
            var estimator = new RhythmEstimator();
            estimator.Process(100, 100, 35);
            Assert.That(estimator.Process(time, gap, radius), Is.Zero);
            Assert.That(estimator.Process(2200, 200, 35), Is.Zero);
        }
    }
}
