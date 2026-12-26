// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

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
        /// The summed mashing advantage of the most mashable notes over the note count, at each whole percent of the notes, from 0% to 100%.
        /// All zero at overall difficulty 8 and above.
        /// </summary>
        [JsonProperty("mash_curve")]
        public double[] MashCurve { get; set; } = new double[101];

        public override IEnumerable<(int attributeId, object value)> ToDatabaseAttributes()
        {
            foreach (var v in base.ToDatabaseAttributes())
                yield return v;

            yield return (ATTRIB_ID_DIFFICULTY, StarRating);
        }

        public override void FromDatabaseAttributes(IReadOnlyDictionary<int, double> values, IBeatmapOnlineInfo onlineInfo)
        {
            base.FromDatabaseAttributes(values, onlineInfo);

            StarRating = values[ATTRIB_ID_DIFFICULTY];
        }
    }
}
