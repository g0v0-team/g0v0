// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using osu.Framework.Graphics;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;

namespace osu.Game.Rulesets.Osu.Skinning.Legacy
{
    public partial class LegacyFollowCircle : FollowCircle
    {
        private readonly List<int> visualCheckpoints = new List<int>();

        public LegacyFollowCircle(Drawable animationContent)
        {
            // follow circles are 2x the hitcircle resolution in legacy skins (since they are scaled down from >1x
            animationContent.Scale *= 0.5f;
            animationContent.Anchor = Anchor.Centre;
            animationContent.Origin = Anchor.Centre;

            RelativeSizeAxes = Axes.Both;
            InternalChild = animationContent;
        }

        protected override void OnSliderPress()
        {
            Debug.Assert(DrawableObject != null);

            double remainingTime = Math.Max(0, DrawableObject.HitStateUpdateTime - Time.Current);

            // Note that the scale adjust here is 2 instead of DrawableSliderBall.FOLLOW_AREA to match legacy behaviour.
            // This means the actual tracking area for gameplay purposes is larger than the sprite (but skins may be accounting for this).
            this.ScaleTo(1f).ScaleTo(2f, Math.Min(180f, remainingTime), Easing.Out)
                .FadeTo(0).FadeTo(1f, Math.Min(60f, remainingTime));

            if (DrawableObject.StableStyleAnimations)
            {
                using (BeginAbsoluteSequence(DrawableObject.HitObject.EndTime))
                {
                    this.FadeTo(1f).FadeOut(200, Easing.In);
                    scheduleEndScale();
                }
            }
        }

        protected override void OnSliderRelease()
        {
            if (DrawableObject?.StableStyleAnimations != true || DrawableObject.Result == null)
                return;

            // Tracking is published by the parent one update after input. Use the original
            // timestamp so a release just before a tick doesn't select the following tick.
            var release = DrawableObject.Result.TrackingHistory.Peek();
            if (release.tracking || !double.IsFinite(release.time))
                return;

            var slider = DrawableObject.HitObject;
            var sampler = DrawableObject.Ball.LegacyPosition;
            if (sampler.EdgeCount == 0 || !LegacySliderBallTiming.Build(sampler.Edges, (int)slider.StartTime, sampler.EndTime, slider.SpanCount(),
                    slider.Velocity, slider.TickDistance, slider.Path.ExpectedDistance.Value ?? slider.Path.Distance, visualCheckpoints))
            {
                visualCheckpoints.Clear();
                foreach (var nested in slider.NestedHitObjects)
                {
                    if (nested is SliderTick or SliderRepeat)
                        visualCheckpoints.Add((int)nested.StartTime);
                }

                visualCheckpoints.Add(Math.Max((int)slider.StartTime + (int)slider.Duration / 2, (int)slider.EndTime + (int)SliderEventGenerator.TAIL_LENIENCY));
            }

            if (GetReleaseAnimation(visualCheckpoints, release.time) is not { } fade)
                return;

            // KillSlide cancels the press and end transforms. A late release enters
            // the 100 ms animation part way through, without changing earlier frames.
            using (BeginAbsoluteSequence(release.time))
                this.ScaleTo(2f).FadeTo(1f);

            using (BeginAbsoluteSequence(fade.Start))
                this.ScaleTo(4f - 2f * fade.Alpha).FadeTo(fade.Alpha).ScaleTo(4f, fade.Duration).FadeOut(fade.Duration);
        }

        internal static (double Start, double Duration, float Alpha)? GetReleaseAnimation(IReadOnlyList<int> checkpoints, double releaseTime)
        {
            foreach (int checkpoint in checkpoints)
            {
                if (checkpoint <= releaseTime)
                    continue;

                double duration = Math.Min(100, checkpoint - releaseTime);
                return (checkpoint - duration, duration, (float)(duration / 100));
            }

            // Releasing after the final scoring point keeps the normal end animation.
            return null;
        }

        private void scheduleEndScale() => this.ScaleTo(2f).ScaleTo(1.6f, 200, Easing.Out);

        protected override void OnSliderEnd()
        {
            if (DrawableObject?.StableStyleAnimations == true)
                return;

            this.ScaleTo(1.6f, 200, Easing.Out)
                .FadeOut(200, Easing.In);
        }

        protected override void OnSliderTick()
        {
            if (DrawableObject?.StableStyleAnimations == true && !DrawableObject.Tracking.Value)
                return;

            if (Scale.X >= 2f)
            {
                this.ScaleTo(2.2f)
                    .ScaleTo(2f, 200);

                // A tick replaces later scale transforms, so restore the end shrink.
                if (DrawableObject?.StableStyleAnimations == true)
                {
                    using (BeginAbsoluteSequence(DrawableObject.HitObject.EndTime))
                        scheduleEndScale();
                }
            }
        }

        protected override void OnSliderBreak()
        {
            // Stable starts this on loss of tracking, before a miss is judged.
            if (DrawableObject?.StableStyleAnimations == true)
                return;

            this.ScaleTo(4f, 100)
                .FadeTo(0f, 100);
        }
    }
}
