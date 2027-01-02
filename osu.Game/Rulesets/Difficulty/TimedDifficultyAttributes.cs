// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

#nullable disable

using System;
using System.Collections.Generic;
using osu.Game.Rulesets.Objects;

namespace osu.Game.Rulesets.Difficulty
{
    /// <summary>
    /// Wraps a <see cref="DifficultyAttributes"/> object and adds a time value for which the attribute is valid.
    /// Output by DifficultyCalculator.CalculateTimed methods.
    /// </summary>
    public class TimedDifficultyAttributes : IComparable<TimedDifficultyAttributes>
    {
        /// <summary>
        /// The non-clock-adjusted time value at which the attributes take effect.
        /// </summary>
        public readonly double Time;

        /// <summary>
        /// The attributes.
        /// </summary>
        public readonly DifficultyAttributes Attributes;

        /// <summary>
        /// Creates new <see cref="TimedDifficultyAttributes"/>.
        /// </summary>
        /// <param name="time">The non-clock-adjusted time value at which the attributes take effect.</param>
        /// <param name="attributes">The attributes.</param>
        public TimedDifficultyAttributes(double time, DifficultyAttributes attributes)
        {
            Time = time;
            Attributes = attributes;
        }

        /// <summary>
        /// Looks up the difficulty in effect at a judgement. Nested objects at the parent's end time
        /// are judged before the parent, so they still use the preceding difficulty snapshot.
        /// </summary>
        public static DifficultyAttributes ForHitObject(List<TimedDifficultyAttributes> attributes, HitObject hitObject)
        {
            int index = attributes.BinarySearch(new TimedDifficultyAttributes(hitObject.GetEndTime(), null));
            if (index < 0)
                index = ~index - 1;
            else if (hitObject.Parent != null)
                index--;

            return attributes[Math.Clamp(index, 0, attributes.Count - 1)].Attributes;
        }

        public int CompareTo(TimedDifficultyAttributes other) => Time.CompareTo(other.Time);
    }
}
