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
