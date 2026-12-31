// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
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
        /// Serialised so that a thinned difficulty read back from JSON knows how many objects it kept.
        /// </summary>
        [JsonProperty("hit_circle_count")]
        public int HitCircleCount { get; set; }

        /// <summary>
        /// The number of sliders in the beatmap.
        /// </summary>
        [JsonProperty("slider_count")]
        public int SliderCount { get; set; }

        /// <summary>
        /// The number of spinners in the beatmap.
        /// </summary>
        [JsonProperty("spinner_count")]
        public int SpinnerCount { get; set; }

        /// <summary>
        /// Spinners which award a great without any input under the active scoring rules.
        /// </summary>
        [JsonProperty("auto_spinner_count")]
        public int AutoSpinnerCount { get; set; }

        /// <summary>
        /// Weighted number of manual aim transitions. Absent on older cached difficulties.
        /// </summary>
        [JsonProperty("aim_movement_count", NullValueHandling = NullValueHandling.Ignore)]
        public double? AimMovementCount { get; set; }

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
        /// Fraction of the normal-rate Relax aim bonus earned by the movements in a Wind Down play.
        /// </summary>
        [JsonProperty("relax_wind_down_bonus_fraction", NullValueHandling = NullValueHandling.Ignore)]
        public double? RelaxWindDownBonusFraction { get; set; }

        /// <summary>
        /// For Relax with Touch Device, the head-to-head motion two fingers need as a fraction of one cursor's.
        /// </summary>
        [JsonProperty("relax_touch_motion", NullValueHandling = NullValueHandling.Ignore)]
        public double? RelaxTouchMotion { get; set; }

        private OsuDifficultyAttributes[]? thinnedDifficulty;

        /// <summary>
        /// The difficulty of the beatmap thinned to each of <see cref="OsuThinning.KEEP_FRACTIONS"/>, in increasing order of the
        /// circles and sliders kept. Used to rate scores with misses; see <see cref="OsuThinning"/>. Relax has none.
        /// </summary>
        [JsonProperty("thinned_difficulty", NullValueHandling = NullValueHandling.Ignore)]
        public OsuDifficultyAttributes[]? ThinnedDifficulty
        {
            get => PendingThinnedDifficulty?.Select(p => p.Value).ToArray() ?? thinnedDifficulty;
            set
            {
                PendingThinnedDifficulty = null;
                PendingThinnedCounts = null;
                thinnedDifficulty = value;
            }
        }

        /// <summary>
        /// The thinned difficulties, each calculated only when first needed.
        /// </summary>
        internal Lazy<OsuDifficultyAttributes>[]? PendingThinnedDifficulty { private get; set; }

        /// <summary>
        /// The kept circle-and-slider counts matching <see cref="PendingThinnedDifficulty"/>, in increasing order.
        /// </summary>
        internal int[]? PendingThinnedCounts { private get; set; }

        internal int ThinnedDifficultyCount => PendingThinnedDifficulty?.Length ?? thinnedDifficulty?.Length ?? 0;

        internal int GetThinnedKeptCount(int index)
        {
            if (PendingThinnedCounts != null && index < PendingThinnedCounts.Length)
                return PendingThinnedCounts[index];

            var thinned = GetThinnedDifficulty(index);
            return thinned.HitCircleCount + thinned.SliderCount;
        }

        internal OsuDifficultyAttributes GetThinnedDifficulty(int index) => PendingThinnedDifficulty?[index].Value ?? thinnedDifficulty![index];

        // Kept well clear of upstream attribute IDs.
        private const int attrib_id_relax_motion_length = 2050;
        private const int attrib_id_relax_motion_start = 2051;
        private const int attrib_id_relax_movement_count = 2099;

        // The motion curve takes up to 2 * RelaxRoute.MAX_POINTS + RelaxRoute.TIMING_SIZE IDs from 2051, ending at 2098.
        private const int attrib_id_relax_touch_motion = 2100;

        private const int attrib_id_auto_spinner_count = 2101;
        private const int attrib_id_aim_movement_count = 2102;
        private const int attrib_id_hit_circle_count = 2103;
        private const int attrib_id_slider_count = 2104;
        private const int attrib_id_relax_wind_down_bonus_fraction = 2105;

        // Each thinned difficulty takes a block of IDs from here.
        private const int attrib_id_thinned_start = 3000;
        private const int attrib_id_thinned_block = 32;

        private const int thinned_circles = 0;
        private const int thinned_sliders = 1;
        private const int thinned_max_combo = 2;
        private const int thinned_aim = 3;
        private const int thinned_speed = 4;
        private const int thinned_reading = 5;
        private const int thinned_flashlight = 6;
        private const int thinned_slider_factor = 7;
        private const int thinned_aim_difficult_strain_count = 8;
        private const int thinned_speed_difficult_strain_count = 9;
        private const int thinned_speed_note_count = 10;
        private const int thinned_aim_difficult_slider_count = 11;
        private const int thinned_aim_top_weighted_slider_factor = 12;
        private const int thinned_speed_top_weighted_slider_factor = 13;
        private const int thinned_reading_difficult_note_count = 14;
        private const int thinned_star_rating = 15;
        private const int thinned_aim_movement_count = 16;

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

            yield return (attrib_id_auto_spinner_count, AutoSpinnerCount);
            yield return (attrib_id_hit_circle_count, HitCircleCount);
            yield return (attrib_id_slider_count, SliderCount);

            if (AimMovementCount is double aimMovement)
                yield return (attrib_id_aim_movement_count, aimMovement);

            if (RelaxMovementCount is double movementCount)
                yield return (attrib_id_relax_movement_count, movementCount);

            if (RelaxWindDownBonusFraction is double bonusFraction)
                yield return (attrib_id_relax_wind_down_bonus_fraction, bonusFraction);

            if (RelaxTouchMotion is double touchMotion)
                yield return (attrib_id_relax_touch_motion, touchMotion);

            if (RelaxMotionCurve is { Length: > 0 } curve)
            {
                yield return (attrib_id_relax_motion_length, curve.Length);

                for (int i = 0; i < curve.Length; i++)
                    yield return (attrib_id_relax_motion_start + i, curve[i]);
            }

            if (ThinnedDifficulty is { } thinned)
            {
                for (int i = 0; i < thinned.Length && i < OsuThinning.KEEP_FRACTIONS.Length; i++)
                {
                    int id = attrib_id_thinned_start + i * attrib_id_thinned_block;
                    var t = thinned[i];

                    yield return (id + thinned_circles, t.HitCircleCount);
                    yield return (id + thinned_sliders, t.SliderCount);
                    yield return (id + thinned_max_combo, t.MaxCombo);
                    yield return (id + thinned_aim, t.AimDifficulty);
                    yield return (id + thinned_speed, t.SpeedDifficulty);
                    yield return (id + thinned_reading, t.ReadingDifficulty);

                    if (t.FlashlightDifficulty is double flashlight)
                        yield return (id + thinned_flashlight, flashlight);

                    yield return (id + thinned_slider_factor, t.SliderFactor);
                    yield return (id + thinned_aim_difficult_strain_count, t.AimDifficultStrainCount);
                    yield return (id + thinned_speed_difficult_strain_count, t.SpeedDifficultStrainCount);
                    yield return (id + thinned_speed_note_count, t.SpeedNoteCount);
                    yield return (id + thinned_aim_difficult_slider_count, t.AimDifficultSliderCount);
                    yield return (id + thinned_aim_top_weighted_slider_factor, t.AimTopWeightedSliderFactor);
                    yield return (id + thinned_speed_top_weighted_slider_factor, t.SpeedTopWeightedSliderFactor);
                    yield return (id + thinned_reading_difficult_note_count, t.ReadingDifficultNoteCount);

                    if (t.AimMovementCount is double movement)
                        yield return (id + thinned_aim_movement_count, movement);

                    yield return (id + thinned_star_rating, t.StarRating);
                }
            }
        }

        private OsuDifficultyAttributes? thinnedFromDatabase(IReadOnlyDictionary<int, double> values, int index)
        {
            int id = attrib_id_thinned_start + index * attrib_id_thinned_block;
            int[] required = new[]
            {
                thinned_circles, thinned_sliders, thinned_max_combo, thinned_aim, thinned_speed, thinned_reading, thinned_slider_factor,
                thinned_aim_difficult_strain_count, thinned_speed_difficult_strain_count, thinned_speed_note_count, thinned_aim_difficult_slider_count,
                thinned_aim_top_weighted_slider_factor, thinned_speed_top_weighted_slider_factor, thinned_reading_difficult_note_count, thinned_star_rating,
            };

            if (required.Any(r => !values.ContainsKey(id + r)))
                return null;

            return new OsuDifficultyAttributes
            {
                Mods = Mods,
                HitCircleCount = (int)values[id + thinned_circles],
                SliderCount = (int)values[id + thinned_sliders],
                AutoSpinnerCount = AutoSpinnerCount,
                AimMovementCount = values.TryGetValue(id + thinned_aim_movement_count, out double movement) ? movement : null,
                SpinnerCount = SpinnerCount,
                MaxCombo = (int)values[id + thinned_max_combo],
                AimDifficulty = values[id + thinned_aim],
                SpeedDifficulty = values[id + thinned_speed],
                ReadingDifficulty = values[id + thinned_reading],
                FlashlightDifficulty = values.TryGetValue(id + thinned_flashlight, out double flashlight) ? flashlight : null,
                SliderFactor = values[id + thinned_slider_factor],
                AimDifficultStrainCount = values[id + thinned_aim_difficult_strain_count],
                SpeedDifficultStrainCount = values[id + thinned_speed_difficult_strain_count],
                SpeedNoteCount = values[id + thinned_speed_note_count],
                AimDifficultSliderCount = values[id + thinned_aim_difficult_slider_count],
                AimTopWeightedSliderFactor = values[id + thinned_aim_top_weighted_slider_factor],
                SpeedTopWeightedSliderFactor = values[id + thinned_speed_top_weighted_slider_factor],
                ReadingDifficultNoteCount = values[id + thinned_reading_difficult_note_count],
                StarRating = values[id + thinned_star_rating],
            };
        }

        public override void FromDatabaseAttributes(IReadOnlyDictionary<int, double> values, IBeatmapOnlineInfo onlineInfo)
        {
            base.FromDatabaseAttributes(values, onlineInfo);

            AimDifficulty = values[ATTRIB_ID_AIM];
            SpeedDifficulty = values[ATTRIB_ID_SPEED];
            ReadingDifficulty = values[ATTRIB_ID_READING];
            StarRating = values[ATTRIB_ID_DIFFICULTY];

            FlashlightDifficulty = values.TryGetValue(ATTRIB_ID_FLASHLIGHT, out double flashlightDifficulty) ? flashlightDifficulty : null;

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

            AutoSpinnerCount = (int)values.GetValueOrDefault(attrib_id_auto_spinner_count);
            AimMovementCount = values.TryGetValue(attrib_id_aim_movement_count, out double movement) ? movement : null;
            RelaxMotionCurve = null;
            RelaxWindDownBonusFraction = values.TryGetValue(attrib_id_relax_wind_down_bonus_fraction, out double bonusFraction) && bonusFraction is >= 0 and <= 1 ? bonusFraction : null;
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

            HitCircleCount = values.TryGetValue(attrib_id_hit_circle_count, out double hitCircleCount) ? (int)hitCircleCount : onlineInfo.CircleCount;
            SliderCount = values.TryGetValue(attrib_id_slider_count, out double sliderCount) ? (int)sliderCount : onlineInfo.SliderCount;
            SpinnerCount = onlineInfo.SpinnerCount;

            // Use the thinned difficulties only if they are all there and in increasing order, as they were written.
            var thinned = new List<OsuDifficultyAttributes>();

            for (int i = 0; i < OsuThinning.KEEP_FRACTIONS.Length; i++)
            {
                if (thinnedFromDatabase(values, i) is not { } t)
                    break;

                if (thinned.Count > 0 && t.HitCircleCount + t.SliderCount <= thinned[^1].HitCircleCount + thinned[^1].SliderCount)
                {
                    thinned.Clear();
                    break;
                }

                thinned.Add(t);
            }

            ThinnedDifficulty = thinned.Count > 0 ? thinned.ToArray() : null;
        }
    }
}
