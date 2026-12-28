// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osuTK;

namespace osu.Game.Rulesets.Osu.Replays.CursorDance
{
    /// <summary>
    /// Maps playback time to a cursor position for a full standard beatmap.
    /// Movement between hit objects is delegated to a selected dance mover; sliders and spinners are followed
    /// directly so that autoplay judgement remains accurate.
    /// </summary>
    public sealed class CursorDanceTrajectory
    {
        // Matches the angular velocity used by lazer's existing autoplay spinner generation (0.05 rad/ms, ~477 RPM).
        private const double spinner_radians_per_millisecond = 0.05;
        private const double initial_lead_in = 1500;
        private const float minimum_spinner_radius = 10;
        private const float maximum_spinner_radius = 200;

        private static readonly Vector2 spinner_center = OsuPlayfield.BASE_SIZE / 2;
        private static readonly Vector2 initial_cursor_position = new Vector2(OsuPlayfield.BASE_SIZE.X / 2, OsuPlayfield.BASE_SIZE.Y - 1);

        private readonly CursorDanceConfig config;
        private readonly Func<double, double, double> getRealTimeDelta;
        private readonly List<Segment> segments = new List<Segment>();

        public CursorDanceTrajectory(IReadOnlyList<OsuHitObject> hitObjects, CursorDanceConfig config, Func<double, double, double> getRealTimeDelta)
        {
            this.config = config;
            this.getRealTimeDelta = getRealTimeDelta;

            build(hitObjects);
        }

        public Vector2 PositionAt(double time)
        {
            if (segments.Count == 0)
                return initial_cursor_position;

            int low = 0;
            int high = segments.Count - 1;
            int index = 0;

            while (low <= high)
            {
                int mid = low + ((high - low) / 2);

                if (segments[mid].StartTime <= time)
                {
                    index = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return segments[index].PositionAt(time);
        }

        private void build(IReadOnlyList<OsuHitObject> hitObjects)
        {
            var objects = hitObjects.Where(o => !(o is Spinner spinner && getRequiredSpins(spinner) == 0)).ToList();

            if (objects.Count == 0)
                return;

            double cursorTime = objects[0].StartTime - initial_lead_in;
            Vector2 cursorPosition = initial_cursor_position;
            Vector2? previousObjectStartPosition = null;
            int moveIndex = 0;

            for (int i = 0; i < objects.Count; i++)
            {
                OsuHitObject current = objects[i];

                double spinnerStartAngle = current is Spinner ? getSpinnerStartAngle(cursorPosition) : 0;
                Vector2 startPosition = getObjectPositionAt(current, current.StartTime, spinnerStartAngle);

                if (current.StartTime > cursorTime)
                {
                    Vector2? nextPoint = i + 1 < objects.Count ? getApproximateStartPosition(objects[i + 1]) : null;
                    addMoveSegment(cursorTime, current.StartTime, cursorPosition, startPosition, moveIndex++, previousObjectStartPosition, nextPoint);
                }

                double endTime = Math.Max(current.StartTime, current.GetEndTime());
                double nextStartTime = i + 1 < objects.Count ? objects[i + 1].StartTime : double.PositiveInfinity;
                double holdEnd = Math.Max(current.StartTime, Math.Min(endTime, nextStartTime));

                if (holdEnd > current.StartTime)
                {
                    addHoldSegment(current.StartTime, holdEnd, t => getObjectPositionAt(current, t, spinnerStartAngle));
                    cursorPosition = getObjectPositionAt(current, holdEnd, spinnerStartAngle);
                    cursorTime = holdEnd;
                }
                else
                {
                    // A zero-length segment guarantees that circle hit positions are respected even during overlaps.
                    Vector2 pointPosition = startPosition;
                    addHoldSegment(current.StartTime, current.StartTime, _ => pointPosition);
                    cursorPosition = pointPosition;
                    cursorTime = current.StartTime;
                }

                previousObjectStartPosition = startPosition;
            }
        }

        private void addMoveSegment(double startTime, double endTime, Vector2 startPosition, Vector2 endPosition, int index, Vector2? previousPoint, Vector2? nextPoint)
        {
            segments.Add(new MoveSegment(startTime, endTime, startPosition, endPosition, config.Mover, index, previousPoint, nextPoint));
        }

        private void addHoldSegment(double startTime, double endTime, Func<double, Vector2> position)
        {
            segments.Add(new HoldSegment(startTime, endTime, position));
        }

        private Vector2 getObjectPositionAt(OsuHitObject hitObject, double time, double spinnerStartAngle)
        {
            switch (hitObject)
            {
                case Slider slider:
                    double duration = slider.Duration;

                    if (duration <= 0)
                        return slider.StackedPosition;

                    double progress = Math.Clamp((time - slider.StartTime) / duration, 0, 1);
                    return slider.StackedPositionAt(progress);

                case Spinner spinner:
                    return getSpinnerPosition(spinner, time, spinnerStartAngle);

                default:
                    return hitObject.StackedPosition;
            }
        }

        private Vector2 getApproximateStartPosition(OsuHitObject hitObject)
        {
            if (hitObject is Spinner)
                return spinner_center;

            return hitObject.StackedPosition;
        }

        private double getSpinnerStartAngle(Vector2 previousPosition)
        {
            Vector2 offset = previousPosition - spinner_center;

            if (offset.LengthSquared < 1)
                return -Math.PI / 2;

            return Math.Atan2(offset.Y, offset.X);
        }

        private Vector2 getSpinnerPosition(Spinner spinner, double time, double startAngle)
        {
            double radius = Math.Clamp(config.SpinnerRadius, minimum_spinner_radius, maximum_spinner_radius);
            double elapsed = getRealTimeDelta(spinner.StartTime, Math.Max(spinner.StartTime, time));
            double radians = spinner_radians_per_millisecond * elapsed;

            if (config.SpinnerMover == CursorDanceSpinnerMover.Heart)
                return spinner_center + getHeartPosition(radians, (float)radius);

            double angle = startAngle + radians;
            return spinner_center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * (float)radius;
        }

        private static Vector2 getHeartPosition(double phase, float radius)
        {
            // Standard parametric heart curve: x = sin^3(t), y = (13cos(t) - 5cos(2t) - 2cos(3t) - cos(4t)) / 16.
            // Multiple-angle terms are expanded to avoid evaluating the same trigonometric series directly.
            double sin = Math.Sin(phase);
            double cos = Math.Cos(phase);
            double cosSquared = cos * cos;
            double cos2 = 2 * cosSquared - 1;
            double cos3 = (4 * cosSquared - 3) * cos;
            double cos4 = 8 * cosSquared * cosSquared - 8 * cosSquared + 1;

            double x = sin * sin * sin;
            double y = (13 * cos - 5 * cos2 - 2 * cos3 - cos4) / 16;

            return new Vector2((float)x, (float)-y) * radius;
        }

        private static int getRequiredSpins(Spinner spinner)
            => spinner.ClassicSpinnerBehaviour || spinner.LegacySpinnerScoring ? spinner.LegacyHalfSpinsRequired : spinner.SpinsRequired;

        private static Vector2 clampToPlayfield(Vector2 position) => new Vector2(
            Math.Clamp(position.X, 0, OsuPlayfield.BASE_SIZE.X),
            Math.Clamp(position.Y, 0, OsuPlayfield.BASE_SIZE.Y));

        private abstract class Segment
        {
            public double StartTime { get; }
            public double EndTime { get; }

            protected Segment(double startTime, double endTime)
            {
                StartTime = startTime;
                EndTime = endTime;
            }

            public abstract Vector2 PositionAt(double time);
        }

        private sealed class HoldSegment : Segment
        {
            private readonly Func<double, Vector2> position;

            public HoldSegment(double startTime, double endTime, Func<double, Vector2> position)
                : base(startTime, endTime)
            {
                this.position = position;
            }

            public override Vector2 PositionAt(double time) => position(Math.Clamp(time, StartTime, EndTime));
        }

        private sealed class MoveSegment : Segment
        {
            private readonly Vector2 startPosition;
            private readonly Vector2 endPosition;
            private readonly CursorDanceMover mover;
            private readonly int index;
            private readonly Vector2? previousPoint;
            private readonly Vector2? nextPoint;

            public MoveSegment(double startTime, double endTime, Vector2 startPosition, Vector2 endPosition, CursorDanceMover mover, int index, Vector2? previousPoint, Vector2? nextPoint)
                : base(startTime, endTime)
            {
                this.startPosition = startPosition;
                this.endPosition = endPosition;
                this.mover = mover;
                this.index = index;
                this.previousPoint = previousPoint;
                this.nextPoint = nextPoint;
            }

            public override Vector2 PositionAt(double time)
                => clampToPlayfield(CursorDanceMoverEvaluator.Evaluate(mover, time, StartTime, EndTime, startPosition, endPosition, index, previousPoint, nextPoint));
        }
    }
}
