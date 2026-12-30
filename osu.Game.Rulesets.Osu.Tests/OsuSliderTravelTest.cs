// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuSliderTravelTest
    {
        private static readonly Vector2 centre = new Vector2(256, 192);
        private static readonly BeatmapDifficulty difficulty = new BeatmapDifficulty { CircleSize = 3.8f, SliderMultiplier = 2 };

        [TestCase(8, 1)]
        [TestCase(36, 2)]
        [TestCase(50, 1)]
        [TestCase(50, 2)]
        public void TestOffscreenTravelAndFollowingJump(double duration, double rate)
        {
            var slider = createSlider(2000, duration);
            var next = new HitCircle { StartTime = duration + 5, Position = centre };
            next.ApplyDefaults(new ControlPointInfo(), difficulty);
            var objects = new List<DifficultyHitObject>();
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), rate, objects, 0, next);
            objects.Add(current);
            var jump = new OsuDifficultyHitObject(next, slider, rate, objects, 1);

            Assert.That(slider.EndPosition.X, Is.GreaterThan(2000));
            Assert.That(slider.NestedHitObjects, Has.Count.EqualTo(2));
            Assert.That(current.TravelTime, Is.GreaterThanOrEqualTo(OsuDifficultyHitObject.MIN_DELTA_TIME));
            Assert.That(current.TravelDistance, Is.LessThanOrEqualTo(4.8 * current.LazyTravelTime / rate + 0.001));
            Assert.That(jump.LazyJumpDistance, Is.LessThanOrEqualTo(current.LazyTravelDistance + 0.001));

            if (duration <= -SliderEventGenerator.TAIL_LENIENCY)
            {
                Assert.That(current.TravelDistance, Is.Zero);
                Assert.That(current.EndPosition, Is.EqualTo(centre));
                Assert.That(jump.LazyJumpDistance, Is.Zero);
            }
            else
                Assert.That(current.TravelDistance, Is.Positive);
        }

        [Test]
        public void TestJumpIsContinuousAtSliderVelocityLimit()
        {
            double jumpAfter(int length)
            {
                var slider = createSlider(length, 1000 / 3.0);
                var next = new HitCircle { StartTime = 100, Position = centre };
                next.ApplyDefaults(new ControlPointInfo(), difficulty);
                var objects = new List<DifficultyHitObject>();
                objects.Add(new OsuDifficultyHitObject(slider, new HitCircle(), 1, objects, 0, next));
                return new OsuDifficultyHitObject(next, slider, 1, objects, 1).MinimumJumpDistance;
            }

            // A one-pixel change used to snap the raw endpoint to the lazy cursor.
            Assert.That(jumpAfter(384), Is.EqualTo(jumpAfter(383)).Within(3));
        }

        [Test]
        public void TestFastRepeatStillRequiresTracking()
        {
            var slider = createSlider(2000, 12, 1);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(slider.Duration, Is.LessThan(-SliderEventGenerator.TAIL_LENIENCY));
            Assert.That(current.TravelDistance, Is.Positive);
            Assert.That(current.TravelDistance, Is.LessThanOrEqualTo(4.8 * current.LazyTravelTime + 0.001));
        }

        [Test]
        public void TestShortInBoundsSliderPreservesMidpoint()
        {
            // Classic slider judgement checks the tail no earlier than halfway, as stable does.
            var slider = createSlider(209, 530, classic: true);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(slider.Duration, Is.InRange(55, 56));
            Assert.That(current.LazyTravelTime, Is.EqualTo(slider.Duration / 2).Within(0.001));
            Assert.That(current.TravelDistance, Is.EqualTo(104.5 * OsuDifficultyHitObject.NORMALISED_RADIUS / slider.Radius - 90).Within(0.001));
        }

        [Test]
        public void TestShortSliderTrackedToLazerTail()
        {
            // Lazer judges the tail from the first tracked frame after its leniency point.
            var slider = createSlider(209, 530);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(current.LazyTravelTime, Is.EqualTo(slider.Duration + SliderEventGenerator.TAIL_LENIENCY).Within(0.001));
            Assert.That(current.TravelDistance, Is.LessThan(104.5 * OsuDifficultyHitObject.NORMALISED_RADIUS / slider.Radius - 90));
            Assert.That(current.RelaxSliderStationary, Is.True);
        }

        [TestCase(80, 0, 0, false)]
        [TestCase(80, 150, 0, true)]
        [TestCase(80, 0, 150, true)]
        [TestCase(180, 0, 0, true)]
        public void TestRepeatedSliderBetweenHeads(int length, int jumpIn, int jumpOut, bool requiresTravel)
        {
            var slider = createSlider(length, 500, 4);
            var previous = new HitCircle { Position = centre - new Vector2(jumpIn, 0), StartTime = -100 };
            var next = new HitCircle { Position = centre + new Vector2(jumpOut, 0), StartTime = slider.EndTime + 100 };
            previous.ApplyDefaults(new ControlPointInfo(), difficulty);
            next.ApplyDefaults(new ControlPointInfo(), difficulty);
            var current = new OsuDifficultyHitObject(slider, previous, 1, new List<DifficultyHitObject>(), 0, next);

            Assert.That(current.TravelDistance > 0, Is.EqualTo(requiresTravel));
        }

        // 6 px/ms with classic judgement: the tail is judged halfway, 120 px out, within one radius plus the follow area.
        [TestCase(240, 1000 / 3.0, true, true)]
        // The same speed judged 200 px out has to be followed.
        [TestCase(400, 1000 / 3.0, true, false)]
        // Without classic judgement the tail is judged 36 ms before its end, still 184 px out.
        [TestCase(400, 1000 / 3.0, false, false)]
        // A slow slider is judged near its end.
        [TestCase(220, 4000, false, false)]
        public void TestRelaxStationarySlider(int length, double beatLength, bool classic, bool stationary)
        {
            var slider = createSlider(length, beatLength, classic: classic);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(current.TravelDistance, Is.Positive);
            Assert.That(current.RelaxSliderStationary, Is.EqualTo(stationary));
            Assert.That(current.RelaxFollowsSlider, Is.Not.EqualTo(stationary));
            Assert.That(current.RelaxTravelDistance, stationary ? Is.Zero : Is.EqualTo(current.TravelDistance));
        }

        [Test]
        public void TestRelaxStationaryFoldedSlider()
        {
            // The path is longer than a radius plus the follow area, but folds back within reach.
            // A tick at the far end makes the lazy cursor travel towards it.
            var slider = createSlider(0, 1000, path: new[] { Vector2.Zero, new Vector2(110, 0), Vector2.Zero, new Vector2(0, 30) }, velocity: 0.55, ticks: true);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(slider.Distance, Is.GreaterThan(slider.Radius * 3.4));
            Assert.That(slider.NestedHitObjects, Has.Some.TypeOf<SliderTick>());
            Assert.That(current.TravelDistance, Is.Positive);
            Assert.That(current.RelaxSliderStationary, Is.True);
        }

        [Test]
        public void TestRepeatingSliderMovementDoesNotMissTurnaround()
        {
            double movementAt(double velocity)
            {
                var slider = createSlider(150, 1000 / 3.0, repeats: 1, velocity: velocity);
                var next = new HitCircle { StartTime = 100, Position = centre };
                next.ApplyDefaults(new ControlPointInfo(), difficulty);
                var objects = new List<DifficultyHitObject>();
                var current = new OsuDifficultyHitObject(slider, new HitCircle { Position = centre }, 1, objects, 0, next);
                objects.Add(current);
                Assert.That(current.RelaxTravelDistance, Is.Positive);
                return new OsuDifficultyHitObject(next, slider, 1, objects, 1).RelaxMovementFactor();
            }

            // Once the first span finishes before the next object and LazyTravelTime stays >= 75 ms,
            // every velocity covers the exact same [0, 150] path and must require the same movement.
            double reference = movementAt(2.5);
            Assert.That(reference, Is.Positive);
            Assert.That(movementAt(3.0), Is.EqualTo(reference).Within(1e-6));
            Assert.That(movementAt(3.5), Is.EqualTo(reference).Within(1e-6));
            Assert.That(movementAt(4.0), Is.EqualTo(reference).Within(1e-6));
            Assert.That(movementAt(4.5), Is.EqualTo(reference).Within(1e-6));
        }

        [TestCase(3.8f)]
        [TestCase(9.0f)]
        public void TestSliderMovementEarlyExitMatchesThreshold(float circleSize)
        {
            var localDifficulty = new BeatmapDifficulty { CircleSize = circleSize, SliderMultiplier = 2 };

            Slider makeSlider(double length)
            {
                var points = new ControlPointInfo();
                points.Add(0, new TimingControlPoint { BeatLength = 1000 });
                var slider = new Slider
                {
                    Position = centre,
                    Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2((float)length, 0) }),
                    SliderVelocityMultiplier = 1,
                    GenerateTicks = false,
                    // Keep LazyTravelTime >= SpanDuration so TAIL_LENIENCY does not cut the first span short.
                    RepeatCount = 1,
                };
                slider.ApplyDefaults(points, localDifficulty);
                return slider;
            }

            double requiredTrackingAt(double length)
            {
                var slider = makeSlider(length);
                var previous = new HitCircle { Position = centre, StartTime = -100 };
                previous.ApplyDefaults(new ControlPointInfo(), localDifficulty);
                var current = new OsuDifficultyHitObject(slider, previous, 1, new List<DifficultyHitObject>(), 0);

                // TravelTime >= 3 * MIN_DELTA_TIME keeps ordinary == 1.
                Assert.That(current.TravelTime, Is.GreaterThanOrEqualTo(3 * OsuDifficultyHitObject.MIN_DELTA_TIME));
                Assert.That(current.TravelDistance, Is.Positive);
                return current.RelaxTravelDistance / current.TravelDistance;
            }

            double radius = makeSlider(100).Radius;
            double follow = radius * (OsuDifficultyHitObject.NORMALISED_RADIUS * 2.4f) / OsuDifficultyHitObject.NORMALISED_RADIUS;
            double boundary = 2 * radius + follow;

            double belowBoundary = requiredTrackingAt(boundary - 0.01);
            double atBoundary = requiredTrackingAt(boundary);
            double insideTolerance = requiredTrackingAt(boundary + 0.04);
            double pastTolerance = requiredTrackingAt(boundary + 0.051);

            Assert.That(belowBoundary, Is.LessThan(1));
            Assert.That(atBoundary, Is.LessThan(1));
            Assert.That(insideTolerance, Is.LessThan(1));
            Assert.That(atBoundary, Is.GreaterThanOrEqualTo(belowBoundary));
            Assert.That(insideTolerance, Is.GreaterThanOrEqualTo(atBoundary));
            Assert.That(pastTolerance, Is.EqualTo(1));
        }

        [Test]
        public void TestMappedTrackingDurationUsesBothEndpoints()
        {
            var slider = createSlider(2000, 333.3333333333333);
            double playTime(double t) => 500 * Math.Log(1 + t / 500);
            var next = new HitCircle { StartTime = slider.EndTime + 200, Position = centre };
            next.ApplyDefaults(new ControlPointInfo(), difficulty);
            var objects = new List<DifficultyHitObject>();
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, playTime, objects, 0, next);
            objects.Add(current);
            double expected = playTime(slider.StartTime + current.LazyTravelTime) - playTime(slider.StartTime);
            Assert.That(current.TrackingDuration, Is.EqualTo(expected).Within(1e-9));
            Assert.That(current.TravelTime, Is.EqualTo(Math.Max(expected, OsuDifficultyHitObject.MIN_DELTA_TIME)).Within(1e-9));
            Assert.That(current.TravelDistance, Is.LessThanOrEqualTo(4.8 * expected + 1e-6));
            Assert.That(current.TrackingDuration, Is.LessThan(current.LazyTravelTime));
            var following = new OsuDifficultyHitObject(next, slider, 2, playTime, objects, 1, null);
            Assert.That(following.MinimumJumpTime, Is.EqualTo(Math.Max(following.AdjustedDeltaTime - current.TravelTime, OsuDifficultyHitObject.MIN_DELTA_TIME)).Within(1e-9));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestExactPathVerticesPreventSamplingAliasing(bool excursion)
        {
            var path = new List<Vector2> { Vector2.Zero };
            for (int i = 0; i < 8000; i++)
            {
                if (i == 10 && excursion)
                {
                    path.Add(new Vector2(260, 0));
                    path.Add(Vector2.Zero);
                }
                path.Add(new Vector2(20, 0));
                path.Add(Vector2.Zero);
            }

            var slider = createSlider(0, 333.3333333333333, path: path.ToArray());
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);
            Assert.That(current.RelaxSliderStationary, Is.EqualTo(!excursion));
        }

        private static Slider createSlider(int length, double beatLength, int repeats = 0, Vector2[]? path = null, double velocity = 10, bool ticks = false, bool classic = false)
        {
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = beatLength });
            var slider = new Slider
            {
                Position = centre,
                Path = new SliderPath(PathType.LINEAR, path ?? new[] { Vector2.Zero, new Vector2(length, 0) }),
                SliderVelocityMultiplier = velocity,
                GenerateTicks = ticks,
                RepeatCount = repeats,
                ClassicSliderJudgement = classic,
            };
            slider.ApplyDefaults(points, difficulty);
            return slider;
        }
    }
}
