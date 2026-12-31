// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Beatmaps.Legacy;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Legacy;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Difficulty.Skills;
using osu.Game.Rulesets.Osu.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    public class OsuDifficultyCalculator : DifficultyCalculator
    {
        private const int max_slider_control_points = 500;
        private const double max_slider_expected_distance = 10_000;
        private const double max_slider_duration = 30_000;
        private const double max_slider_estimated_ticks = 200;
        private const double coincident_start_time_epsilon = 1e-3;
        private const double memory_mod_ordering_margin = 1.05;

        private readonly IRulesetInfo targetRulesetInfo;
        private protected IRulesetInfo TargetRulesetInfo => targetRulesetInfo;
        private bool enforceMemoryModOrdering = true;

        public override int Version => 20261231;

        public OsuDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
            targetRulesetInfo = ruleset;
        }

        private protected virtual OsuDifficultyCalculator CreateReferenceCalculator()
            => new OsuDifficultyCalculator(targetRulesetInfo, WorkingBeatmap);

        // Treat Aspire/2B pathological sliders as hit circles before ApplyDefaults so neither
        // slider path evaluation nor nested tick generation runs on them. Normal ranked sliders
        // and gameplay beatmaps remain untouched.
        protected override IBeatmap CreatePlayableBeatmap(IRulesetInfo targetRuleset, Mod[] mods, CancellationToken cancellationToken)
        {
            IBeatmap? source = WorkingBeatmap.Beatmap;
            if (source == null || !tryFindAspireSliders(source, out bool[]? isAspire))
                return base.CreatePlayableBeatmap(targetRuleset, mods, cancellationToken);

            // Already-playable beatmaps (e.g. GameplayWorkingBeatmap) already have conversion,
            // defaults, and mods applied. Replace only the Aspire sliders in an isolated copy
            // without reconverting or double-applying mods.
            if (WorkingBeatmap is IAlreadyPlayableWorkingBeatmap { ModsAlreadyApplied: true } && source is OsuBeatmap osuSource)
                return createSanitizedPlayableBeatmap(osuSource, isAspire!, mods);

            // A source with requested mods still to apply is treated as raw: clone every object first
            // so conversion and mods never mutate live objects, then let the regular conversion run.
            IBeatmap sanitizedRaw = createSanitizedRawBeatmap(source, isAspire!);
            return new FlatWorkingBeatmap(sanitizedRaw).GetPlayableBeatmap(targetRuleset, mods, cancellationToken);
        }

        private static bool tryFindAspireSliders(IBeatmap source, out bool[]? isAspire)
        {
            isAspire = null;
            if (source.HitObjects.Count == 0)
                return false;

            var hitObjects = source.HitObjects;
            bool hasSlider = false;

            for (int i = 0; i < hitObjects.Count; i++)
            {
                if (hitObjects[i] is IHasPathWithRepeats)
                {
                    hasSlider = true;
                    break;
                }
            }

            if (!hasSlider)
                return false;

            double[] finiteTimes = new double[hitObjects.Count];
            int finiteCount = 0;

            for (int i = 0; i < hitObjects.Count; i++)
            {
                double startTime = hitObjects[i].StartTime;
                if (double.IsFinite(startTime))
                    finiteTimes[finiteCount++] = startTime;
            }

            Array.Sort(finiteTimes, 0, finiteCount);

            for (int i = 0; i < hitObjects.Count; i++)
            {
                var obj = hitObjects[i];
                if (obj is not IHasPathWithRepeats pathObj)
                    continue;

                if (!isAspireSlider(obj, pathObj, source, hasCoincidentStartTime(finiteTimes, finiteCount, obj.StartTime)))
                    continue;

                isAspire ??= new bool[hitObjects.Count];
                isAspire[i] = true;
            }

            return isAspire != null;
        }

        private static OsuBeatmap createSanitizedPlayableBeatmap(OsuBeatmap source, bool[] isAspire, Mod[] mods)
        {
            bool hidden = mods.Any(m => m is OsuModHidden);
            var clone = (OsuBeatmap)source.Clone();
            var copy = new List<OsuHitObject>(source.HitObjects.Count);

            for (int i = 0; i < source.HitObjects.Count; i++)
            {
                var original = source.HitObjects[i];

                if (!isAspire[i])
                {
                    copy.Add(clonePlayableOsuHitObject(original, clone));
                    continue;
                }

                var replacement = createCircleFromSlider(original);
                replacement.ApplyDefaults(clone.ControlPointInfo, clone.Difficulty);
                copyRuntimeState(original, replacement);
                replacement.TimeFadeIn = hidden ? hiddenCircleTimeFadeIn(original.TimePreempt) : original.TimeFadeIn;
                copy.Add(replacement);
            }

            clone.HitObjects = copy;
            return clone;
        }

        private static double hiddenCircleTimeFadeIn(double timePreempt)
        {
            double fadeIn = timePreempt * OsuModHidden.FADE_IN_DURATION_MULTIPLIER;
            return double.IsNaN(fadeIn) ? 0 : Math.Max(0, fadeIn);
        }

        private static OsuHitObject clonePlayableOsuHitObject(OsuHitObject original, IBeatmap target)
        {
            OsuHitObject clone;

            switch (original)
            {
                case Slider slider:
                    var sliderClone = new Slider
                    {
                        StartTime = slider.StartTime,
                        Samples = slider.Samples,
                        Path = slider.Path,
                        NodeSamples = slider.NodeSamples,
                        RepeatCount = slider.RepeatCount,
                        Position = slider.Position,
                        NewCombo = slider.NewCombo,
                        ComboOffset = slider.ComboOffset,
                        TickDistanceMultiplier = slider.TickDistanceMultiplier,
                        GenerateTicks = slider.GenerateTicks,
                        SliderVelocityMultiplier = slider.SliderVelocityMultiplier,
                        ClassicSliderJudgement = slider.ClassicSliderJudgement,
                        ClassicSliderBehaviour = slider.ClassicSliderBehaviour,
                        ScoreV2SliderBehaviour = slider.ScoreV2SliderBehaviour,
                        SnapDisappearance = slider.SnapDisappearance,
                        ClassicCompatibilityRequested = slider.ClassicCompatibilityRequested,
                    };
                    sliderClone.StackHeight = slider.StackHeight;
                    sliderClone.ApplyDefaults(target.ControlPointInfo, target.Difficulty);
                    clone = sliderClone;
                    break;

                case Spinner spinner:
                    var spinnerClone = new Spinner
                    {
                        StartTime = spinner.StartTime,
                        Samples = spinner.Samples,
                        Duration = spinner.Duration,
                        LegacyEndTime = spinner.LegacyEndTime,
                        Position = spinner.Position,
                        NewCombo = spinner.NewCombo,
                        ComboOffset = spinner.ComboOffset,
                        ClassicCompatibilityRequested = spinner.ClassicCompatibilityRequested,
                    };

                    if (spinner.LegacyScoreV1)
                        spinnerClone.ApplyLegacyScoreV1(target.ControlPointInfo, target.Difficulty);
                    else if (spinner.LegacyScoreV2)
                        spinnerClone.ApplyLegacyScoreV2(target.ControlPointInfo, target.Difficulty);
                    else
                        spinnerClone.ApplyDefaults(target.ControlPointInfo, target.Difficulty);

                    spinnerClone.ExclusiveLegacyInput = spinner.ExclusiveLegacyInput;
                    spinnerClone.ClassicSpinnerBehaviour = spinner.ClassicSpinnerBehaviour;
                    clone = spinnerClone;
                    break;

                case HitCircle circle:
                    var circleClone = new HitCircle
                    {
                        StartTime = circle.StartTime,
                        Samples = circle.Samples,
                        Position = circle.Position,
                        NewCombo = circle.NewCombo,
                        ComboOffset = circle.ComboOffset,
                        LegacyHoldEndTime = circle.LegacyHoldEndTime,
                        ClassicCompatibilityRequested = circle.ClassicCompatibilityRequested,
                    };
                    circleClone.ApplyDefaults(target.ControlPointInfo, target.Difficulty);
                    clone = circleClone;
                    break;

                default:
                    return original;
            }

            copyRuntimeState(original, clone);
            return clone;
        }

        private static void copyRuntimeState(OsuHitObject original, OsuHitObject clone)
        {
            clone.StackHeight = original.StackHeight;
            clone.Scale = original.Scale;
            clone.TimePreempt = original.TimePreempt;
            clone.TimeFadeIn = original.TimeFadeIn;
        }

        private static IBeatmap createSanitizedRawBeatmap(IBeatmap source, bool[] isAspire)
        {
            var hitObjects = source.HitObjects;

            if (source is OsuBeatmap osuBeatmap)
            {
                var copy = new List<OsuHitObject>(hitObjects.Count);
                for (int i = 0; i < hitObjects.Count; i++)
                    copy.Add(isAspire[i] ? createCircleFromSlider(hitObjects[i]) : cloneRawOsuHitObject(osuBeatmap.HitObjects[i]));

                var clone = (OsuBeatmap)osuBeatmap.Clone();
                clone.HitObjects = copy;
                return clone;
            }

            var genericCopy = new List<HitObject>(hitObjects.Count);
            for (int i = 0; i < hitObjects.Count; i++)
            {
                if (isAspire[i])
                    genericCopy.Add(createCircleFromSlider(hitObjects[i]));
                else if (hitObjects[i] is OsuHitObject osuObj)
                    genericCopy.Add(cloneRawOsuHitObject(osuObj));
                else
                    genericCopy.Add(hitObjects[i]);
            }

            if (source is Beatmap baseBeatmap)
            {
                var clone = (Beatmap)baseBeatmap.Clone();
                clone.HitObjects = genericCopy;
                return clone;
            }

            return new Beatmap
            {
                BeatmapInfo = source.BeatmapInfo,
                Difficulty = source.Difficulty.Clone(),
                ControlPointInfo = source.ControlPointInfo,
                Breaks = source.Breaks,
                HitObjects = genericCopy,
                AudioLeadIn = source.AudioLeadIn,
                StackLeniency = source.StackLeniency,
                SpecialStyle = source.SpecialStyle,
                LetterboxInBreaks = source.LetterboxInBreaks,
                WidescreenStoryboard = source.WidescreenStoryboard,
                EpilepsyWarning = source.EpilepsyWarning,
                SamplesMatchPlaybackRate = source.SamplesMatchPlaybackRate,
                DistanceSpacing = source.DistanceSpacing,
                GridSize = source.GridSize,
                TimelineZoom = source.TimelineZoom,
                Countdown = source.Countdown,
                CountdownOffset = source.CountdownOffset,
                Bookmarks = source.Bookmarks,
                SliderVelocityPresets = source.SliderVelocityPresets,
                BeatmapVersion = source.BeatmapVersion,
            };
        }

        private static OsuHitObject cloneRawOsuHitObject(OsuHitObject original)
        {
            switch (original)
            {
                case Slider slider:
                    return new Slider
                    {
                        StartTime = slider.StartTime,
                        Samples = slider.Samples,
                        Path = slider.Path,
                        NodeSamples = slider.NodeSamples,
                        RepeatCount = slider.RepeatCount,
                        Position = slider.Position,
                        NewCombo = slider.NewCombo,
                        ComboOffset = slider.ComboOffset,
                        TickDistanceMultiplier = slider.TickDistanceMultiplier,
                        GenerateTicks = slider.GenerateTicks,
                        SliderVelocityMultiplier = slider.SliderVelocityMultiplier,
                        ClassicSliderJudgement = slider.ClassicSliderJudgement,
                    };

                case Spinner spinner:
                    return new Spinner
                    {
                        StartTime = spinner.StartTime,
                        Samples = spinner.Samples,
                        EndTime = spinner.EndTime,
                        LegacyEndTime = spinner.LegacyEndTime,
                        Position = spinner.Position,
                        NewCombo = spinner.NewCombo,
                        ComboOffset = spinner.ComboOffset,
                    };

                case HitCircle circle:
                    return new HitCircle
                    {
                        StartTime = circle.StartTime,
                        Samples = circle.Samples,
                        Position = circle.Position,
                        NewCombo = circle.NewCombo,
                        ComboOffset = circle.ComboOffset,
                        LegacyHoldEndTime = circle.LegacyHoldEndTime,
                    };

                default:
                    return original;
            }
        }

        private static bool hasCoincidentStartTime(double[] sortedTimes, int count, double startTime)
        {
            if (!double.IsFinite(startTime))
                return false;

            int index = Array.BinarySearch(sortedTimes, 0, count, startTime);
            if (index < 0)
                return false;

            return (index > 0 && Math.Abs(startTime - sortedTimes[index - 1]) < coincident_start_time_epsilon)
                   || (index + 1 < count && Math.Abs(sortedTimes[index + 1] - startTime) < coincident_start_time_epsilon);
        }

        private static bool isAspireSlider(HitObject obj, IHasPathWithRepeats pathObj, IBeatmap beatmap, bool sharesStartTime)
        {
            if (sharesStartTime || !double.IsFinite(obj.StartTime))
                return true;

            SliderPath? path = pathObj.Path;
            if (path == null || path.ControlPoints.Count > max_slider_control_points)
                return true;

            double? expectedDistance = path.ExpectedDistance.Value;
            if (expectedDistance is double distance && (!double.IsFinite(distance) || distance < 0 || distance > max_slider_expected_distance))
                return true;

            if (pathObj.RepeatCount < 0)
                return true;

            TimingControlPoint timingPoint = beatmap.ControlPointInfo.TimingPointAt(obj.StartTime);
            double beatLength = timingPoint.LegacyBeatLength ?? timingPoint.BeatLength;
            if (!double.IsFinite(beatLength) || beatLength <= 0)
                return true;

            if (expectedDistance is double validLength && validLength > 0)
            {
                double adjustedBeatLength = obj is IHasSliderVelocity sliderVelocity
                    ? LegacyRulesetExtensions.GetPrecisionAdjustedBeatLength(sliderVelocity, timingPoint, OsuRuleset.SHORT_NAME)
                    : beatLength;
                double velocity = OsuHitObject.BASE_SCORING_DISTANCE * beatmap.Difficulty.SliderMultiplier / adjustedBeatLength;
                double spanCount = (double)pathObj.RepeatCount + 1;
                double duration = validLength / velocity * spanCount;

                if (!double.IsFinite(velocity) || velocity <= 0 || !double.IsFinite(duration) || duration <= 0 || duration > max_slider_duration)
                    return true;

                bool generateTicks = (obj as IHasGenerateTicks)?.GenerateTicks ?? true;
                if (generateTicks && beatmap.Difficulty.SliderTickRate > 0)
                {
                    double tickDistanceMultiplier = obj is Slider osuSlider
                        ? osuSlider.TickDistanceMultiplier
                        : beatmap.BeatmapVersion < 8 && beatmap.ControlPointInfo is LegacyControlPointInfo legacyControlPoints
                            ? 1f / legacyControlPoints.DifficultyPointAt(obj.StartTime).SliderVelocity
                            : 1;
                    double scoringDistance = velocity * beatLength;
                    double tickDistance = scoringDistance / beatmap.Difficulty.SliderTickRate * tickDistanceMultiplier;

                    if (!double.IsFinite(tickDistance) || tickDistance <= 0)
                        return true;

                    double estimatedTicks = Math.Floor(validLength / tickDistance) * spanCount;
                    if (!double.IsFinite(estimatedTicks) || estimatedTicks > max_slider_estimated_ticks)
                        return true;
                }
            }

            return false;
        }

        private static HitCircle createCircleFromSlider(HitObject slider)
        {
            var positionData = slider as IHasPosition;
            var comboData = slider as IHasCombo;

            return new HitCircle
            {
                StartTime = slider.StartTime,
                Samples = slider.Samples,
                Position = positionData?.Position ?? Vector2.Zero,
                NewCombo = comboData?.NewCombo ?? false,
                ComboOffset = comboData?.ComboOffset ?? 0,
            };
        }

        protected override Mod CreatePlayableMod(Mod mod) =>
            mod is OsuModDifficultyAdjust adjust ? CreateDifficultyAdjust(adjust) : base.CreatePlayableMod(mod);

        // Extended limits remain available in gameplay. Use the same bounded copy for difficulty and pp.
        internal static OsuModDifficultyAdjust CreateDifficultyAdjust(OsuModDifficultyAdjust source)
        {
            var adjust = (OsuModDifficultyAdjust)source.DeepClone();

            if (adjust.CircleSize.Value is float cs)
                adjust.CircleSize.Value = Math.Clamp(cs, 0, 10);
            if (adjust.OverallDifficulty.Value is float od)
                adjust.OverallDifficulty.Value = Math.Clamp(od, 0, 10);
            if (adjust.ApproachRate.Value is float ar)
                adjust.ApproachRate.Value = Math.Clamp(ar, 0, 11);

            return adjust;
        }

        private List<DifficultyHitObject>? relaxObjects;

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            var attributes = createAttributes(beatmap, mods, skills);

            // CalculateTimed shares the source across prefixes. Solve a prefix only if
            // its route is actually requested, without reading any later objects.
            if (relaxObjects is { Count: > 0 } source && skills.OfType<Relax>().Any())
            {
                int length = beatmap.HitObjects.Count(requiresInput) - 1;
                if (length <= 0)
                    return attributes;

                attributes.PendingRelaxMotion = new Lazy<double[]>(() => RelaxRoute.Calculate(source.Take(length).Cast<OsuDifficultyHitObject>().ToArray()));

                if (mods.Any(m => m is OsuModTouchDevice))
                    attributes.RelaxTouchMotion = RelaxRoute.TouchMotion(source.Take(length).Cast<OsuDifficultyHitObject>().ToArray());
            }

            // Thinned difficulties rate scores with misses (see OsuThinning). Relax rates misses by its own route.
            if (!mods.Any(m => m is OsuModRelax))
            {
                // CalculateTimed passes a list that keeps growing; read only the objects of this prefix.
                var objects = beatmap.HitObjects;
                int length = objects.Count;
                int[] keep = OsuThinning.KeptCounts(attributes.HitCircleCount + attributes.SliderCount);

                if (keep.Length > 0)
                {
                    attributes.PendingThinnedCounts = keep;
                    attributes.PendingThinnedDifficulty = keep.Select(k => new Lazy<OsuDifficultyAttributes>(() => calculateThinned(beatmap, objects.Take(length), mods, k))).ToArray();
                }
            }

            if (enforceMemoryModOrdering && beatmap is not ProgressiveCalculationBeatmap)
                applyMemoryModOrdering(attributes, mods);

            return attributes;
        }

        public override List<TimedDifficultyAttributes> CalculateTimed(IEnumerable<Mod> mods, CancellationToken cancellationToken = default)
        {
            Mod[] modArray = mods as Mod[] ?? mods.ToArray();
            var timed = base.CalculateTimed(modArray, cancellationToken);

            if (!enforceMemoryModOrdering || timed.Count == 0)
                return timed;

            Mod[] playableMods = modArray.Select(CreatePlayableMod).ToArray();
            Mod[]? referenceMods = buildMemoryReferenceMods(playableMods, out bool recurse);
            if (referenceMods == null)
                return timed;

            var referenceCalculator = CreateReferenceCalculator();
            referenceCalculator.enforceMemoryModOrdering = recurse;
            var referenceTimed = referenceCalculator.CalculateTimed(referenceMods, cancellationToken);
            if (referenceTimed.Count == 0)
                return timed;

            for (int i = 0; i < timed.Count; i++)
            {
                var current = (OsuDifficultyAttributes)timed[i].Attributes;
                var reference = (OsuDifficultyAttributes)referenceTimed[Math.Min(i, referenceTimed.Count - 1)].Attributes;
                applyMemoryModOrderingFromReference(current, playableMods, reference, referenceMods);
            }

            return timed;
        }

        // Enforce BL > FL+EZ+HD > FL+HD > FL on both StarRating and SS PP when standard visual
        // memory mods are active. The recursion is strictly downward and terminates within 3 levels.
        private void applyMemoryModOrdering(OsuDifficultyAttributes attributes, Mod[] mods)
        {
            Mod[]? referenceMods = buildMemoryReferenceMods(mods, out bool recurse);
            if (referenceMods == null)
                return;

            var referenceCalculator = CreateReferenceCalculator();
            referenceCalculator.enforceMemoryModOrdering = recurse;
            var reference = (OsuDifficultyAttributes)referenceCalculator.Calculate(referenceMods);

            applyMemoryModOrderingFromReference(attributes, mods, reference, referenceMods);
        }

        private void applyMemoryModOrderingFromReference(OsuDifficultyAttributes attributes, Mod[] mods, OsuDifficultyAttributes reference, Mod[] referenceMods)
        {
            if (reference.StarRating <= 0 || reference.FlashlightDifficulty is not > 0)
                return;

            bool useRelaxSkill = this is OsuModSpecificDifficultyCalculator;
            double referencePp = calculateSyntheticPerfectPp(reference, referenceMods, useRelaxSkill);
            if (referencePp <= 0)
                return;

            double targetSr = reference.StarRating * memory_mod_ordering_margin;
            double targetPp = referencePp * memory_mod_ordering_margin;

            double currentFl = attributes.FlashlightDifficulty ?? 0;
            double currentSr = starRatingWithFlashlight(attributes, currentFl);
            double currentPp = calculateSyntheticPerfectPp(attributes, mods, useRelaxSkill);

            if (currentSr >= targetSr && currentPp >= targetPp)
                return;

            double low = currentFl;
            double high = Math.Max(reference.FlashlightDifficulty.Value * memory_mod_ordering_margin, Math.Max(1, low));
            double? originalFl = attributes.FlashlightDifficulty;

            while (high < 1e4)
            {
                attributes.FlashlightDifficulty = high;
                if (starRatingWithFlashlight(attributes, high) >= targetSr
                    && calculateSyntheticPerfectPp(attributes, mods, useRelaxSkill) >= targetPp)
                    break;

                low = high;
                high *= 2;
            }

            if (high >= 1e4)
            {
                attributes.FlashlightDifficulty = originalFl;
                return;
            }

            for (int i = 0; i < 40; i++)
            {
                double mid = (low + high) / 2;
                attributes.FlashlightDifficulty = mid;
                if (starRatingWithFlashlight(attributes, mid) >= targetSr
                    && calculateSyntheticPerfectPp(attributes, mods, useRelaxSkill) >= targetPp)
                    high = mid;
                else
                    low = mid;
            }

            attributes.FlashlightDifficulty = high;
            attributes.StarRating = starRatingWithFlashlight(attributes, high);
        }

        private static Mod[]? buildMemoryReferenceMods(Mod[] mods, out bool recurse)
        {
            recurse = false;

            bool hasBlinds = mods.Any(m => m is OsuModBlinds);
            bool hasStandardHidden = mods.OfType<OsuModHidden>().Any(m => !m.OnlyFadeApproachCircles.Value);
            bool hasEasy = mods.Any(m => m is OsuModEasy);
            bool hasHardRock = mods.Any(m => m is OsuModHardRock);
            bool hasDefaultFlashlight = mods.OfType<OsuModFlashlight>().Any(m => m.SizeMultiplier.Value <= 1.0f && m.ComboBasedSize.Value);

            if (hasBlinds)
            {
                var list = mods.Where(m => m is not OsuModBlinds).Select(m => m.DeepClone()).ToList();

                if (!list.OfType<OsuModFlashlight>().Any())
                    list.Add(new OsuModFlashlight());

                if (!hasStandardHidden)
                {
                    list.RemoveAll(m => m is OsuModHidden);
                    list.Add(new OsuModHidden());
                }

                if (!hasEasy && !hasHardRock)
                    list.Add(new OsuModEasy());

                recurse = true;
                return list.ToArray();
            }

            if (hasDefaultFlashlight && hasStandardHidden && hasEasy)
            {
                recurse = true;
                return mods.Where(m => m is not OsuModEasy).Select(m => m.DeepClone()).ToArray();
            }

            if (hasDefaultFlashlight && hasStandardHidden && !hasEasy)
            {
                recurse = false;
                return mods.Where(m => m is not OsuModHidden { OnlyFadeApproachCircles.Value: false }).Select(m => m.DeepClone()).ToArray();
            }

            return null;
        }

        private double starRatingWithFlashlight(OsuDifficultyAttributes attributes, double flashlightRating)
        {
            double baseAimPerformance = OsuPerformanceCalculator.DifficultyToPerformance(attributes.AimDifficulty);
            double baseSpeedPerformance = HarmonicSkill.DifficultyToPerformance(attributes.SpeedDifficulty);
            double baseReadingPerformance = HarmonicSkill.DifficultyToPerformance(attributes.ReadingDifficulty);
            double baseFlashlightPerformance = flashlightRating > 0 ? Flashlight.DifficultyToPerformance(flashlightRating) : 0;
            double baseCognitionPerformance = SumCognitionDifficulty(baseReadingPerformance, baseFlashlightPerformance);
            double basePerformance = DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, baseAimPerformance, baseSpeedPerformance, baseCognitionPerformance);
            return calculateStarRating(basePerformance);
        }

        private double calculateSyntheticPerfectPp(OsuDifficultyAttributes attributes, Mod[] mods, bool useRelaxSkill)
        {
            int totalHits = attributes.HitCircleCount + attributes.SliderCount + attributes.SpinnerCount;
            if (totalHits <= 0)
                return 0;

            var rulesetInfo = WorkingBeatmap.BeatmapInfo.Ruleset as RulesetInfo ?? targetRulesetInfo as RulesetInfo ?? new OsuRuleset().RulesetInfo;
            var info = new BeatmapInfo
            {
                Ruleset = rulesetInfo,
                Difficulty = new BeatmapDifficulty(WorkingBeatmap.Beatmap.Difficulty),
            };
            var score = new ScoreInfo(info, rulesetInfo)
            {
                Mods = mods,
                MaxCombo = attributes.MaxCombo,
                Accuracy = 1,
                Statistics =
                {
                    [HitResult.Great] = totalHits,
                    [HitResult.SliderTailHit] = attributes.SliderCount,
                },
            };

            return new OsuPerformanceCalculation(score, mods, attributes, useRelaxSkill).Calculate().Total;
        }

        /// <summary>
        /// The difficulty of <paramref name="beatmap"/> with only <paramref name="keep"/> of its circles and sliders, spread evenly.
        /// </summary>
        private OsuDifficultyAttributes calculateThinned(IBeatmap beatmap, IEnumerable<HitObject> objects, Mod[] mods, int keep)
        {
            var thinned = new ProgressiveCalculationBeatmap(beatmap);
            thinned.HitObjects.AddRange(OsuThinning.Thin(objects, keep));

            var skills = CreateSkills(thinned, mods);

            // The retained objects already have the modded preempt from the original map.
            // Extract their original combo extensions instead of recomputing them on the subset.
            Dictionary<HitObject, double>? originalExtensions = null;
            if (mods.Any(m => m is OsuModFreezeFrame))
            {
                double[] extensions = OsuModFreezeFrame.PreemptExtensions(beatmap);
                originalExtensions = beatmap.HitObjects.Select((h, i) => (h, extension: extensions[i]))
                                            .ToDictionary(p => p.h, p => p.extension);
            }

            foreach (var hitObject in SortObjects(createDifficultyHitObjects(thinned, mods, originalExtensions)))
            {
                foreach (var skill in skills)
                    skill.Process(hitObject);
            }

            return createAttributes(thinned, mods, skills, false);
        }

        private OsuDifficultyAttributes createAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills, bool includeLegacyScore = true)
        {
            var aim = skills.OfType<IAimSkill>().Single(a => a.IncludeSliders);
            var aimWithoutSliders = skills.OfType<IAimSkill>().Single(a => !a.IncludeSliders);
            var speed = skills.OfType<Speed>().Single();
            var flashlight = skills.OfType<Flashlight>().SingleOrDefault();
            var reading = skills.OfType<Reading>().Single();

            if (beatmap.HitObjects.Count == 0)
            {
                return new OsuDifficultyAttributes
                {
                    Mods = mods,
                    FlashlightDifficulty = flashlight != null ? 0 : null,
                };
            }

            double aimDifficultyValue = aim.DifficultyValue();
            double aimNoSlidersDifficultyValue = aimWithoutSliders.DifficultyValue();
            double speedDifficultyValue = speed.DifficultyValue();
            double readingDifficultyValue = reading.DifficultyValue();

            double aimDifficultStrainCount = aim.CountTopWeightedStrains(aimDifficultyValue);
            double speedDifficultStrainCount = speed.CountTopWeightedObjectDifficulties(speedDifficultyValue);
            double readingDifficultNoteCount = reading.CountTopWeightedObjectDifficulties(readingDifficultyValue);

            double speedNotes = speed.RelevantObjectCount();

            double aimNoSlidersTopWeightedSliderCount = aimWithoutSliders.CountTopWeightedSliders(aimNoSlidersDifficultyValue);
            double aimNoSlidersDifficultStrainCount = aimWithoutSliders.CountTopWeightedStrains(aimNoSlidersDifficultyValue);

            double aimTopWeightedSliderFactor = aimNoSlidersTopWeightedSliderCount / Math.Max(1, aimNoSlidersDifficultStrainCount - aimNoSlidersTopWeightedSliderCount);

            double speedTopWeightedSliderCount = speed.CountTopWeightedSliders(speedDifficultyValue);
            double speedTopWeightedSliderFactor = speedTopWeightedSliderCount / Math.Max(1, speedDifficultStrainCount - speedTopWeightedSliderCount);

            double difficultSliders = aim.GetDifficultSliders();

            int hitCircleCount = beatmap.HitObjects.Count(h => h is HitCircle);
            int sliderCount = beatmap.HitObjects.Count(h => h is Slider);
            int spinnerCount = beatmap.HitObjects.Count(h => h is Spinner);

            int totalHits = beatmap.HitObjects.Count;

            double aimRating = calculateAimDifficultyRating(aimDifficultyValue);
            double aimNoSlidersRating = calculateAimDifficultyRating(aimNoSlidersDifficultyValue);

            double sliderFactor = aimDifficultyValue > 0
                ? aimNoSlidersRating / aimRating
                : 1;

            // Dropping a slider must never increase aim pp, in any mode.
            sliderFactor = Math.Min(1, sliderFactor);

            double speedRating = calculateDifficultyRating(speedDifficultyValue);
            double readingRating = calculateDifficultyRating(readingDifficultyValue);

            double? flashlightRating = null;

            if (flashlight is not null)
                flashlightRating = calculateDifficultyRating(flashlight.DifficultyValue(aim.MovementCount));

            // Thinned difficulties rate scores with no legacy total score, so they skip the legacy score simulation.
            double sliderNestedScorePerObject = includeLegacyScore ? LegacyScoreUtils.CalculateNestedScorePerObject(beatmap, totalHits) : 0;
            double legacyScoreBaseMultiplier = includeLegacyScore ? LegacyScoreUtils.CalculateDifficultyPeppyStars(WorkingBeatmap.Beatmap) : 0;
            double maximumLegacyComboScore = includeLegacyScore ? new OsuLegacyScoreSimulator().Simulate(WorkingBeatmap, beatmap).ComboScore : 0;

            double baseAimPerformance = OsuPerformanceCalculator.DifficultyToPerformance(aimRating);
            double baseSpeedPerformance = HarmonicSkill.DifficultyToPerformance(speedRating);
            double baseReadingPerformance = HarmonicSkill.DifficultyToPerformance(readingRating);

            double baseFlashlightPerformance = flashlightRating != null
                ? Flashlight.DifficultyToPerformance(flashlightRating.Value)
                : 0.0;

            double baseCognitionPerformance = SumCognitionDifficulty(baseReadingPerformance, baseFlashlightPerformance);

            double basePerformance = DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, baseAimPerformance, baseSpeedPerformance, baseCognitionPerformance);

            double starRating = calculateStarRating(basePerformance);

            OsuDifficultyAttributes attributes = new OsuDifficultyAttributes
            {
                StarRating = starRating,
                Mods = mods,
                AimDifficulty = aimRating,
                AimDifficultSliderCount = difficultSliders,
                SpeedDifficulty = speedRating,
                SpeedNoteCount = speedNotes,
                FlashlightDifficulty = flashlightRating,
                ReadingDifficulty = readingRating,
                SliderFactor = sliderFactor,
                AimDifficultStrainCount = aimDifficultStrainCount,
                SpeedDifficultStrainCount = speedDifficultStrainCount,
                ReadingDifficultNoteCount = readingDifficultNoteCount,
                AimTopWeightedSliderFactor = aimTopWeightedSliderFactor,
                SpeedTopWeightedSliderFactor = speedTopWeightedSliderFactor,
                MaxCombo = beatmap.GetMaxCombo(),
                HitCircleCount = hitCircleCount,
                SliderCount = sliderCount,
                SpinnerCount = spinnerCount,
                AutoSpinnerCount = totalHits - beatmap.HitObjects.Count(requiresInput),
                AimMovementCount = aim is Aim ? aim.MovementCount : null,
                NestedScorePerObject = sliderNestedScorePerObject,
                LegacyScoreBaseMultiplier = legacyScoreBaseMultiplier,
                MaximumLegacyComboScore = maximumLegacyComboScore,
                RelaxMovementCount = aim is Relax ? aim.MovementCount : null,
                RelaxWindDownBonusFraction = (aim as Relax)?.WindDownBonusFraction,
            };

            return attributes;
        }

        public static double SumCognitionDifficulty(double reading, double flashlight)
        {
            if (reading <= 0)
                return flashlight;

            if (flashlight <= 0)
                return reading;

            // Nerf flashlight value in cognition sum when reading is greater than flashlight
            return DiffUtils.Norm(OsuPerformanceCalculator.PERFORMANCE_NORM_EXPONENT, reading, flashlight * Math.Clamp(flashlight / reading, 0.25, 1.0));
        }

        private double calculateAimDifficultyRating(double difficultyValue) => DiffUtils.Pow(difficultyValue, 0.63) * 0.02275;

        private double calculateDifficultyRating(double difficultyValue) => Math.Sqrt(difficultyValue) * 0.0675;

        private double calculateStarRating(double basePerformance)
        {
            return Math.Cbrt(basePerformance * OsuPerformanceCalculator.PERFORMANCE_BASE_MULTIPLIER);
        }

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            var objects = createDifficultyHitObjects(beatmap, mods);
            relaxObjects = mods.Any(m => m is OsuModRelax) ? objects : null;
            return objects;
        }

        private static bool requiresInput(HitObject obj) => obj is not Spinner { IsAutoCompleted: true };

        private List<DifficultyHitObject> createDifficultyHitObjects(IBeatmap beatmap, Mod[] mods, IReadOnlyDictionary<HitObject, double>? originalExtensions = null)
        {
            List<DifficultyHitObject> objects = new List<DifficultyHitObject>(beatmap.HitObjects.Count);

            double clockRate = ModUtils.CalculateRateWithMods(mods);
            bool relax = mods.Any(m => m is OsuModRelax);

            // Wind Up and Wind Down change the rate over the beatmap. Time every object as it is played,
            // and give each the rate at its start. The ramp is incompatible with every other rate mod.
            var ramp = mods.OfType<ModTimeRamp>().FirstOrDefault();

            // Freeze Frame lengthens the preempt of every object by the time since its combo started. Keep that apart,
            // so the extra time on screen counts only towards reading and the approach rate stays the beatmap's.
            double[]? freezeFrameExtensions = originalExtensions == null && mods.Any(m => m is OsuModFreezeFrame) ? OsuModFreezeFrame.PreemptExtensions(beatmap) : null;

            // Keep original indices for Freeze Frame and original timestamps for the gap across skipped spinners.
            var hits = beatmap.HitObjects;

            int nextIndex(int index)
            {
                index++;
                while (index < hits.Count && !requiresInput(hits[index]))
                    index++;

                return index;
            }

            int previous = nextIndex(-1);
            for (int i = nextIndex(previous); i < hits.Count;)
            {
                int following = nextIndex(i);
                var next = following < hits.Count ? (OsuHitObject)hits[following] : null;
                var current = ramp == null
                    ? new OsuDifficultyHitObject(hits[i], hits[previous], clockRate, objects, objects.Count, next)
                    : new OsuDifficultyHitObject(hits[i], hits[previous], ramp.ApplyToRate(hits[i].StartTime), ramp.ToPlayTime, objects, objects.Count, next);
                if (originalExtensions != null)
                    current.FreezeFrameExtension = originalExtensions[hits[i]];
                else if (freezeFrameExtensions != null)
                    current.FreezeFrameExtension = freezeFrameExtensions[i];

                current.CalculateOverlapFlow();

                objects.Add(current);
                previous = i;
                i = following;
            }

            if (relax)
                OsuDifficultyHitObject.CalculateRelaxTiming(objects);

            if (TouchModel.AppliesTo(mods))
                TouchModel.Apply(objects.Cast<OsuDifficultyHitObject>().ToList());

            return objects;
        }

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods)
        {
            var skills = new List<Skill>
            {
                CreateAimSkill(mods, true),
                CreateAimSkill(mods, false),
                new Speed(mods),
                new Reading(mods)
            };

            if (mods.Any(h => h is OsuModFlashlight))
                skills.Add(new Flashlight(mods, beatmap.HitObjects.Count(requiresInput)));

            return skills.ToArray();
        }

        private protected virtual Skill CreateAimSkill(Mod[] mods, bool includeSliders) => new Aim(mods, includeSliders);

        protected override Mod[] DifficultyAdjustmentMods => new Mod[]
        {
            new OsuModTouchDevice(),
            new OsuModDoubleTime(),
            new OsuModHalfTime(),
            new OsuModEasy(),
            new OsuModHardRock(),
            new OsuModFlashlight(),
            new OsuModHidden(),
        };
    }
}
