// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.Scoring;
using osuTK;

namespace osu.Game.Rulesets.Osu.Difficulty.Preprocessing
{
    public class OsuDifficultyHitObject : DifficultyHitObject
    {
        /// <summary>
        /// A distance by which all distances should be scaled in order to assume a uniform circle size.
        /// </summary>
        public const int NORMALISED_RADIUS = 50; // Change radius to 50 to make 100 the diameter. Easier for mental maths.

        public const int NORMALISED_DIAMETER = NORMALISED_RADIUS * 2;

        public const int MIN_DELTA_TIME = 25;

        /// <summary>
        /// Rate changes and fractional offsets can round a whole-millisecond time a little either way.
        /// Comparisons that must treat such times as exact allow this much.
        /// </summary>
        internal const double TIME_ROUNDING_MARGIN = 1e-6;

        // Blend the angle bonuses around the old 5:4 cutoff, independently of clock rate.
        internal static double AngleRhythmWeight(double a, double b)
            => DiffUtils.Smootherstep(Math.Max(a, b) / Math.Min(a, b), 1.4, 1.1);

        private const float maximum_slider_radius = NORMALISED_RADIUS * 2.4f;

        private const float assumed_slider_radius = NORMALISED_RADIUS * 1.8f;

        // Allow one follow-circle radius per minimum strain interval, including repeat bonuses.
        private const double maximum_slider_velocity = (double)maximum_slider_radius / MIN_DELTA_TIME;

        private double? relaxMovement;
        private double? headMovement;
        private double? trackingGap;

        internal double AimMovementFactor(bool includeSliders)
        {
            double heads = headMovementFactor;
            if (!includeSliders || heads >= 1 || (BaseObject is not Slider && LastObject is not Slider))
                return heads;

            double travel = Math.Max(requiredTracking, (Previous() as OsuDifficultyHitObject)?.requiredTracking ?? 0);
            return Math.Max(heads, travel + (1 - travel) * trackingMovement);
        }

        private double headMovementFactor => headMovement ??= calculateHeadMovement();

        private double calculateHeadMovement()
        {
            if (BaseObject is Spinner || LastObject is Spinner)
                return 0;

            // A common hit point exists iff the group's smallest enclosing circle fits within one radius.
            double diameter = 2 * BaseObject.Radius;
            double fullSpacing = diameter + OsuHitObject.OBJECT_RADIUS;
            // Measure the entire group, not just distances from the latest
            // centre. The latest head can be the midpoint of a wide jump.
            const int group_size = 8;
            Span<Vector2> centres = stackalloc Vector2[group_size];
            centres[0] = BaseObject.StackedPosition;
            centres[1] = LastObject.StackedPosition;
            int groupCount = 2;
            double spanSquared = (centres[0] - centres[1]).LengthSquared;

            for (int i = 2; i < group_size && spanSquared < fullSpacing * fullSpacing; i++)
            {
                if (Previous(i - 2) is not OsuDifficultyHitObject previous || previous.LastObject is Spinner)
                    break;

                centres[groupCount++] = previous.LastObject.StackedPosition;
                for (int j = 0; j < groupCount - 1; j++)
                    spanSquared = Math.Max(spanSquared, (centres[groupCount - 1] - centres[j]).LengthSquared);
            }

            // A group that shares a single hit point cannot inherit credit from a
            // distant jump. By Jung's theorem, pairwise span <= sqrt(3)/2 * diameter
            // always fits inside a circle of radius R; only the narrow band above it
            // requires the exact smallest enclosing circle check.
            double span = Math.Sqrt(spanSquared);
            double groupDiameter = groupCount > 2 && span < diameter + BaseObject.Radius / 2 && span > diameter * 0.866
                ? Math.Max(span, smallestEnclosingDiameter(centres[..groupCount]))
                : span;
            double groupWeight = DiffUtils.Smootherstep(groupDiameter, diameter, diameter + BaseObject.Radius / 2);
            if (groupWeight == 0)
                return 0;

            double effectiveSpan = Math.Max(span, groupDiameter);

            for (int i = group_size - 2; i < 32 && effectiveSpan < fullSpacing; i++)
            {
                if (Previous(i) is not OsuDifficultyHitObject previous || previous.LastObject is Spinner)
                    break;

                effectiveSpan = Math.Max(effectiveSpan, (BaseObject.StackedPosition - previous.LastObject.StackedPosition).Length);
            }

            return Math.Min(groupWeight, DiffUtils.Smootherstep(effectiveSpan, diameter, fullSpacing));
        }

        private static double smallestEnclosingDiameter(ReadOnlySpan<Vector2> points)
        {
            double bestRadiusSquared = double.PositiveInfinity;
            int count = points.Length;

            static bool enclosesAll(ReadOnlySpan<Vector2> pts, double cx, double cy, double rSq)
            {
                double limit = rSq * (1 + 1e-12) + 1e-12;
                for (int m = 0; m < pts.Length; m++)
                {
                    double dx = pts[m].X - cx;
                    double dy = pts[m].Y - cy;
                    if (dx * dx + dy * dy > limit)
                        return false;
                }

                return true;
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    double cx = 0.5 * ((double)points[i].X + points[j].X);
                    double cy = 0.5 * ((double)points[i].Y + points[j].Y);
                    double dx = points[i].X - cx;
                    double dy = points[i].Y - cy;
                    double rSq = dx * dx + dy * dy;

                    if (rSq < bestRadiusSquared && enclosesAll(points, cx, cy, rSq))
                        bestRadiusSquared = rSq;
                }
            }

            for (int i = 0; i < count; i++)
            {
                double ax = points[i].X, ay = points[i].Y;
                double a2 = ax * ax + ay * ay;

                for (int j = i + 1; j < count; j++)
                {
                    double bx = points[j].X, by = points[j].Y;
                    double b2 = bx * bx + by * by;

                    for (int k = j + 1; k < count; k++)
                    {
                        double cx = points[k].X, cy = points[k].Y;
                        double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
                        if (Math.Abs(d) <= 1e-12)
                            continue;

                        double c2 = cx * cx + cy * cy;
                        double ux = (a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / d;
                        double uy = (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / d;
                        double dx = ax - ux;
                        double dy = ay - uy;
                        double rSq = dx * dx + dy * dy;

                        if (rSq < bestRadiusSquared && enclosesAll(points, ux, uy, rSq))
                            bestRadiusSquared = rSq;
                    }
                }
            }

            return double.IsFinite(bestRadiusSquared) ? 2 * Math.Sqrt(bestRadiusSquared) : 0;
        }

        /// <summary>
        /// Time between hits when Relax uses the hit window to spread near-simultaneous objects (unfloored).
        /// </summary>
        internal double RelaxGap { get; private set; }

        /// <summary>
        /// <see cref="RelaxGap"/> floored like <see cref="AdjustedDeltaTime"/>.
        /// </summary>
        internal double RelaxDeltaTime { get; private set; }

        internal double RelaxMinimumJumpTime => Math.Max(MinimumJumpTime + RelaxDeltaTime - AdjustedDeltaTime, MIN_DELTA_TIME);

        internal double RelaxMinimumJumpDistance => Previous() is OsuDifficultyHitObject previous ? MinimumJumpDistance * previous.requiredTracking : MinimumJumpDistance;

        internal double RelaxOkWindow => HitWindow(HitResult.Ok) / 2;

        internal double RelaxMehWindow => HitWindow(HitResult.Meh) / 2;

        private OsuDifficultyHitObject? flowStart;

        internal double? OverlapFlow { get; private set; }

        /// <summary>
        /// How much of this transition follows <see cref="OverlapFlow"/> rather than an ordinary jump.
        /// It falls smoothly as the drift between pairs grows past the circle radius, where the two models meet.
        /// </summary>
        internal double OverlapFlowWeight { get; private set; }

        internal double SeparationFactor { get; private set; }

        protected new OsuHitObject BaseObject => (OsuHitObject)base.BaseObject;
        protected new OsuHitObject LastObject => (OsuHitObject)base.LastObject;

        /// <summary>
        /// <see cref="DifficultyHitObject.DeltaTime"/> capped to a minimum of <see cref="MIN_DELTA_TIME"/>ms.
        /// </summary>
        public readonly double AdjustedDeltaTime;

        /// <summary>
        /// Amount of time elapsed between lastDifficultyObject's <see cref="DifficultyHitObject.EndTime"/> and <see cref="DifficultyHitObject.StartTime"/> capped to a minimum of <see cref="MIN_DELTA_TIME"/>ms.
        /// </summary>
        public double LastObjectEndDeltaTime { get; private set; }

        /// <summary>
        /// Time (in ms) between the object first appearing and the time it needs to be clicked.
        /// <see cref="OsuHitObject.TimePreempt"/> adjusted by clock rate.
        /// </summary>
        public double Preempt => Math.Clamp(BaseObject.TimePreempt / ClockRate, 300, OsuHitObject.PREEMPT_MAX);

        /// <summary>
        /// How much longer than its approach this object stays on screen under <see cref="OsuModFreezeFrame"/>, in beatmap time.
        /// Freeze Frame shows a whole combo when its first object appears, but every approach circle still closes at the beatmap's approach rate.
        /// </summary>
        public double FreezeFrameExtension { get; internal set; }

        /// <summary>Under Touch Device without Relax, this jump's speed for the finger that taps it directly, as a share of the cursor's.</summary>
        public double TouchDirectFactor { get; internal set; } = 1;

        /// <summary>Under Touch Device without Relax, the share of objects on screen covered by the dragging hand.</summary>
        public double TouchOcclusion { get; internal set; }

        /// <summary>
        /// Time (in ms) the approach circle takes to close, adjusted by clock rate.
        /// Equal to <see cref="Preempt"/> except under <see cref="OsuModFreezeFrame"/>, which only lengthens the time the object is visible.
        /// </summary>
        public double ApproachPreempt => Math.Clamp((BaseObject.TimePreempt - FreezeFrameExtension) / ClockRate, 300, OsuHitObject.PREEMPT_MAX);

        /// <summary>
        /// Normalised distance from the start position of the previous <see cref="OsuDifficultyHitObject"/> to the start position of this <see cref="OsuDifficultyHitObject"/>.
        /// </summary>
        public double JumpDistance { get; private set; }

        /// <summary>
        /// Normalised distance from the "lazy" end position of the previous <see cref="OsuDifficultyHitObject"/> to the start position of this <see cref="OsuDifficultyHitObject"/>.
        /// <para>
        /// The "lazy" end position is the position at which the cursor ends up if the previous hitobject is followed with as minimal movement as possible (i.e. on the edge of slider follow circles).
        /// </para>
        /// </summary>
        public double LazyJumpDistance { get; private set; }

        /// <summary>
        /// Normalised shortest distance to consider for a jump between the previous <see cref="OsuDifficultyHitObject"/> and this <see cref="OsuDifficultyHitObject"/>.
        /// </summary>
        /// <remarks>
        /// This is bounded from above by <see cref="LazyJumpDistance"/>, and is smaller than the former if a more natural path is able to be taken through the previous <see cref="OsuDifficultyHitObject"/>.
        /// </remarks>
        /// <example>
        /// Suppose a linear slider - circle pattern.
        /// <br />
        /// Following the slider lazily (see: <see cref="LazyJumpDistance"/>) will result in underestimating the true end position of the slider as being closer towards the start position.
        /// As a result, <see cref="LazyJumpDistance"/> overestimates the jump distance because the player is able to take a more natural path by following through the slider to its end,
        /// such that the jump is felt as only starting from the slider's true end position.
        /// <br />
        /// Now consider a slider - circle pattern where the circle is stacked along the path inside the slider.
        /// In this case, the lazy end position correctly estimates the true end position of the slider and provides the more natural movement path.
        /// </example>
        public double MinimumJumpDistance { get; private set; }

        /// <summary>
        /// The time taken to travel through <see cref="MinimumJumpDistance"/>, with a minimum value of 25ms.
        /// </summary>
        public double MinimumJumpTime { get; private set; }

        /// <summary>
        /// Normalised distance between the start and end position of this <see cref="OsuDifficultyHitObject"/>.
        /// </summary>
        public double TravelDistance { get; private set; }

        /// <summary>
        /// The time taken to travel through <see cref="TravelDistance"/>, with a minimum value of 25ms for <see cref="Slider"/> objects.
        /// </summary>
        public double TravelTime { get; private set; }

        /// <summary>
        /// Unfloored tracked duration in play time (including a time ramp, when active).
        /// </summary>
        public double TrackingDuration { get; private set; }

        /// <summary>
        /// Smoothly account for brief high-velocity tracking as a fraction of the interval it occupies.
        /// Low-speed or sustained sliders keep the existing rating.
        /// </summary>
        internal double SliderBurstWeight(double interval)
        {
            if (TravelTime <= 0 || interval <= 0)
                return 0;

            double velocity = TravelDistance / TravelTime;
            double occupancy = TrackingDuration / interval;
            return DiffUtils.Smootherstep(velocity, 1.4, 2.5) * (1 - DiffUtils.Smootherstep(occupancy, 0.38, 0.50));
        }

        internal double EffectiveSliderVelocity(double distance, double interval)
        {
            if (TravelTime <= 0)
                return 0;

            double peak = distance / TravelTime;
            double average = distance / Math.Max(TravelTime, interval);
            return double.Lerp(peak, average, SliderBurstWeight(interval));
        }

        /// <summary>
        /// The position of the cursor at the point of completion of this <see cref="OsuDifficultyHitObject"/> if it is a <see cref="Slider"/>
        /// and was hit with as few movements as possible.
        /// </summary>
        public Vector2? LazyEndPosition { get; private set; }

        // Also used for flashlight jumps, which would otherwise reintroduce the raw off-screen tail.
        internal Vector2 EndPosition { get; private set; }

        /// <summary>
        /// The distance travelled by the cursor upon completion of this <see cref="OsuDifficultyHitObject"/> if it is a <see cref="Slider"/>
        /// and was hit with as few movements as possible.
        /// </summary>
        public double LazyTravelDistance { get; private set; }

        /// <summary>
        /// The time taken by the cursor upon completion of this <see cref="OsuDifficultyHitObject"/> if it is a <see cref="Slider"/>
        /// and was hit with as few movements as possible.
        /// </summary>
        public double LazyTravelTime { get; private set; }

        /// <summary>
        /// Whether the next object starts before this <see cref="Slider"/> can be fully tracked.
        /// </summary>
        internal bool TrackingInterrupted { get; private set; }

        private double? sliderMovement;
        private Vector2[]? trackingPath;
        private double trackingExtent;

        // A slider can be hit away from its centre and held there. Its neighbours
        // may still force a different position, even if each slider alone does not.
        private double requiredTracking => sliderMovement ??= BaseObject is Slider slider ? calculateSliderMovement(slider) : 0;

        private double trackingMovement => DiffUtils.Smootherstep(trackingDistance, 0, BaseObject.Radius);

        private double trackingDistance => trackingGap ??= calculateTrackingGap();

        private double calculateTrackingGap()
        {
            if (BaseObject is Spinner || LastObject is Spinner || (BaseObject is not Slider && LastObject is not Slider))
                return 0;

            var last = Previous() as OsuDifficultyHitObject;
            double overlap = 1 - DiffUtils.Smootherstep(JumpDistance, NORMALISED_DIAMETER, 2 * NORMALISED_DIAMETER);
            if (overlap <= 0)
                return 0;

            double individual = Math.Max(requiredTracking, last?.requiredTracking ?? 0);
            if (individual >= 1)
                return 0;

            double radius = BaseObject.Radius;
            double follow = radius * maximum_slider_radius / NORMALISED_RADIUS;
            // Any excursion outside a stationary head was already paid for as
            // slider travel. Only compare the remaining head contact positions.
            double reach = Math.Max(follow, trackingExtent - radius);
            double previousReach = Math.Max(follow, (last?.trackingExtent ?? 0) - radius);
            double gap = 0;

            // Lower bound on movement between two hit areas. Every sample is
            // inside the tracking interval. A common cursor position makes every gap zero.
            if (trackingPath != null)
                gap = Math.Max(gap, farthestDistance(trackingPath, LastObject.StackedPosition) - (radius + reach));

            if (last?.trackingPath != null)
            {
                gap = Math.Max(gap, farthestDistance(last.trackingPath, BaseObject.StackedPosition) - (radius + previousReach));

                if (trackingPath != null)
                {
                    // Search for opposing extremes without testing every pair of samples.
                    Vector2 point = LastObject.StackedPosition;
                    for (int i = 0; i < 2; i++)
                    {
                        point = farthestPoint(trackingPath, point);
                        Vector2 other = farthestPoint(last.trackingPath, point);
                        gap = Math.Max(gap, (point - other).Length - reach - previousReach);
                        point = other;
                    }
                }
            }

            // Contact points are always inside their respective heads. Any further
            // excursion is slider travel, not part of the transition between heads.
            double headDistance = (BaseObject.StackedPosition - LastObject.StackedPosition).Length;
            return Math.Min(gap, headDistance + 2 * radius) * overlap;
        }

        private static Vector2 farthestPoint(Vector2[] points, Vector2 centre)
        {
            Vector2 best = points[0];
            double distance = 0;

            foreach (var point in points)
            {
                double d = (point - centre).LengthSquared;
                if (d > distance)
                {
                    distance = d;
                    best = point;
                }
            }

            return best;
        }

        private static double farthestDistance(Vector2[] points, Vector2 centre) => (farthestPoint(points, centre) - centre).Length;

        internal bool RelaxSliderStationary => BaseObject is Slider && requiredTracking == 0;

        internal bool RelaxFollowsSlider => BaseObject is Slider && !TrackingInterrupted && !RelaxSliderStationary;

        // Keep natural follow-through on manual jump patterns. Only assume that a
        // manual player parks the cursor when nearby heads allow it.
        private double manualTravelWeight => Math.Max(requiredTracking, headMovementFactor * Math.Max(
            DiffUtils.Smootherstep(JumpDistance, NORMALISED_DIAMETER, 2 * NORMALISED_DIAMETER),
            DiffUtils.Smootherstep(TravelTime, MIN_DELTA_TIME, 3 * MIN_DELTA_TIME)));

        internal double RelaxTravelDistance => TravelDistance * requiredTracking;
        internal double AimTravelDistance => TravelDistance * manualTravelWeight;
        internal double AimLazyTravelDistance => LazyTravelDistance * manualTravelWeight;

        internal double AimJumpDistance => aimJumpDistance(false);
        internal double RelaxLazyJumpDistance => aimJumpDistance(true);

        // Two individually stationary sliders can require different contact points.
        // Charge this as a transition over the time between heads, never as a fast
        // movement over the much shorter tracking time of either slider.
        private double aimJumpDistance(bool relax)
        {
            double gap = ScaleJump((float)trackingDistance, BaseObject.Radius);
            double jump = double.Lerp(Math.Max(JumpDistance, gap), JumpDistance, relax ? requiredTracking : manualTravelWeight);
            if (Previous() is not OsuDifficultyHitObject { BaseObject: Slider } previous)
                return jump;

            return double.Lerp(jump, LazyJumpDistance, relax ? previous.requiredTracking : previous.manualTravelWeight);
        }

        /// <summary>
        /// Angle the player has to take to hit this <see cref="OsuDifficultyHitObject"/>.
        /// Calculated as the angle between the circles (current-2, current-1, current).
        /// Null without <see cref="HasAnglePoints"/>, or when either leg has no length and so no direction.
        /// </summary>
        public double? Angle { get; private set; }

        /// <summary>
        /// Whether this object and the two before it are positions an <see cref="Angle"/> is taken at.
        /// </summary>
        internal bool HasAnglePoints { get; private set; }

        /// <summary>
        /// How far the direction of <see cref="Angle"/> can be trusted, from 0 to 1. Positions are whole pixels, so a leg of a
        /// pixel or two has an arbitrary direction. It is 0 without an angle and reaches 1 once both legs are a quarter of a radius.
        /// </summary>
        internal double AngleCertainty { get; private set; }

        /// <summary>
        /// How far apart the angles of two objects with <see cref="HasAnglePoints"/> are. An angle without a direction belongs
        /// to a repeated position, which repeats any angle, so it differs from nothing. It gets no angle bonus either.
        /// </summary>
        internal static double AngleDifference(OsuDifficultyHitObject first, OsuDifficultyHitObject second)
            => first.Angle is double a && second.Angle is double b ? Math.Abs(a - b) * first.AngleCertainty * second.AngleCertainty : 0;

        /// <summary>
        /// Angle of the vector created between current and current-1
        /// normalised to consider symmetrical vectors in any axis to be the same angle.
        /// </summary>
        public double? NormalisedVectorAngle { get; private set; }

        /// <summary>
        /// Selective bonus for maps with higher circle size.
        /// </summary>
        public double SmallCircleBonus => Math.Max(1.0, 1.0 + (30 - AimRadius(BaseObject.Radius)) / 70);

        /// <summary>
        /// The radius of a circle at circle size 7. Aim scales distances as if circles were no smaller than this;
        /// below it, a jump keeps getting harder only by Fitts' law (see <see cref="ScaleJump"/>).
        /// </summary>
        public const double FITTS_RADIUS = OsuHitObject.OBJECT_RADIUS * (1.0 - 0.7f * (7 - 5) / 5.0) / 2 * 1.00041;

        public static double AimRadius(double radius) => Math.Max(radius, FITTS_RADIUS);

        /// <summary>
        /// Normalises a jump of <paramref name="rawDistance"/> osu! pixels onto circles of radius <paramref name="radius"/>.
        /// At circle size 7 and above this is the plain scaling. On smaller circles the jump counts as the same jump at circle size 7,
        /// times the ratio of the two Fitts indices of difficulty log2(D / W + 1), so tiny circles stay harder without blowing up.
        /// </summary>
        public static float ScaleJump(float rawDistance, double radius)
        {
            if (radius >= FITTS_RADIUS || rawDistance <= 0)
                return rawDistance * (NORMALISED_RADIUS / (float)radius);

            double reference = rawDistance / (2 * FITTS_RADIUS);

            // For very short moves the ratio of the two indices tends to FITTS_RADIUS / radius, the plain scaling,
            // and computing it directly would divide zero by zero.
            if (reference < 1e-6)
                return rawDistance * (NORMALISED_RADIUS / (float)radius);

            double fitts = Math.Log2(rawDistance / (2 * radius) + 1) / Math.Log2(reference + 1);
            return (float)(rawDistance * NORMALISED_RADIUS / FITTS_RADIUS * fitts);
        }

        /// <summary>
        /// Object's immediate OverallDifficulty value calculated from the raw hitwindow.
        /// </summary>
        public double OverallDifficulty => (79.5 - HitWindowGreat / 2) / 6;

        // Radius boundaries for oversized-circle compression (CS 3 -> CS 0), matching OsuHitObject's float scale.
        private const double large_circle_radius_start = OsuHitObject.OBJECT_RADIUS * ((1.0f - 0.7f * (3 - 5) / 5) / 2 * 1.00041f);
        private const double large_circle_radius_max = OsuHitObject.OBJECT_RADIUS * ((1.0f - 0.7f * (0 - 5) / 5) / 2 * 1.00041f);

        // Effective OD 7.0 corresponds to a 37.5 ms great half-window.
        private const double wide_great_window_start = 37.5;
        private const double wide_great_window_half = 6.0;

        private const double low_precision_strain_start = 240.0;
        private const double low_precision_strain_full = 600.0;
        private const double large_circle_max_compression = 0.72;
        private const double wide_window_max_compression = 0.70;

        /// <summary>
        /// Asymptotic slope reduction applied to high-strain objects when an oversized circle (CS &lt; 3)
        /// or a wide great hit window (effective OD &lt; 7) allows outer-rim grazing or late-arrival time borrowing.
        /// </summary>
        internal double LowPrecisionCompression
        {
            get
            {
                double csExcess = Math.Clamp((BaseObject.Radius - large_circle_radius_start) / (large_circle_radius_max - large_circle_radius_start), 0, 1);
                double csAlpha = large_circle_max_compression * csExcess * csExcess;

                double halfGreatWindow = HitWindowGreat / 2;
                double odAlpha = 0;

                if (halfGreatWindow > wide_great_window_start + TIME_ROUNDING_MARGIN)
                {
                    double excessWindow = halfGreatWindow - wide_great_window_start;
                    odAlpha = wide_window_max_compression * (excessWindow / (excessWindow + wide_great_window_half));
                }

                return 1 - (1 - csAlpha) * (1 - odAlpha);
            }
        }

        /// <summary>
        /// C^2-smooth excess compression of local equilibrium aim strain.
        /// Objects below <see cref="low_precision_strain_start"/> are unchanged; above it, excess strain
        /// grows with reduced but strictly positive slope (1 - alpha), preserving monotonicity and rate-time invariance.
        /// </summary>
        internal double CompressLowPrecisionStrain(double equilibriumStrain)
        {
            double alpha = LowPrecisionCompression;
            if (alpha <= 0 || equilibriumStrain <= low_precision_strain_start)
                return equilibriumStrain;

            if (equilibriumStrain >= low_precision_strain_full)
                return (1 - alpha) * equilibriumStrain + alpha * 0.5 * (low_precision_strain_start + low_precision_strain_full);

            double span = low_precision_strain_full - low_precision_strain_start;
            double t = (equilibriumStrain - low_precision_strain_start) / span;
            return equilibriumStrain - alpha * span * t * t * t * (1 - 0.5 * t);
        }

        public OsuDifficultyHitObject(HitObject hitObject, HitObject lastObject, double clockRate, List<DifficultyHitObject> objects, int index)
            : this(hitObject, lastObject, clockRate, objects, index, null)
        {
        }

        internal OsuDifficultyHitObject(HitObject hitObject, HitObject lastObject, double clockRate, List<DifficultyHitObject> objects, int index, OsuHitObject? next)
            : this(hitObject, lastObject, clockRate, null, objects, index, next)
        {
        }

        /// <summary>
        /// <paramref name="toPlayTime"/> times a beatmap played at a varying rate, with <paramref name="clockRate"/> the rate at this object.
        /// </summary>
        internal OsuDifficultyHitObject(HitObject hitObject, HitObject lastObject, double clockRate, Func<double, double>? toPlayTime, List<DifficultyHitObject> objects, int index, OsuHitObject? next)
            : base(hitObject, lastObject, clockRate, toPlayTime, objects, index)
        {
            this.toPlayTime = toPlayTime;

            // Capped to 25ms to prevent difficulty calculation breaking from simultaneous objects.
            AdjustedDeltaTime = Math.Max(DeltaTime, MIN_DELTA_TIME);
            LastObjectEndDeltaTime = Previous() is DifficultyHitObject last ? Math.Max(StartTime - last.EndTime, MIN_DELTA_TIME) : AdjustedDeltaTime;
            RelaxGap = DeltaTime;
            RelaxDeltaTime = AdjustedDeltaTime;

            EndPosition = BaseObject.StackedPosition;
            computeSliderCursorPosition(next);
            setDistances(clockRate);
        }

        private readonly Func<double, double>? toPlayTime;

        /// <summary>
        /// The elapsed real time at which the beatmap reaches <paramref name="time"/>.
        /// </summary>
        internal double ToPlayTime(double time) => toPlayTime?.Invoke(time) ?? time / ClockRate;

        // Called in object order during preprocessing. Keep the first pair of the
        // moving run so even a very slow drift can eventually leave its hit area.
        internal void CalculateOverlapFlow()
        {
            if (DeltaTime <= 0
                || BaseObject is not HitCircle || LastObject is not HitCircle
                || Previous() is not OsuDifficultyHitObject last || last.LastObject is not HitCircle
                || Previous(1) is not OsuDifficultyHitObject prior || prior.LastObject is not HitCircle
                || last.DeltaTime <= 0 || prior.DeltaTime <= 0)
                return;

            // Compare consecutive pairs A B, A' B'. Both sides must advance
            // together. A changing gap around a fixed midpoint isn't motion.
            Vector2 a = LastObject.StackedPosition;
            Vector2 b = BaseObject.StackedPosition;
            Vector2 da = a - prior.LastObject.StackedPosition;
            Vector2 db = b - prior.BaseObject.StackedPosition;
            Vector2 drift = (da + db) / 2;
            double radius = BaseObject.Radius;

            // Blend into ordinary jumps across the radius instead of switching at it, where
            // half a pixel of spacing used to multiply the aim of a stream several times.
            if (drift.Length == 0 || drift.Length >= overlap_flow_drift_end * radius || (da - db).Length > drift.Length)
                return;

            // Remove the translation between A' and B'. Otherwise the two alternating
            // distances differ by up to twice the drift along the line of centres.
            double elapsed = DeltaTime / 2 + last.DeltaTime + prior.DeltaTime / 2;
            Vector2 separation = b - a - drift * (float)(DeltaTime / elapsed);
            double spacing = separation.Length;
            if (spacing >= 2 * radius + OsuHitObject.OBJECT_RADIUS)
                return;

            flowStart = last.flowStart ?? prior;
            Vector2 startA = flowStart.LastObject.StackedPosition;
            Vector2 startB = flowStart.BaseObject.StackedPosition;
            double span = Math.Max(Math.Max((a - startA).Length, (a - startB).Length),
                Math.Max((b - startA).Length, (b - startB).Length));

            // Do not award precision for holding a stationary common hit point.
            if (span <= 2 * radius)
                return;

            // Beyond tangency the extra distance is ordinary back-and-forth
            // movement. Keep its existing playfield-scale attenuation even on CS10.
            SeparationFactor = DiffUtils.Smootherstep(spacing - 2 * radius, 0, OsuHitObject.OBJECT_RADIUS);
            double cost = trackingCost(drift, separation, spacing, radius);
            double velocity = cost * NORMALISED_RADIUS / Math.Max(MIN_DELTA_TIME, elapsed / 2);
            OverlapFlowWeight = 1 - DiffUtils.Smootherstep(drift.Length, overlap_flow_drift_start * radius, overlap_flow_drift_end * radius);
            OverlapFlow = DiffUtils.Pow(0.8 * velocity, 1.45)
                               * DiffUtils.Smootherstep(span - 2 * radius, 0, radius)
                               * DiffUtils.Smootherstep(elapsed, 0, 2 * MIN_DELTA_TIME);
        }

        // Both aim skills use the same choice between following an intersection and
        // jumping between centres. The caller supplies the flow cost in its own strain units.
        internal double ApplyOverlapFlow(double jump, double trackedJump, double flow)
        {
            double tracking = Math.Min(trackedJump, flow);
            double followed = tracking + (trackedJump - tracking) * SeparationFactor;
            return jump + (followed - jump) * OverlapFlowWeight;
        }

        private const double overlap_flow_drift_start = 0.5;
        private const double overlap_flow_drift_end = 1.5;

        private static double trackingCost(Vector2 drift, Vector2 separation, double spacing, double radius)
        {
            double step = drift.Length / 2;
            double axialStep = spacing > 0 ? Math.Min(step, Math.Abs(Vector2.Dot(separation, drift)) / (2 * spacing)) : 0;
            double cost = double.PositiveInfinity;

            // A player can track the midpoint or oscillate slightly to gain precision.
            // Sample the remaining tolerance up to a full centre-to-centre jump.
            double minimum = Math.Max(0, radius - spacing / 2);
            const int samples = 8;

            // Include one adaptive sample near tangency so that arbitrarily
            // small drifts need not pay for a fixed minimum correction.
            for (int i = 0; i <= samples + 1; i++)
            {
                double fraction = i <= samples ? (double)i / samples : Math.Sqrt(step / radius);
                double margin = minimum + (radius - minimum) * fraction * fraction;
                if (margin <= 0)
                    continue;

                double offset = radius - margin;
                double correction = 2 * (margin - minimum);

                // RMS of opposite corrections around the same translation. When
                // steering dominates, tiny changes of drift direction should not
                // flip the full precision penalty on and off.
                double movement = Math.Sqrt(step * step + correction * correction);

                // Solve the circle intersection along the tracking direction.
                // Combine its half-width with the narrowest tolerance so that
                // sideways tracking still pays for staying within the lens.
                double projected = offset * (axialStep / movement);
                double chord = margin * (radius + offset);
                double along = chord / (Math.Sqrt(chord + projected * projected) + projected);
                double effectiveRadius = Math.Sqrt(margin * along);
                double precision = Math.Sqrt(1 + Math.Max(0, 30 - effectiveRadius) / 70);
                cost = Math.Min(cost, movement * precision / effectiveRadius);
            }

            return cost;
        }

        /// <summary>
        /// Relax taps whenever the cursor is over an object from <see cref="OsuModRelax.RELAX_LENIENCY"/> ms before its start
        /// until its great window closes, in start time order. Objects closer than <see cref="MIN_DELTA_TIME"/> (2B, aspire)
        /// can use that window to spread their hits, so time is shared out in proportion to the distance each one needs.
        /// The movement each hit still requires is then checked against a human cursor speed.
        /// </summary>
        internal static void CalculateRelaxTiming(IReadOnlyList<DifficultyHitObject> objects)
        {
            int count = objects.Count;
            if (count == 0)
                return;

            var first = (OsuDifficultyHitObject)objects[0];
            double[] time = new double[count + 1];
            double[] hit = new double[count + 1];
            double[] earliest = new double[count + 1];
            double[] latest = new double[count + 1];
            double[] movement = new double[count + 2];
            bool[] free = new bool[count + 1];

            time[0] = first.StartTime - first.DeltaTime;
            earliest[0] = time[0] - OsuModRelax.RELAX_LENIENCY / first.ClockRate;
            latest[0] = time[0] + first.HitWindowGreat / 2;

            for (int k = 1; k <= count; k++)
            {
                var current = (OsuDifficultyHitObject)objects[k - 1];
                time[k] = current.StartTime;
                bool spinner = current.BaseObject is Spinner;
                earliest[k] = spinner ? time[k] : time[k] - OsuModRelax.RELAX_LENIENCY / current.ClockRate;
                latest[k] = spinner ? time[k] : time[k] + current.HitWindowGreat / 2;
                movement[k] = current.requiredMovement();
            }

            if (first.LastObject is Spinner)
                earliest[0] = latest[0] = time[0];

            bool any = false;

            for (int k = 0; k <= count; k++)
            {
                hit[k] = time[k];
                // Compare with a margin: rate changes and offsets round a gap of exactly 25 ms either way.
                free[k] = latest[k] > earliest[k]
                          && ((k > 0 && time[k] - time[k - 1] < MIN_DELTA_TIME - TIME_ROUNDING_MARGIN) || (k < count && time[k + 1] - time[k] < MIN_DELTA_TIME - TIME_ROUNDING_MARGIN));
                any |= free[k];
            }

            if (!any)
                return;

            for (int iteration = 0; iteration < 64; iteration++)
            {
                bool forward = iteration % 2 == 0;

                for (int j = 0; j <= count; j++)
                {
                    int k = forward ? j : count - j;
                    if (!free[k])
                        continue;

                    double lower = k > 0 ? Math.Max(earliest[k], hit[k - 1]) : earliest[k];
                    double upper = k < count ? Math.Min(latest[k], hit[k + 1]) : latest[k];
                    if (lower > upper)
                        continue;

                    double target;

                    if (k == 0)
                        target = lower;
                    else if (k == count)
                        target = upper;
                    else
                    {
                        double into = movement[k], outOf = movement[k + 1];
                        double share = into + outOf > 0 ? into / (into + outOf) : 0.5;
                        target = hit[k - 1] + (hit[k + 1] - hit[k - 1]) * share;
                    }

                    hit[k] = Math.Clamp(target, lower, upper);
                }
            }

            for (int k = 1; k <= count; k++)
            {
                if (!free[k] && !free[k - 1])
                    continue;

                var current = (OsuDifficultyHitObject)objects[k - 1];
                current.RelaxGap = Math.Max(0, hit[k] - hit[k - 1]);
                current.RelaxDeltaTime = Math.Max(current.RelaxGap, MIN_DELTA_TIME);
            }
        }

        /// <summary>
        /// Unavoidable cursor travel into this object in playfield pixels, from anywhere inside the last hit area.
        /// </summary>
        private double requiredMovement()
        {
            if (BaseObject is Spinner || LastObject is Spinner)
                return 0;

            double distance = LastObject is Slider ? LazyJumpDistance : JumpDistance;
            return Math.Max(0, distance * BaseObject.Radius / NORMALISED_RADIUS - 2 * BaseObject.Radius);
        }

        /// <param name="time">The time to evaluate the opacity at.</param>
        /// <param name="hidden">Whether the hidden mod fades the object out.</param>
        /// <param name="freezeFrame">Whether to count the time <see cref="OsuModFreezeFrame"/> adds before the object's approach.
        /// Only reading counts it, so that Freeze Frame changes no other skill.</param>
        public double OpacityAt(double time, bool hidden, bool freezeFrame = true)
        {
            double timePreempt = BaseObject.TimePreempt - (freezeFrame ? 0 : FreezeFrameExtension);

            if (time > BaseObject.StartTime)
            {
                // Consider a hitobject as being invisible when its start time is passed.
                // In reality the hitobject will be visible beyond its start time up until its hittable window has passed,
                // but this is an approximation and such a case is unlikely to be hit where this function is used.
                return 0.0;
            }

            double fadeInStartTime = BaseObject.StartTime - timePreempt;

            // Equal to `OsuHitObject.TimeFadeIn` minus any adjustments from the HD mod.
            double fadeInDuration = 400 * Math.Min(1, timePreempt / OsuHitObject.PREEMPT_MIN);

            if (hidden)
            {
                // Taken from OsuModHidden.
                double fadeOutStartTime = BaseObject.StartTime - timePreempt + BaseObject.TimeFadeIn;
                double fadeOutDuration = timePreempt * OsuModHidden.FADE_OUT_DURATION_MULTIPLIER;

                return Math.Min
                (
                    Math.Clamp((time - fadeInStartTime) / fadeInDuration, 0.0, 1.0),
                    1.0 - Math.Clamp((time - fadeOutStartTime) / fadeOutDuration, 0.0, 1.0)
                );
            }

            return Math.Clamp((time - fadeInStartTime) / fadeInDuration, 0.0, 1.0);
        }

        /// <summary>
        /// Measures how much a short-long pair of nearby circles represents a stationary tap rather than distinct cursor motion.
        /// </summary>
        internal double StationaryTapPairFactor
        {
            get
            {
                if (BaseObject is not HitCircle || LastObject is not HitCircle || Next() is not OsuDifficultyHitObject next || next.BaseObject is Spinner)
                    return 0;

                double imbalance = 1 - Math.Max(0, DeltaTime) / Math.Max(1, next.DeltaTime);
                // Suppress only as much as the existing tapping evaluator considers
                // the two taps shareable. An ordinary 2:1 rhythm has little or no
                // double-tap feasibility even if its first movement is stationary.
                double sharedTapWeight = HitWindowGreat > 0 ? CalculateDoubleTapFeasibility(next) : 0;
                return DiffUtils.Smootherstep(imbalance, 0.3, 0.7)
                       * (1 - DiffUtils.Smootherstep(JumpDistance, NORMALISED_RADIUS * 0.05, NORMALISED_RADIUS))
                       * sharedTapWeight;
            }
        }

        /// <summary>
        /// Returns how possible is it to doubletap this object together with the next one and get perfect judgement in range from 0 to 1
        /// </summary>
        public double CalculateDoubleTapFeasibility(OsuDifficultyHitObject? nextObj)
        {
            if (nextObj == null) return 0;

            double currDeltaTime = Math.Max(1, DeltaTime);
            double nextDeltaTime = Math.Max(1, nextObj.DeltaTime);

            double deltaDifference = Math.Abs(nextDeltaTime - currDeltaTime);

            double speedRatio = currDeltaTime / Math.Max(currDeltaTime, deltaDifference);
            double windowRatio = DiffUtils.Pow(Math.Min(1, currDeltaTime / HitWindowGreat), 5);

            // Can't doubletap if circles don't intersect
            double distanceFactor = DiffUtils.Pow(DiffUtils.ReverseLerp(LazyJumpDistance, NORMALISED_DIAMETER, NORMALISED_RADIUS), 2);

            return 1.0 - DiffUtils.Pow(speedRatio, distanceFactor * (1 - windowRatio));
        }

        /// <summary>
        /// Estimates how much of this transition requires cursor movement with automatic tapping.
        /// </summary>
        internal double RelaxMovementFactor(bool includeSliders = true)
        {
            if (!includeSliders && (LastObject is Slider || BaseObject is Slider))
                return calculateRelaxMovement(false);

            return (relaxMovement ??= calculateRelaxMovement(true));
        }

        private double calculateRelaxMovement(bool includeSliders)
        {
            if (BaseObject is Spinner || LastObject is Spinner || DeltaTime <= 0)
                return 0;

            // The cursor can start up to one radius along the path and stay there
            // through every reversal if the rest fits inside the follow circle.
            double travel = includeSliders && Previous() is OsuDifficultyHitObject last ? last.RelaxTravelDistance : 0;
            double jump = includeSliders ? RelaxLazyJumpDistance : JumpDistance;

            if (jump + travel == 0)
                return 0;

            double jumpFactor = headMovementFactor * DiffUtils.Smootherstep(jump, 0, NORMALISED_RADIUS / 2.0);
            double sliderFactor = DiffUtils.Smootherstep(travel, 0, NORMALISED_RADIUS);
            if (includeSliders)
            {
                double contact = trackingMovement * (1 - requiredTracking);
                sliderFactor += (1 - sliderFactor) * contact;
            }

            // The time floor limits velocity but by itself still awards a full movement
            // for every object packed into the same 25 ms interval.
            double timeFactor = DiffUtils.Smootherstep(RelaxGap, 0, MIN_DELTA_TIME);
            return Math.Max(jumpFactor, sliderFactor) * timeFactor;
        }

        private void setDistances(double clockRate)
        {
            if (BaseObject is Slider currentSlider)
            {
                // Bonus for repeat sliders until a better per nested object strain system can be achieved.
                double repeatBonus = Math.Max(1, DiffUtils.Pow(currentSlider.RepeatCount, 0.3));
                TravelDistance = Math.Min(LazyTravelDistance * repeatBonus, maximum_slider_velocity * TrackingDuration);
                TravelTime = Math.Max(TrackingDuration, MIN_DELTA_TIME);
            }

            MinimumJumpTime = AdjustedDeltaTime;

            // We don't need to calculate either angle or distance when one of the last->curr objects is a spinner
            if (BaseObject is Spinner || LastObject is Spinner)
                return;

            // We will scale distances by this factor, so we can assume a uniform CircleSize among beatmaps.
            float scalingFactor = NORMALISED_RADIUS / (float)AimRadius(BaseObject.Radius);

            var lastDifficultyObject = Previous() as OsuDifficultyHitObject;
            var lastLastDifficultyObject = Previous(1) as OsuDifficultyHitObject;

            Vector2 lastCursorPosition = lastDifficultyObject != null ? getEndCursorPosition(lastDifficultyObject) : LastObject.StackedPosition;

            JumpDistance = ScaleJump((LastObject.StackedPosition - BaseObject.StackedPosition).Length, BaseObject.Radius);
            LazyJumpDistance = ScaleJump((BaseObject.StackedPosition - lastCursorPosition).Length, BaseObject.Radius);
            MinimumJumpDistance = LazyJumpDistance;

            if (LastObject is Slider && lastDifficultyObject != null)
            {
                double lastTravelTime = lastDifficultyObject.TravelTime;
                MinimumJumpTime = Math.Max(AdjustedDeltaTime - lastTravelTime, MIN_DELTA_TIME);

                //
                // There are two types of slider-to-object patterns to consider in order to better approximate the real movement a player will take to jump between the hitobjects.
                //
                // 1. The anti-flow pattern, where players cut the slider short in order to move to the next hitobject.
                //
                //      <======o==>  ← slider
                //             |     ← most natural jump path
                //             o     ← a follow-up hitcircle
                //
                // In this case the most natural jump path is approximated by LazyJumpDistance.
                //
                // 2. The flow pattern, where players follow through the slider to its visual extent into the next hitobject.
                //
                //      <======o==>---o
                //                  ↑
                //        most natural jump path
                //
                // In this case the most natural jump path is better approximated by a new distance called "tailJumpDistance" - the distance between the slider's tail and the next hitobject.
                //
                // Thus, the player is assumed to jump the minimum of these two distances in all cases.
                //

                float tailJumpDistance = ScaleJump(Vector2.Subtract(lastDifficultyObject.EndPosition, BaseObject.StackedPosition).Length, BaseObject.Radius);
                MinimumJumpDistance = Math.Max(0, Math.Min(LazyJumpDistance - (maximum_slider_radius - assumed_slider_radius), tailJumpDistance - maximum_slider_radius));
            }

            if (lastLastDifficultyObject != null && lastLastDifficultyObject.BaseObject is not Spinner)
            {
                if (lastDifficultyObject!.BaseObject is Slider prevSlider && lastDifficultyObject.TravelDistance > 0)
                    lastCursorPosition = prevSlider.HeadCircle.StackedPosition;

                Vector2 lastLastCursorPosition = getEndCursorPosition(lastLastDifficultyObject);

                var (angle, legs) = calculateAngle(BaseObject.StackedPosition, lastCursorPosition, lastLastCursorPosition);
                var (sliderLast, sliderLastLast) = sliderAnglePoints(lastDifficultyObject, lastLastCursorPosition);
                var (sliderAngle, sliderLegs) = calculateAngle(BaseObject.StackedPosition, sliderLast, sliderLastLast);

                Vector2 v = BaseObject.StackedPosition - lastCursorPosition;
                NormalisedVectorAngle = Math.Atan2(Math.Abs(v.Y), Math.Abs(v.X));

                Angle = angle is double a && sliderAngle is double b ? Math.Min(a, b) : angle ?? sliderAngle;
                HasAnglePoints = true;

                if (Angle != null)
                {
                    float shortestLeg = Angle == angle ? legs : sliderLegs;
                    AngleCertainty = DiffUtils.Smootherstep(shortestLeg * scalingFactor, 0, angle_certain_leg);
                }
            }
        }

        private void computeSliderCursorPosition(OsuHitObject? next)
        {
            if (BaseObject is not Slider slider)
                return;

            // Only waive repeat travel inside a stationary sequence. The same cursor
            // position must cover the entire path and both neighbouring heads.
            if (slider.RepeatCount > 0 && LastObject is not Spinner && next is not null and not Spinner
                && slider.Distance * NORMALISED_RADIUS <= slider.Radius * maximum_slider_radius
                && (LastObject.StackedPosition - slider.StackedPosition).Length <= LastObject.Radius
                && (next.StackedPosition - slider.StackedPosition).Length <= next.Radius)
            {
                LazyEndPosition = slider.StackedPosition;
                return;
            }

            EndPosition = clampToPlayfield(slider.StackedEndPosition);

            IList<HitObject> nestedObjects = slider.NestedHitObjects;

            // A tail within the leniency window can be collected at the head. Lazer judges the
            // tail from the first tracked frame after its leniency point, once every tick and
            // repeat has been judged, so a short slider needs no tracking past that point.
            // Only classic slider judgement waits for the midpoint as stable does. Even then,
            // don't extrapolate to a distant off-screen tail beyond the required tracking time.
            double trackingEndTime = slider.EndTime + SliderEventGenerator.TAIL_LENIENCY;
            if (slider.ClassicSliderJudgement && (nestedObjects.Count > 2 || (trackingEndTime > slider.StartTime && EndPosition == slider.StackedEndPosition)))
                trackingEndTime = Math.Max(trackingEndTime, slider.StartTime + slider.Duration / 2);

            foreach (var hitobject in nestedObjects)
            {
                if (hitobject is SliderRepeat repeat)
                    trackingEndTime = Math.Max(trackingEndTime, repeat.StartTime);
            }

            SliderTick? lastRealTick = null;

            foreach (var hitobject in slider.NestedHitObjects)
            {
                if (hitobject is SliderTick tick)
                    lastRealTick = tick;
            }

            if (lastRealTick?.StartTime > trackingEndTime)
            {
                trackingEndTime = lastRealTick.StartTime;

                // Preserve historical ordering when the last tick falls in the tail leniency window.
                List<HitObject> reordered = nestedObjects.ToList();

                reordered.Remove(lastRealTick);
                reordered.Add(lastRealTick);

                nestedObjects = reordered;
            }

            // Overlapping sliders cannot each require a full traversal before the next head.
            double nextStartTime = next?.StartTime ?? double.PositiveInfinity;
            bool interrupted = TrackingInterrupted = nextStartTime < trackingEndTime;
            LazyTravelTime = Math.Max(0, Math.Min(trackingEndTime, nextStartTime) - slider.StartTime);
            TrackingDuration = toPlayTime == null
                ? LazyTravelTime / ClockRate
                : Math.Max(0, ToPlayTime(slider.StartTime + LazyTravelTime) - ToPlayTime(slider.StartTime));

            if (LazyTravelTime == 0)
            {
                EndPosition = slider.StackedPosition;
                LazyEndPosition = EndPosition;
                return;
            }

            double endTimeMin = LazyTravelTime / slider.SpanDuration;
            if (endTimeMin % 2 >= 1)
                endTimeMin = 1 - endTimeMin % 1;
            else
                endTimeMin %= 1;

            LazyEndPosition = clampToPlayfield(slider.StackedPosition + slider.Path.PositionAt(endTimeMin));

            Vector2 currCursorPosition = slider.StackedPosition;

            // lazySliderDistance is coded to be sensitive to scaling, this makes the maths easier with the thresholds being used.
            // The follow circle is as large as the slider really is, so the cursor path uses the real radius.
            // Only the distance it travels is eased by Fitts' law on small circles (see ScaleJump).
            double scalingFactor = NORMALISED_RADIUS / slider.Radius;

            for (int i = 1; i < nestedObjects.Count; i++)
            {
                var currMovementObj = (OsuHitObject)nestedObjects[i];

                if (interrupted && currMovementObj.StartTime > nextStartTime)
                    break;

                Vector2 currMovement = Vector2.Subtract(clampToPlayfield(currMovementObj.StackedPosition), currCursorPosition);
                double currMovementLength = scalingFactor * currMovement.Length;

                // Amount of movement required so that the cursor position needs to be updated.
                double requiredMovement = assumed_slider_radius;

                if (!interrupted && i == nestedObjects.Count - 1)
                {
                    // The end of a slider has special aim rules due to the relaxed time constraint on position.
                    // There is both a lazy end position as well as the actual end slider position. We assume the player takes the simpler movement.
                    // For sliders that are circular, the lazy end position may actually be farther away than the sliders true end.
                    // This code is designed to prevent buffing situations where lazy end is actually a less efficient movement.
                    Vector2 lazyMovement = Vector2.Subtract((Vector2)LazyEndPosition, currCursorPosition);

                    if (lazyMovement.Length < currMovement.Length)
                        currMovement = lazyMovement;

                    currMovementLength = scalingFactor * currMovement.Length;
                }
                else if (currMovementObj is SliderRepeat)
                {
                    // For a slider repeat, assume a tighter movement threshold to better assess repeat sliders.
                    requiredMovement = NORMALISED_RADIUS;
                }

                if (currMovementLength > requiredMovement)
                {
                    // this finds the positional delta from the required radius and the current position, and updates the currCursorPosition accordingly, as well as rewarding distance.
                    currCursorPosition = Vector2.Add(currCursorPosition, Vector2.Multiply(currMovement, (float)((currMovementLength - requiredMovement) / currMovementLength)));
                    currMovementLength *= (currMovementLength - requiredMovement) / currMovementLength;
                    LazyTravelDistance += slider.Radius >= FITTS_RADIUS ? currMovementLength : ScaleJump((float)(currMovementLength / scalingFactor), slider.Radius);
                }
            }

            LazyEndPosition = currCursorPosition;

            if (interrupted)
                EndPosition = currCursorPosition;

            // Use actual available time, not the 25 ms denominator floor. Constrain both
            // the path and its endpoint so excess movement cannot leak into the next jump.
            double distanceLimit = maximum_slider_velocity * TrackingDuration;

            if (LazyTravelDistance > distanceLimit)
            {
                LazyEndPosition = Vector2.Lerp(slider.StackedPosition, currCursorPosition, (float)(distanceLimit / LazyTravelDistance));
                LazyTravelDistance = distanceLimit;
            }

            // Bound the visible exit continuously as well. Snapping the tail to the
            // lazy cursor only when travel hit the cap changed the following jump
            // by up to an entire follow radius for one pixel of extra path.
            double tailDistance = ScaleJump((EndPosition - slider.StackedPosition).Length, slider.Radius);
            if (tailDistance > distanceLimit)
                EndPosition = Vector2.Lerp(slider.StackedPosition, EndPosition, (float)(distanceLimit / tailDistance));
        }

        // Tracking is continuous: once the ball leaves the expanded follow area it must be
        // caught again within the ball itself. Sample the ball through the tracked interval
        // and minimise the largest distance to it over the head's hit area.
        private double calculateSliderMovement(Slider slider)
        {
            if (LazyTravelTime <= 0 || slider.Duration <= 0)
                return 0;

            double radius = slider.Radius;
            double follow = radius * maximum_slider_radius / NORMALISED_RADIUS;
            Vector2 head = slider.StackedPosition;

            // For fast stacked sliders, movement starts at the edge of the head
            // and ends at the edge of the follow circle. Fade back to ordinary
            // tracking as the heads spread out or a longer path has to be followed.
            double ordinary = Math.Max(DiffUtils.Smootherstep(JumpDistance, NORMALISED_RADIUS, NORMALISED_DIAMETER),
                DiffUtils.Smootherstep(TravelTime, MIN_DELTA_TIME, 3 * MIN_DELTA_TIME));

            // Every span retraces the same path, so sampling up to one span hits any
            // reached turnaround exactly without wasting resolution on repeats.
            double spanProgress = Math.Min(1, LazyTravelTime / slider.SpanDuration);
            double travelled = slider.Distance * spanProgress;
            int count = Math.Clamp((int)Math.Ceiling(travelled / (radius / 4)), 1, 256);
            var samples = new List<Vector2>(count + 1);

            for (int i = 0; i <= count; i++)
                samples.Add(clampToPlayfield(head + slider.Path.PositionAt(spanProgress * i / count)));

            // The sampled path can alias an arbitrarily short reversal. Include every
            // vertex of the traversed polyline and every clipping corner. A repeat
            // retraces the same polyline, so one complete span includes its extrema.
            var path = new List<Vector2>();
            slider.Path.GetPathToProgress(path, 0, spanProgress);
            var extrema = new List<Vector2>(path.Count);
            if (path.Count > 0)
                extrema.Add(clampToPlayfield(head + path[0]));

            for (int i = 1; i < path.Count; i++)
            {
                Vector2 from = head + path[i - 1];
                Vector2 to = head + path[i];
                extrema.Add(clampToPlayfield(to));

                // Clamping a segment to the window is piecewise linear. Add the
                // breakpoints at all four bounds before taking its convex hull.
                float margin = OsuHitObject.OBJECT_RADIUS;
                addCrossing(from.X, to.X, -margin);
                addCrossing(from.X, to.X, OsuPlayfield.BASE_SIZE.X + margin);
                addCrossing(from.Y, to.Y, -margin);
                addCrossing(from.Y, to.Y, OsuPlayfield.BASE_SIZE.Y + margin);

                void addCrossing(float a, float b, float bound)
                {
                    if (a == b)
                        return;

                    float t = (bound - a) / (b - a);
                    if (t > 0 && t < 1)
                        extrema.Add(clampToPlayfield(Vector2.Lerp(from, to, t)));
                }
            }

            // The farthest-distance objective sees only the convex hull. Keep the
            // existing sample order for ordinary paths, adding exact extrema.
            samples.AddRange(convexHull(extrema));
            var ball = samples.ToArray();

            foreach (var point in ball)
            {
                trackingExtent = Math.Max(trackingExtent, (point - head).Length);
                if (ordinary == 1 && trackingExtent >= 2 * radius + follow + 0.05)
                    return 1;
            }

            trackingPath = ball;

            // The largest distance from the point to the ball, and the offset to the first position that far.
            // Stops early once the distance reaches the bound, since the point then cannot beat it.
            (double distance, Vector2 offset) farthest(Vector2 point, double bound)
            {
                double distance = 0;
                Vector2 offset = Vector2.Zero;

                foreach (var position in ball)
                {
                    double d = (position - point).Length;

                    if (d > distance)
                    {
                        distance = d;
                        offset = position - point;

                        if (distance >= bound)
                            break;
                    }
                }

                return (distance, offset);
            }

            Vector2 project(Vector2 point)
            {
                Vector2 offset = point - head;
                float length = offset.Length;
                return length <= radius ? point : head + offset * (float)(radius / length);
            }

            // The largest distance is convex in the cursor position, so a shrinking
            // pattern search inside the head converges to the best stationary point.
            Vector2 best = head;
            var (value, farthestOffset) = farthest(best, double.PositiveInfinity);
            double step = radius / 2;

            for (int iteration = 0; iteration < 48 && value > follow && step > 0.05; iteration++)
            {
                bool improved = false;

                // Also step straight towards the farthest point, the descent direction
                // whenever a single point determines the distance.
                Vector2 towards = farthestOffset;
                double distance = value;

                for (int direction = 0; direction <= 8; direction++)
                {
                    double angle = direction * Math.PI / 4;
                    Vector2 offset = direction == 8
                        ? towards * (float)(step / Math.Max(distance, 1e-6))
                        : new Vector2((float)(step * Math.Cos(angle)), (float)(step * Math.Sin(angle)));
                    Vector2 candidate = project(best + offset);
                    var (candidateValue, candidateOffset) = farthest(candidate, value);

                    if (candidateValue < value)
                    {
                        best = candidate;
                        value = candidateValue;
                        farthestOffset = candidateOffset;
                        improved = true;
                    }
                }

                if (!improved)
                    step /= 2;
            }

            // The usual lazy cursor starts at the centre and follows more tightly.
            // Compare its travel with the excursion actually forced on a stack,
            // instead of turning a marginal reach into a full-speed sweep.
            double excess = Math.Max(0, value - follow - 0.05);
            double allowance = radius + follow - radius * assumed_slider_radius / NORMALISED_RADIUS;
            double excursion = excess / (excess + allowance);
            return double.Lerp(excursion, DiffUtils.Smootherstep(excess, 0, radius), ordinary);
        }

        private static IEnumerable<Vector2> convexHull(List<Vector2> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToArray();
            if (sorted.Length <= 2)
                return sorted;

            var hull = new List<Vector2>();
            static double cross(Vector2 a, Vector2 b, Vector2 c) =>
                ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);

            foreach (var point in sorted)
            {
                while (hull.Count >= 2 && cross(hull[^2], hull[^1], point) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }

            int lower = hull.Count;
            for (int i = sorted.Length - 2; i >= 0; i--)
            {
                var point = sorted[i];
                while (hull.Count > lower && cross(hull[^2], hull[^1], point) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }

            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static Vector2 clampToPlayfield(Vector2 position)
        {
            // Leave room for the stack offset on objects along the edge.
            var margin = new Vector2(OsuHitObject.OBJECT_RADIUS);
            return Vector2.Clamp(position, -margin, OsuPlayfield.BASE_SIZE + margin);
        }

        private (Vector2 last, Vector2 lastLast) sliderAnglePoints(OsuDifficultyHitObject lastDifficultyObject, Vector2 lastLastCursorPosition)
        {
            Vector2 lastCursorPosition = getEndCursorPosition(lastDifficultyObject);

            if (lastDifficultyObject.BaseObject is Slider prevSlider && lastDifficultyObject.TravelDistance > 0)
            {
                OsuHitObject secondLastNestedObject = (OsuHitObject)prevSlider.NestedHitObjects[^2];
                lastLastCursorPosition = clampToPlayfield(secondLastNestedObject.StackedPosition);
            }

            return (lastCursorPosition, lastLastCursorPosition);
        }

        private const double angle_certain_leg = NORMALISED_RADIUS / 4.0;

        /// <summary>
        /// The angle at <paramref name="lastPosition"/>, or null when either leg is too short to have a direction.
        /// With a leg of no length the signs of zero products would decide it, so it would flip with the other leg's direction.
        /// </summary>
        private static (double? angle, float shortestLeg) calculateAngle(Vector2 currentPosition, Vector2 lastPosition, Vector2 lastLastPosition)
        {
            const float min_leg = 1e-3f;

            Vector2 v1 = lastLastPosition - lastPosition;
            Vector2 v2 = currentPosition - lastPosition;
            float shortestLeg = Math.Min(v1.Length, v2.Length);

            if (shortestLeg < min_leg)
                return (null, 0);

            float dot = Vector2.Dot(v1, v2);
            float det = v1.X * v2.Y - v1.Y * v2.X;

            return (Math.Abs(Math.Atan2(det, dot)), shortestLeg);
        }

        private Vector2 getEndCursorPosition(OsuDifficultyHitObject difficultyHitObject)
        {
            return difficultyHitObject.LazyEndPosition ?? difficultyHitObject.BaseObject.StackedPosition;
        }
    }
}
