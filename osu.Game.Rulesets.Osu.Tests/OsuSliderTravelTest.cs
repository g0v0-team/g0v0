// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
            var slider = createSlider(209, 530);
            var current = new OsuDifficultyHitObject(slider, new HitCircle(), 1, new List<DifficultyHitObject>(), 0);

            Assert.That(slider.Duration, Is.InRange(55, 56));
            Assert.That(current.LazyTravelTime, Is.EqualTo(slider.Duration / 2).Within(0.001));
            Assert.That(current.TravelDistance, Is.EqualTo(104.5 * OsuDifficultyHitObject.NORMALISED_RADIUS / slider.Radius - 90).Within(0.001));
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

        private static Slider createSlider(int length, double beatLength, int repeats = 0)
        {
            var points = new ControlPointInfo();
            points.Add(0, new TimingControlPoint { BeatLength = beatLength });
            var slider = new Slider
            {
                Position = centre,
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(length, 0) }),
                SliderVelocityMultiplier = 10,
                GenerateTicks = false,
                RepeatCount = repeats,
            };
            slider.ApplyDefaults(points, difficulty);
            return slider;
        }
    }
}
