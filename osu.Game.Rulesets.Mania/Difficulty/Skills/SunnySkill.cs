// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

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
        private readonly double referenceWindowRatio;
        private readonly bool classic;

        private double? starRating;
        private double spikiness;
        private double switches;
        private double flooredStarRating;
        private double[] mashCurve = new double[mash_curve_points];

        /// <summary>
        /// How fast the mashing advantage of a note falls off as its gap to the nearest other note grows past the extra window.
        /// </summary>
        private const double mash_advantage_exponent = 5;

        private const int mash_curve_points = ManiaDifficultyAttributes.MASH_CURVE_POINTS;

        // referenceWindowRatio: the great window at the reference overall difficulty over the great window this beatmap is played at, at most 1.
        public SunnySkill(Mod[] mods, int totalColumns, int objectCount, double greatHitWindow, bool classic, double referenceWindowRatio = 1)
            : base(mods)
        {
            this.totalColumns = totalColumns;
            this.greatHitWindow = greatHitWindow;
            this.referenceWindowRatio = Math.Clamp(referenceWindowRatio, 0, 1);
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

            double head = obj.StartTime;
            double? tail = obj.EndTime == obj.StartTime ? null : Math.Max(head, obj.EndTime);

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

            bool releaseJudged = !Mods.Any(m => m is ManiaModNoRelease);
            SRParams result = MACalculator.Calculate(notes, byColumn, totalColumns, x, classic, releaseJudged);

            spikiness = double.IsFinite(result.Spikiness) ? result.Spikiness : 1;
            switches = double.IsFinite(result.Switches) ? result.Switches : 1;
            starRating = double.IsFinite(result.SR) ? Math.Max(0, result.SR) : 0;

            // Below the reference overall difficulty, two notes in one column closer than the great window need not be pressed that close:
            // both can be great with the presses further apart. Rate the beatmap again with such gaps raised to the great window.
            // The shown star rating stays; the performance calculator takes the difference out of accuracy.
            flooredStarRating = starRating.Value;

            if (referenceWindowRatio < 1)
            {
                var (flooredNotes, flooredByColumn) = copyFromOneSecond();
                SRParams floored = MACalculator.Calculate(flooredNotes, flooredByColumn, totalColumns, x, classic, releaseJudged, greatHitWindow / 1000);
                if (double.IsFinite(floored.SR))
                    flooredStarRating = Math.Clamp(floored.SR, 0, starRating.Value);
            }

            mashCurve = computeMashCurve();

            return starRating.Value;
        }

        /// <summary>
        /// The mashing advantage of every note, highest first, as a cumulative curve: point q is the summed advantage of the q% most mashable notes over the note count.
        /// </summary>
        /// <remarks>
        /// A note can be mashed together with the nearest note at another time, gap g away, when a press inside both great windows exists.
        /// Its advantage is the share of that room the reference window would not give, 1 - max(0, 2W_ref - g) / (2W - g),
        /// and no more than ((W - W_ref) / g)^p, so that a short gap the reference window also covers is not counted as an advantage.
        /// Notes at one time form a chord, which is pressed together anyway.
        /// </remarks>
        private double[] computeMashCurve()
        {
            double[] curve = new double[mash_curve_points];
            double referenceWindow = greatHitWindow * referenceWindowRatio;
            double extra = greatHitWindow - referenceWindow;

            if (extra <= 0 || noteSeq.Count == 0)
                return curve;

            var times = noteSeq.GroupBy(n => n.Head).Select(g => (time: g.Key, count: g.Count())).OrderBy(t => t.time).ToArray();
            var advantages = new List<double>(noteSeq.Count);

            for (int i = 0; i < times.Length; i++)
            {
                double gap = double.MaxValue;
                if (i > 0) gap = Math.Min(gap, times[i].time - times[i - 1].time);
                if (i + 1 < times.Length) gap = Math.Min(gap, times[i + 1].time - times[i].time);

                double advantage = 0;

                if (gap < 2 * greatHitWindow)
                {
                    double room = 1 - Math.Max(0, 2 * referenceWindow - gap) / (2 * greatHitWindow - gap);
                    double reach = Math.Pow(Math.Min(1, extra / Math.Max(gap, 1)), mash_advantage_exponent);
                    advantage = Math.Min(Math.Clamp(room, 0, 1), reach);
                }

                for (int c = 0; c < times[i].count; c++)
                    advantages.Add(advantage);
            }

            advantages.Sort((a, b) => b.CompareTo(a));

            double sum = 0;
            int taken = 0;

            for (int q = 0; q < mash_curve_points; q++)
            {
                double exact = q / (double)(mash_curve_points - 1) * advantages.Count;
                int whole = Math.Min(advantages.Count, (int)Math.Floor(exact));
                while (taken < whole)
                    sum += advantages[taken++];

                double fraction = exact - whole;
                double partial = whole < advantages.Count ? advantages[whole] * fraction : 0;
                curve[q] = (sum + partial) / advantages.Count;
            }

            return curve;
        }

        /// <summary>
        /// The star rating with gaps in one column shorter than the great window raised to it. Equal to the star rating at or above the reference overall difficulty.
        /// </summary>
        public double FlooredStarRatingValue()
        {
            DifficultyValue();
            return flooredStarRating;
        }

        /// <summary>
        /// The cumulative mashing advantage curve, see <see cref="computeMashCurve"/>. All zero at or above the reference overall difficulty.
        /// </summary>
        public double[] MashCurveValue()
        {
            DifficultyValue();
            return mashCurve;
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
            double first = double.PositiveInfinity;

            foreach (var note in noteSeq)
                first = Math.Min(first, note.Head);

            // The calculator marks a note without a tail by -1, which every tail is above once moved.
            Note copy(TimedNote note)
            {
                int head = lead_in + (int)(note.Head - first + 1e-9);
                int tail = note.Tail is double end ? Math.Max(head, lead_in + (int)(end - first + 1e-9)) : -1;
                return new Note(note.Column, head, tail);
            }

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
        private readonly record struct TimedNote(int Column, double Head, double? Tail);
    }
}
