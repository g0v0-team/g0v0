// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mania.Difficulty.Calculators;
using osu.Game.Rulesets.Mania.Difficulty.Preprocessing;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Mania.Difficulty.Skills
{
    /// <summary>
    /// The Sunny rework difficulty (sunnyxxy, "Star Rating Rebirth"), evaluated on the whole beatmap at once.
    /// </summary>
    public class SunnySkill : Skill
    {
        private readonly List<TimedNote> noteSeq;
        private readonly List<List<TimedNote>> noteSeqByColumn;
        private readonly int totalColumns;
        private readonly double greatHitWindow;
        private readonly bool classic;

        private double? starRating;
        private double spikiness;
        private double switches;

        public SunnySkill(Mod[] mods, int totalColumns, int objectCount, double greatHitWindow, bool classic)
            : base(mods)
        {
            this.totalColumns = totalColumns;
            this.greatHitWindow = greatHitWindow;
            this.classic = classic;

            noteSeq = new List<TimedNote>(objectCount);
            noteSeqByColumn = new List<List<TimedNote>>(totalColumns);

            for (int k = 0; k < totalColumns; k++)
                noteSeqByColumn.Add(new List<TimedNote>());
        }

        /// <summary>
        /// Objects arrive sorted by start time, then column. Times are the times the objects are played at, in milliseconds.
        /// </summary>
        protected override double ProcessInternal(DifficultyHitObject current)
        {
            var obj = (ManiaDifficultyHitObject)current;

            int head = (int)obj.StartTime;
            int? tail = obj.EndTime == obj.StartTime ? null : Math.Max(head, (int)obj.EndTime);

            var note = new TimedNote(obj.Column, head, tail);

            noteSeq.Add(note);
            noteSeqByColumn[note.Column].Add(note);
            starRating = null;

            // The rework rates the beatmap as a whole, not object by object.
            return 0;
        }

        public override double DifficultyValue()
        {
            if (starRating != null)
                return starRating.Value;

            if (noteSeq.Count == 0)
                return (starRating = 0).Value;

            double x = 0.3 * Math.Sqrt(greatHitWindow / 500.0);
            x = Math.Min(x, 0.6 * (x - 0.09) + 0.09);

            var (notes, byColumn) = copyFromOneSecond();

            SRParams result = MACalculator.Calculate(notes, byColumn, totalColumns, x, classic, !Mods.Any(m => m is ManiaModNoRelease));

            spikiness = double.IsFinite(result.Spikiness) ? result.Spikiness : 1;
            switches = double.IsFinite(result.Switches) ? result.Switches : 1;

            return (starRating = double.IsFinite(result.SR) ? Math.Max(0, result.SR) : 0).Value;
        }

        public double VarietyValue()
        {
            if (noteSeq.Count < 2)
                return 0;

            var (notes, byColumn) = copyFromOneSecond();
            double variety = MACalculator.Variety(notes, byColumn);
            return double.IsFinite(variety) ? variety : 0;
        }

        public double AccScalarValue()
        {
            DifficultyValue();
            return 0.5 * spikiness + 0.5 * switches;
        }

        /// <summary>
        /// Copies of the notes for the calculator, which sorts and indexes what it is given, moved to start at one second.
        /// </summary>
        /// <remarks>
        /// The calculator looks at times from zero only, and around each note at most a second either side. A beatmap starting
        /// earlier than a second lost part of what comes before its first notes, and before zero the notes themselves, so its
        /// rating moved with its offset. Starting every beatmap at one second leaves only time differences, which the rest of the
        /// calculation depends on.
        /// </remarks>
        private (List<Note> notes, List<List<Note>> byColumn) copyFromOneSecond()
        {
            const int lead_in = 1000;
            int first = int.MaxValue;

            foreach (var note in noteSeq)
                first = Math.Min(first, note.Head);

            first -= lead_in;

            // The calculator marks a note without a tail by -1, which every tail is above once moved.
            Note copy(TimedNote note) => new Note(note.Column, note.Head - first, note.Tail is int tail ? tail - first : -1);

            var notes = new List<Note>(noteSeq.Count);
            var byColumn = new List<List<Note>>(totalColumns);

            foreach (var column in noteSeqByColumn)
            {
                var copies = new List<Note>(column.Count);

                foreach (TimedNote note in column)
                {
                    var c = copy(note);
                    copies.Add(c);
                    notes.Add(c);
                }

                byColumn.Add(copies);
            }

            // Restore the order by time, then column, that the objects arrived in.
            notes.Sort((a, b) => a.Head != b.Head ? a.Head.CompareTo(b.Head) : a.Column.CompareTo(b.Column));
            return (notes, byColumn);
        }

        /// <summary>
        /// A note as played: column, head and, for a hold note, tail, in milliseconds.
        /// </summary>
        private readonly record struct TimedNote(int Column, int Head, int? Tail);
    }
}
