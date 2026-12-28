// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Replays;
using osu.Game.Rulesets.Replays;
using osu.Game.Tests.Visual;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    [HeadlessTest]
    public partial class TestSceneAutoGeneration : OsuTestScene
    {
        [TestCase(866, false)]
        [TestCase(1667, false)]
        [TestCase(3115, false)]
        [TestCase(866, true)]
        [TestCase(1667, true)]
        [TestCase(3115, true)]
        public void TestLegacySpinnerAutoplaySharedInitialisation(double duration, bool doubleTime)
        {
            var scoreV1Frames = generateSpinnerFrames(duration, doubleTime, 1);
            var scoreV2Frames = generateSpinnerFrames(duration, doubleTime, 2);

            Assert.That(scoreV2Frames.Select(f => (f.Time, f.Position)), Is.EqualTo(scoreV1Frames.Select(f => (f.Time, f.Position))));
            Assert.That(scoreV2Frames.Select(f => f.Actions), Is.EqualTo(scoreV1Frames.Select(f => f.Actions)));
            // The first intermediate frame snaps to the fixed spin radius without changing angle.
            Assert.That(spinnerAngle(scoreV2Frames[1]), Is.EqualTo(spinnerAngle(scoreV2Frames[0])).Within(0.000001));
            Assert.That(scoreV2Frames[2].Position, Is.Not.EqualTo(scoreV2Frames[1].Position));

            // Ordinary lazer autoplay still starts rotating on its first intermediate frame.
            var nonLegacyFrames = generateSpinnerFrames(duration, doubleTime, 0);
            Assert.That(spinnerAngle(nonLegacyFrames[1]), Is.Not.EqualTo(spinnerAngle(nonLegacyFrames[0])).Within(0.000001));
        }

        [TestCase(866, 1)]
        [TestCase(1667, 1)]
        [TestCase(3115, 1)]
        [TestCase(6000, 1)]
        [TestCase(866, 1.5)]
        [TestCase(1667, 1.5)]
        [TestCase(3115, 1.5)]
        [TestCase(6000, 1.5)]
        public void TestLegacySpinnerAutoplayAcceleration(double duration, double rate)
        {
            var frames = generateSpinnerFrames(duration, rate == 1.5, 2);
            const double frame_duration = 1000.0 / 60;
            double acceleration = 0.00008 + Math.Max(0, (5000 - (int)duration) / 1000.0 / 2000);
            double velocity = 0;
            double expectedRotation = 0;
            double actualRotation = 0;
            double previousTime = 2000;

            for (int i = 1; i < frames.Length; i++)
            {
                double time = i == frames.Length - 1 ? 2000 + duration : 2000 + i * frame_duration * rate;

                if (i > 1)
                {
                    double elapsed = (time - previousTime) / rate;
                    velocity = Math.Min(0.05, velocity + acceleration * elapsed);
                    expectedRotation += velocity * elapsed;
                }

                double delta = spinnerAngle(frames[i]) - spinnerAngle(frames[i - 1]);
                actualRotation += Math.Abs(Math.Atan2(Math.Sin(delta), Math.Cos(delta)));
                Assert.That(actualRotation, Is.EqualTo(expectedRotation).Within(0.001), $"Frame {i}");
                previousTime = time;
            }

            Assert.That(velocity, Is.EqualTo(0.05));
            Assert.That(actualRotation, Is.LessThan(duration * 0.05 / rate));
        }

        private static double spinnerAngle(OsuReplayFrame frame) => Math.Atan2(frame.Position.Y - 192, frame.Position.X - 256);

        private static OsuReplayFrame[] generateSpinnerFrames(double duration, bool doubleTime, int scoringVersion)
        {
            var beatmap = new OsuBeatmap();
            var spinner = new Spinner { StartTime = 2000, Duration = duration };
            Mod[] mods = doubleTime ? new Mod[] { new OsuModDoubleTime() } : [];

            switch (scoringVersion)
            {
                case 1:
                    spinner.ApplyLegacyScoreV1(beatmap.ControlPointInfo, beatmap.Difficulty);
                    break;

                case 2:
                    spinner.ApplyLegacyScoreV2(beatmap.ControlPointInfo, beatmap.Difficulty);
                    break;

                default:
                    spinner.ApplyDefaults(beatmap.ControlPointInfo, beatmap.Difficulty);
                    break;
            }

            beatmap.HitObjects.Add(spinner);
            var generated = new OsuAutoGenerator(beatmap, mods).Generate();
            return generated.Frames.OfType<OsuReplayFrame>()
                            .Where(f => f.Time >= spinner.StartTime && f.Time <= spinner.EndTime)
                            .ToArray();
        }

        [TestCase(CursorDanceMover.Spline)]
        [TestCase(CursorDanceMover.Bezier)]
        [TestCase(CursorDanceMover.HalfCircle)]
        [TestCase(CursorDanceMover.Linear)]
        [TestCase(CursorDanceMover.Axis)]
        public void TestCursorDanceMover(CursorDanceMover mover)
        {
            var beatmap = createCursorDanceBeatmap();
            var replay = new OsuAutoGenerator(beatmap, [], new CursorDanceConfig(true, mover, CursorDanceSpinnerMover.Circle, 100)).Generate();
            var frames = replay.Frames.OfType<OsuReplayFrame>().OrderBy(f => f.Time).ToList();

            Assert.That(frames, Is.Not.Empty);

            foreach (var frame in frames)
            {
                Assert.That(float.IsFinite(frame.Position.X) && float.IsFinite(frame.Position.Y), Is.True);
                Assert.That(frame.Position.X, Is.InRange(0, UI.OsuPlayfield.BASE_SIZE.X));
                Assert.That(frame.Position.Y, Is.InRange(0, UI.OsuPlayfield.BASE_SIZE.Y));
            }

            foreach (var hitCircle in beatmap.HitObjects.OfType<HitCircle>())
            {
                var clickFrame = frames.Last(f => f.Time == hitCircle.StartTime && f.Actions.Any());
                Assert.That(Vector2.Distance(clickFrame.Position, hitCircle.StackedPosition), Is.LessThanOrEqualTo((float)hitCircle.Radius), $"{mover} at circle {hitCircle.StartTime}");
            }

            var slider = beatmap.HitObjects.OfType<Slider>().Single();
            var sliderFrame = frames.Last(f => f.Time == slider.StartTime && f.Actions.Any());
            Assert.That(Vector2.Distance(sliderFrame.Position, slider.StackedPosition), Is.LessThanOrEqualTo((float)slider.Radius));

            double sampleTime = slider.StartTime + slider.Duration * 0.5;
            var sliderSample = frames.OrderBy(f => Math.Abs(f.Time - sampleTime)).First();
            double progress = Math.Clamp((sliderSample.Time - slider.StartTime) / slider.Duration, 0, 1);
            Assert.That(Vector2.Distance(sliderSample.Position, slider.StackedPositionAt(progress)), Is.LessThanOrEqualTo((float)slider.Radius), $"{mover} on slider");
        }

        [TestCase(CursorDanceSpinnerMover.Circle)]
        [TestCase(CursorDanceSpinnerMover.Heart)]
        public void TestCursorDanceSpinner(CursorDanceSpinnerMover spinnerMover)
        {
            var beatmap = createCursorDanceBeatmap();
            var replay = new OsuAutoGenerator(beatmap, [], new CursorDanceConfig(true, CursorDanceMover.Spline, spinnerMover, 100)).Generate();
            var frames = replay.Frames.OfType<OsuReplayFrame>().ToList();
            var spinner = beatmap.HitObjects.OfType<Spinner>().Single();
            var spinnerFrames = frames.Where(f => f.Time >= spinner.StartTime && f.Time <= spinner.EndTime).ToList();

            Assert.That(spinnerFrames, Is.Not.Empty);
            Assert.That(spinnerFrames.All(f => float.IsFinite(f.Position.X) && float.IsFinite(f.Position.Y)), Is.True);
            Assert.That(spinnerFrames.Select(f => f.Position).Distinct().Count(), Is.GreaterThan(2));
        }

        [Test]
        public void TestDisabledCursorDanceUnchanged()
        {
            var beatmap = createCursorDanceBeatmap();
            var withDisabled = new OsuAutoGenerator(beatmap, [], CursorDanceConfig.Default).Generate().Frames.OfType<OsuReplayFrame>()
                                                                                           .Select(f => (f.Time, f.Position, string.Join(",", f.Actions))).ToList();
            var without = new OsuAutoGenerator(beatmap, []).Generate().Frames.OfType<OsuReplayFrame>()
                                                           .Select(f => (f.Time, f.Position, string.Join(",", f.Actions))).ToList();

            Assert.That(withDisabled, Is.EqualTo(without));
        }

        private static OsuBeatmap createCursorDanceBeatmap()
        {
            var beatmap = new OsuBeatmap();
            beatmap.ControlPointInfo.Add(0, new osu.Game.Beatmaps.ControlPoints.TimingControlPoint { BeatLength = 500 });

            beatmap.HitObjects.Add(new HitCircle { StartTime = 1000, Position = new Vector2(100, 100) });
            beatmap.HitObjects.Add(new HitCircle { StartTime = 1500, Position = new Vector2(400, 300) });
            beatmap.HitObjects.Add(new HitCircle { StartTime = 1800, Position = new Vector2(250, 220) });

            var slider = new Slider
            {
                StartTime = 2200,
                Position = new Vector2(350, 100),
                Path = new SliderPath(new[]
                {
                    new PathControlPoint(),
                    new PathControlPoint(new Vector2(100, 0))
                }),
            };
            slider.ApplyDefaults(beatmap.ControlPointInfo, beatmap.Difficulty);
            beatmap.HitObjects.Add(slider);

            beatmap.HitObjects.Add(new HitCircle { StartTime = 4500, Position = new Vector2(150, 250) });

            var spinner = new Spinner { StartTime = 5000, Duration = 1000, Position = new Vector2(256, 192) };
            spinner.ApplyDefaults(beatmap.ControlPointInfo, beatmap.Difficulty);
            beatmap.HitObjects.Add(spinner);

            beatmap.HitObjects.Add(new HitCircle { StartTime = 6500, Position = new Vector2(200, 150) });

            return beatmap;
        }

        [TestCase(-1, true)]
        [TestCase(0, false)]
        [TestCase(1, false)]
        public void TestAlternating(double offset, bool shouldAlternate)
        {
            const double first_object_time = 1000;
            double secondObjectTime = first_object_time + AutoGenerator.KEY_UP_DELAY + OsuAutoGenerator.MIN_FRAME_SEPARATION_FOR_ALTERNATING + offset;

            var beatmap = new OsuBeatmap();
            beatmap.HitObjects.Add(new HitCircle { StartTime = first_object_time });
            beatmap.HitObjects.Add(new HitCircle { StartTime = secondObjectTime });

            var generated = new OsuAutoGenerator(beatmap, []).Generate();
            var frames = generated.Frames.OfType<OsuReplayFrame>().ToList();

            Assert.That(frames.Exists(f => f.Time == first_object_time && f.Actions.SingleOrDefault() == OsuAction.LeftButton));
            Assert.That(frames.Exists(f => f.Time == first_object_time + AutoGenerator.KEY_UP_DELAY && !f.Actions.Any()));

            Assert.That(frames.Exists(f => f.Time == secondObjectTime && f.Actions.SingleOrDefault() == (shouldAlternate ? OsuAction.RightButton : OsuAction.LeftButton)));
            Assert.That(frames.Exists(f => f.Time == secondObjectTime + AutoGenerator.KEY_UP_DELAY && !f.Actions.Any()));
        }

        [TestCase(300)]
        [TestCase(600)]
        [TestCase(1200)]
        public void TestAlternatingSpecificBPM(double bpm)
        {
            const double first_object_time = 1000;
            double secondObjectTime = first_object_time + 60000 / bpm;

            var beatmap = new OsuBeatmap();
            beatmap.HitObjects.Add(new HitCircle { StartTime = first_object_time });
            beatmap.HitObjects.Add(new HitCircle { StartTime = secondObjectTime });

            var generated = new OsuAutoGenerator(beatmap, []).Generate();
            var frames = generated.Frames.OfType<OsuReplayFrame>().ToList();

            Assert.That(frames.Exists(f => f.Time == first_object_time && f.Actions.SingleOrDefault() == OsuAction.LeftButton));
            Assert.That(frames.Exists(f => f.Time == first_object_time + AutoGenerator.KEY_UP_DELAY && !f.Actions.Any()));

            Assert.That(frames.Exists(f => f.Time == secondObjectTime && f.Actions.SingleOrDefault() == OsuAction.RightButton));
            Assert.That(frames.Exists(f => f.Time == secondObjectTime + AutoGenerator.KEY_UP_DELAY && !f.Actions.Any()));
        }
    }
}
