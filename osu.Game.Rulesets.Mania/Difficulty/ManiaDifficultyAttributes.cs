// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Collections.Generic;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;

namespace osu.Game.Rulesets.Mania.Difficulty
{
    public class ManiaDifficultyAttributes : DifficultyAttributes
    {
        /// <summary>
        /// How varied the gaps between notes are, from the Sunny rework.
        /// </summary>
        [JsonProperty("variety")]
        public double Variety { get; set; }

        /// <summary>
        /// How spiky the difficulty is and how often the pattern switches, which scales how much accuracy is worth.
        /// </summary>
        [JsonProperty("acc_scalar")]
        public double AccScalar { get; set; }

        /// <summary>
        /// The number of notes in the beatmap, counting each hold note once.
        /// </summary>
        [JsonProperty("total_notes")]
        public double TotalNotes { get; set; }

        /// <summary>
        /// The star rating with gaps in one column shorter than the great window raised to it.
        /// Below overall difficulty 8 the difference to <see cref="DifficultyAttributes.StarRating"/> is taken out of accuracy.
        /// </summary>
        [JsonProperty("floored_star_rating")]
        public double FlooredStarRating { get; set; }

        /// <summary>
        /// The great window at overall difficulty 8 over the great window this beatmap is played at, at most 1.
        /// </summary>
        [JsonProperty("reference_window_ratio")]
        public double ReferenceWindowRatio { get; set; } = 1;

        /// <summary>
        /// The summed mashing advantage of the most mashable judgements over the judgement count, at each whole percent of the judgements, from 0% to 100%.
        /// All zero at overall difficulty 8 and above.
        /// </summary>
        [JsonProperty("mash_curve")]
        public double[] MashCurve { get; set; } = new double[MASH_CURVE_POINTS];

        internal const int MASH_CURVE_POINTS = 101;

        // Fork-specific attributes. The 101 percentiles occupy IDs 2210 through 2310.
        private const int attrib_id_variety = 2200;
        private const int attrib_id_acc_scalar = 2201;
        private const int attrib_id_total_notes = 2202;
        private const int attrib_id_floored_star_rating = 2203;
        private const int attrib_id_reference_window_ratio = 2204;
        private const int attrib_id_mash_curve_start = 2210;

        public override IEnumerable<(int attributeId, object value)> ToDatabaseAttributes()
        {
            foreach (var v in base.ToDatabaseAttributes())
                yield return v;

            yield return (ATTRIB_ID_DIFFICULTY, StarRating);
            yield return (attrib_id_variety, Variety);
            yield return (attrib_id_acc_scalar, AccScalar);
            yield return (attrib_id_total_notes, TotalNotes);
            yield return (attrib_id_floored_star_rating, FlooredStarRating);
            yield return (attrib_id_reference_window_ratio, ReferenceWindowRatio);

            // The curve is identically zero without a mashing advantage.
            if (ReferenceWindowRatio < 1 && MashCurve is { Length: MASH_CURVE_POINTS })
            {
                for (int i = 0; i < MASH_CURVE_POINTS; i++)
                    yield return (attrib_id_mash_curve_start + i, MashCurve[i]);
            }
        }

        public override void FromDatabaseAttributes(IReadOnlyDictionary<int, double> values, IBeatmapOnlineInfo onlineInfo)
        {
            base.FromDatabaseAttributes(values, onlineInfo);

            StarRating = values[ATTRIB_ID_DIFFICULTY];
            Variety = values.GetValueOrDefault(attrib_id_variety);
            AccScalar = values.GetValueOrDefault(attrib_id_acc_scalar);
            TotalNotes = values.GetValueOrDefault(attrib_id_total_notes);
            FlooredStarRating = values.GetValueOrDefault(attrib_id_floored_star_rating, StarRating);
            ReferenceWindowRatio = values.GetValueOrDefault(attrib_id_reference_window_ratio, 1);
            MashCurve = new double[MASH_CURVE_POINTS];

            if (ReferenceWindowRatio < 1)
            {
                for (int i = 0; i < MashCurve.Length; i++)
                {
                    if (!values.TryGetValue(attrib_id_mash_curve_start + i, out double value) || !double.IsFinite(value)
                        || value < 0 || (i > 0 && value < MashCurve[i - 1]))
                    {
                        // An incomplete curve cannot be used to estimate judgement penalties.
                        // As with the old star-only format, the difficulty needs recalculating.
                        TotalNotes = 0;
                        MashCurve = new double[MASH_CURVE_POINTS];
                        break;
                    }

                    MashCurve[i] = value;
                }
            }
        }
    }
}
