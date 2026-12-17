// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    public class OsuDifficultyAttributes : DifficultyAttributes
    {
        /// <summary>
        /// The difficulty corresponding to the aim skill.
        /// </summary>
        [JsonProperty("aim_difficulty")]
        public double AimDifficulty { get; set; }

        /// <summary>
        /// The number of <see cref="Slider"/>s weighted by difficulty.
        /// </summary>
        [JsonProperty("aim_difficult_slider_count")]
        public double AimDifficultSliderCount { get; set; }

        /// <summary>
        /// The difficulty corresponding to the speed skill.
        /// </summary>
        [JsonProperty("speed_difficulty")]
        public double SpeedDifficulty { get; set; }

        /// <summary>
        /// The number of clickable objects weighted by difficulty.
        /// Related to <see cref="SpeedDifficulty"/>
        /// </summary>
        [JsonProperty("speed_note_count")]
        public double SpeedNoteCount { get; set; }

        /// <summary>
        /// The difficulty corresponding to the flashlight skill.
        /// </summary>
        [JsonProperty("flashlight_difficulty", NullValueHandling = NullValueHandling.Ignore)]
        public double? FlashlightDifficulty { get; set; }

        /// <summary>
        /// The difficulty corresponding to the reading skill.
        /// </summary>
        [JsonProperty("reading_difficulty")]
        public double ReadingDifficulty { get; set; }

        /// <summary>
        /// Describes how much of <see cref="AimDifficulty"/> is contributed to by hitcircles or sliders.
        /// A value closer to 1.0 indicates most of <see cref="AimDifficulty"/> is contributed by hitcircles.
        /// A value closer to 0.0 indicates most of <see cref="AimDifficulty"/> is contributed by sliders.
        /// </summary>
        [JsonProperty("slider_factor")]
        public double SliderFactor { get; set; }

        /// <summary>
        /// Describes how much of <see cref="AimDifficultStrainCount"/> is contributed to by hitcircles or sliders
        /// A value closer to 0.0 indicates most of <see cref="AimDifficultStrainCount"/> is contributed by hitcircles
        /// A value closer to Infinity indicates most of <see cref="AimDifficultStrainCount"/> is contributed by sliders
        /// </summary>
        [JsonProperty("aim_top_weighted_slider_factor")]
        public double AimTopWeightedSliderFactor { get; set; }

        /// <summary>
        /// Describes how much of <see cref="SpeedDifficultStrainCount"/> is contributed to by hitcircles or sliders
        /// A value closer to 0.0 indicates most of <see cref="SpeedDifficultStrainCount"/> is contributed by hitcircles
        /// A value closer to Infinity indicates most of <see cref="SpeedDifficultStrainCount"/> is contributed by sliders
        /// </summary>
        [JsonProperty("speed_top_weighted_slider_factor")]
        public double SpeedTopWeightedSliderFactor { get; set; }

        [JsonProperty("aim_difficult_strain_count")]
        public double AimDifficultStrainCount { get; set; }

        [JsonProperty("speed_difficult_strain_count")]
        public double SpeedDifficultStrainCount { get; set; }

        [JsonProperty("reading_difficult_note_count")]
        public double ReadingDifficultNoteCount { get; set; }

        [JsonProperty("nested_score_per_object")]
        public double NestedScorePerObject { get; set; }

        [JsonProperty("legacy_score_base_multiplier")]
        public double LegacyScoreBaseMultiplier { get; set; }

        [JsonProperty("maximum_legacy_combo_score")]
        public double MaximumLegacyComboScore { get; set; }

        /// <summary>
        /// The number of hitcircles in the beatmap.
        /// </summary>
        public int HitCircleCount { get; set; }

        /// <summary>
        /// The number of sliders in the beatmap.
        /// </summary>
        public int SliderCount { get; set; }

        /// <summary>
        /// The number of spinners in the beatmap.
        /// </summary>
        public int SpinnerCount { get; set; }

        private double[]? relaxMotionCurve;

        /// <summary>
        /// Miss-count / remaining motion pairs followed by the two sampled late-hit savings curves.
        /// </summary>
        [JsonProperty("relax_motion_curve", NullValueHandling = NullValueHandling.Ignore)]
        public double[]? RelaxMotionCurve
        {
            get => PendingRelaxMotion?.Value ?? relaxMotionCurve;
            set
            {
                PendingRelaxMotion = null;
                relaxMotionCurve = value;
            }
        }

        internal Lazy<double[]>? PendingRelaxMotion { private get; set; }

        /// <summary>
        /// The number of objects Relax has to move the cursor for, each weighted by how much movement it requires.
        /// Objects hit with the cursor parked, such as stacks, do not count towards length.
        /// </summary>
        [JsonProperty("relax_movement_count", NullValueHandling = NullValueHandling.Ignore)]
        public double? RelaxMovementCount { get; set; }

        /// <summary>
        /// For Relax with Touch Device, the head-to-head motion two fingers need as a fraction of one cursor's.
        /// </summary>
        [JsonProperty("relax_touch_motion", NullValueHandling = NullValueHandling.Ignore)]
        public double? RelaxTouchMotion { get; set; }

        // Kept well clear of upstream attribute IDs.
        private const int attrib_id_relax_motion_length = 2050;
        private const int attrib_id_relax_motion_start = 2051;
        private const int attrib_id_relax_movement_count = 2099;

        // The motion curve takes up to 2 * RelaxRoute.MAX_POINTS + RelaxRoute.TIMING_SIZE IDs from 2051, ending at 2098.
        private const int attrib_id_relax_touch_motion = 2100;

        public override IEnumerable<(int attributeId, object value)> ToDatabaseAttributes()
        {
            foreach (var v in base.ToDatabaseAttributes())
                yield return v;

            yield return (ATTRIB_ID_AIM, AimDifficulty);
            yield return (ATTRIB_ID_SPEED, SpeedDifficulty);
            yield return (ATTRIB_ID_READING, ReadingDifficulty);
            yield return (ATTRIB_ID_DIFFICULTY, StarRating);

            if (FlashlightDifficulty != null)
                yield return (ATTRIB_ID_FLASHLIGHT, FlashlightDifficulty);

            yield return (ATTRIB_ID_SLIDER_FACTOR, SliderFactor);

            yield return (ATTRIB_ID_AIM_DIFFICULT_STRAIN_COUNT, AimDifficultStrainCount);
            yield return (ATTRIB_ID_SPEED_DIFFICULT_STRAIN_COUNT, SpeedDifficultStrainCount);
            yield return (ATTRIB_ID_SPEED_NOTE_COUNT, SpeedNoteCount);
            yield return (ATTRIB_ID_AIM_DIFFICULT_SLIDER_COUNT, AimDifficultSliderCount);
            yield return (ATTRIB_ID_AIM_TOP_WEIGHTED_SLIDER_FACTOR, AimTopWeightedSliderFactor);
            yield return (ATTRIB_ID_SPEED_TOP_WEIGHTED_SLIDER_FACTOR, SpeedTopWeightedSliderFactor);
            yield return (ATTRIB_ID_NESTED_SCORE_PER_OBJECT, NestedScorePerObject);
            yield return (ATTRIB_ID_LEGACY_SCORE_BASE_MULTIPLIER, LegacyScoreBaseMultiplier);
            yield return (ATTRIB_ID_MAXIMUM_LEGACY_COMBO_SCORE, MaximumLegacyComboScore);
            yield return (ATTRIB_ID_READING_DIFFICULT_NOTE_COUNT, ReadingDifficultNoteCount);

            if (RelaxMovementCount is double movementCount)
                yield return (attrib_id_relax_movement_count, movementCount);

            if (RelaxTouchMotion is double touchMotion)
                yield return (attrib_id_relax_touch_motion, touchMotion);

            if (RelaxMotionCurve is { Length: > 0 } curve)
            {
                yield return (attrib_id_relax_motion_length, curve.Length);

                for (int i = 0; i < curve.Length; i++)
                    yield return (attrib_id_relax_motion_start + i, curve[i]);
            }
        }

        public override void FromDatabaseAttributes(IReadOnlyDictionary<int, double> values, IBeatmapOnlineInfo onlineInfo)
        {
            base.FromDatabaseAttributes(values, onlineInfo);

            AimDifficulty = values[ATTRIB_ID_AIM];
            SpeedDifficulty = values[ATTRIB_ID_SPEED];
            ReadingDifficulty = values[ATTRIB_ID_READING];
            StarRating = values[ATTRIB_ID_DIFFICULTY];

            if (values.TryGetValue(ATTRIB_ID_FLASHLIGHT, out double flashlightDifficulty))
                FlashlightDifficulty = flashlightDifficulty;

            SliderFactor = values[ATTRIB_ID_SLIDER_FACTOR];
            AimDifficultStrainCount = values[ATTRIB_ID_AIM_DIFFICULT_STRAIN_COUNT];
            SpeedDifficultStrainCount = values[ATTRIB_ID_SPEED_DIFFICULT_STRAIN_COUNT];
            SpeedNoteCount = values[ATTRIB_ID_SPEED_NOTE_COUNT];
            AimDifficultSliderCount = values[ATTRIB_ID_AIM_DIFFICULT_SLIDER_COUNT];
            AimTopWeightedSliderFactor = values[ATTRIB_ID_AIM_TOP_WEIGHTED_SLIDER_FACTOR];
            SpeedTopWeightedSliderFactor = values[ATTRIB_ID_SPEED_TOP_WEIGHTED_SLIDER_FACTOR];
            NestedScorePerObject = values[ATTRIB_ID_NESTED_SCORE_PER_OBJECT];
            LegacyScoreBaseMultiplier = values[ATTRIB_ID_LEGACY_SCORE_BASE_MULTIPLIER];
            MaximumLegacyComboScore = values[ATTRIB_ID_MAXIMUM_LEGACY_COMBO_SCORE];
            ReadingDifficultNoteCount = values[ATTRIB_ID_READING_DIFFICULT_NOTE_COUNT];

            RelaxMotionCurve = null;
            RelaxMovementCount = values.TryGetValue(attrib_id_relax_movement_count, out double relaxMovementCount) ? relaxMovementCount : null;
            RelaxTouchMotion = values.TryGetValue(attrib_id_relax_touch_motion, out double relaxTouchMotion) ? relaxTouchMotion : null;

            if (values.TryGetValue(attrib_id_relax_motion_length, out double length) &&
                length is >= 4 + RelaxRoute.TIMING_SIZE and <= 2 * RelaxRoute.MAX_POINTS + RelaxRoute.TIMING_SIZE && length % 2 == 0)
            {
                double[] curve = new double[(int)length];

                for (int i = 0; i < curve.Length; i++)
                {
                    if (!values.TryGetValue(attrib_id_relax_motion_start + i, out curve[i]))
                        break;

                    if (i == curve.Length - 1 && RelaxRoute.IsValid(curve))
                        RelaxMotionCurve = curve;
                }
            }

            HitCircleCount = onlineInfo.CircleCount;
            SliderCount = onlineInfo.SliderCount;
            SpinnerCount = onlineInfo.SpinnerCount;
        }
    }
}
