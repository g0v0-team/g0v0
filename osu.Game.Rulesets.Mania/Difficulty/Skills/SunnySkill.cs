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
        private readonly MACalculator.PrefixState prefix;
        private double? firstHead;
        private readonly double greatHitWindow;
        private readonly double referenceWindowRatio;
        private readonly bool classic;
        private readonly int objectCount;

        private double? starRating;
        private double spikiness;
        private double switches;
        private double flooredStarRating;
        private double[] mashCurve = new double[mash_curve_points];
        private MashPrefix? mashPrefix;
        private bool mashRequested;
        private bool mashPrefixDisabled;

        /// <summary>
        /// How fast the mashing advantage of a note falls off as its gap to the nearest other note grows past the extra window.
        /// </summary>
        private const double mash_advantage_exponent = 5;

        private const int mash_curve_points = ManiaDifficultyAttributes.MASH_CURVE_POINTS;

        // referenceWindowRatio: the great window at the reference overall difficulty over the great window this beatmap is played at, at most 1.
        public SunnySkill(Mod[] mods, int totalColumns, int objectCount, double greatHitWindow, bool classic, double referenceWindowRatio = 1)
            : base(mods)
        {
            prefix = new MACalculator.PrefixState(totalColumns);
            this.greatHitWindow = greatHitWindow;
            this.referenceWindowRatio = Math.Clamp(referenceWindowRatio, 0, 1);
            this.classic = classic;
            this.objectCount = objectCount;

            noteSeq = new List<TimedNote>(objectCount);
            // The prefix owns the normalized notes, columns and sparse hold events.
        }

        /// <summary>
        /// Objects arrive sorted by start time, then column. Times are the times the objects are played at, in milliseconds.
        /// </summary>
        protected override double ProcessInternal(DifficultyHitObject current)
        {
            var obj = (ManiaDifficultyHitObject)current;

            double head = obj.StartTime;
            double? tail = obj.EndTime == obj.StartTime ? null : Math.Max(head, obj.EndTime);

            // Hold notes have a head and a release judgement, both sharing the note's advantage.
            int judgementCount = obj.BaseObject is Objects.HoldNote ? 2 : 1;
            var note = new TimedNote(obj.Column, head, tail, judgementCount);

            if (mashRequested && !mashPrefixDisabled)
            {
                if (mashPrefix == null)
                {
                    mashPrefix = new MashPrefix(greatHitWindow, greatHitWindow * referenceWindowRatio);
                    foreach (var previous in noteSeq)
                    {
                        if (!mashPrefix.TryAppend(previous.Head, previous.JudgementCount))
                        {
                            mashPrefixDisabled = true;
                            break;
                        }
                    }
                }

                if (mashPrefixDisabled || !mashPrefix.TryAppend(note.Head, note.JudgementCount))
                {
                    mashPrefix = null;
                    mashPrefixDisabled = true;
                }
            }

            noteSeq.Add(note);

            // Objects arrive in play-time order. The common lead-in removes global offsets.
            firstHead ??= head;
            const int lead_in = 1000;
            int normalizedHead = lead_in + (int)(head - firstHead.Value + 1e-9);
            int normalizedTail = tail is double end ? Math.Max(normalizedHead, lead_in + (int)(end - firstHead.Value + 1e-9)) : -1;
            prefix.Append(new Note(note.Column, normalizedHead, normalizedTail));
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

            bool releaseJudged = !Mods.Any(m => m is ManiaModNoRelease);
            SRParams result = prefix.Calculate(x, classic, releaseJudged);

            spikiness = double.IsFinite(result.Spikiness) ? result.Spikiness : 1;
            switches = double.IsFinite(result.Switches) ? result.Switches : 1;
            starRating = double.IsFinite(result.SR) ? Math.Max(0, result.SR) : 0;

            // Below the reference overall difficulty, two notes in one column closer than the great window need not be pressed that close:
            // both can be great with the presses further apart. Rate the beatmap again with such gaps raised to the great window.
            // The shown star rating stays; the performance calculator takes the difference out of accuracy.
            flooredStarRating = starRating.Value;

            if (referenceWindowRatio < 1)
            {
                SRParams floored = prefix.Calculate(x, classic, releaseJudged, greatHitWindow / 1000);
                if (double.IsFinite(floored.SR))
                    flooredStarRating = Math.Clamp(floored.SR, 0, starRating.Value);
            }

            mashCurve = computeMashCurve();

            return starRating.Value;
        }

        /// <summary>
        /// The mashing advantage of every judgement, highest first, as a cumulative curve: point q is the summed advantage of the q% most mashable judgements over the judgement count.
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

            mashRequested = true;
            // The final full-map attribute retains the original calculation exactly.
            if (mashPrefix != null && noteSeq.Count != objectCount)
                return mashPrefix.Curve();

            var times = noteSeq.GroupBy(n => n.Head).Select(g => (time: g.Key, count: g.Sum(n => n.JudgementCount))).OrderBy(t => t.time).ToArray();
            var advantages = new List<double>(times.Sum(t => t.count));

            for (int i = 0; i < times.Length; i++)
            {
                double gap = double.MaxValue;
                if (i > 0) gap = Math.Min(gap, times[i].time - times[i - 1].time);
                if (i + 1 < times.Length) gap = Math.Min(gap, times[i + 1].time - times[i].time);

                double advantage = mashAdvantage(gap, greatHitWindow, referenceWindow);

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

        private static double mashAdvantage(double gap, double window, double referenceWindow)
        {
            if (!(gap < 2 * window))
                return 0;

            double extra = window - referenceWindow;
            double room = 1 - Math.Max(0, 2 * referenceWindow - gap) / (2 * window - gap);
            double reach = Math.Pow(Math.Min(1, extra / Math.Max(gap, 1)), mash_advantage_exponent);
            return Math.Min(Math.Clamp(room, 0, 1), reach);
        }

        // In chronological order only the previous final chord can acquire a new
        // right neighbour. Every earlier chord already has both neighbours.
        internal sealed class MashPrefix
        {
            private readonly SortedDictionary<double, int> histogram =
                new SortedDictionary<double, int>(Comparer<double>.Create((a, b) => b.CompareTo(a)));
            private readonly double window;
            private readonly double referenceWindow;
            private double lastHead;
            private double lastLeftGap = double.MaxValue;
            private double lastAdvantage;
            private int lastWeight;
            private int total;

            public MashPrefix(double window, double referenceWindow)
            {
                this.window = window;
                this.referenceWindow = referenceWindow;
            }

            private void update(double value, int delta)
            {
                int count = histogram.GetValueOrDefault(value) + delta;
                if (count == 0)
                    histogram.Remove(value);
                else
                    histogram[value] = count;
            }

            public bool TryAppend(double head, int weight = 1)
            {
                if (weight <= 0 || !double.IsFinite(head) || (lastWeight > 0 && head < lastHead))
                    return false;

                if (lastWeight == 0)
                {
                    lastHead = head;
                    lastWeight = weight;
                    update(lastAdvantage, weight);
                }
                else if (lastHead == head)
                {
                    lastWeight += weight;
                    update(lastAdvantage, weight);
                }
                else
                {
                    double gap = head - lastHead;
                    double previous = mashAdvantage(Math.Min(lastLeftGap, gap), window, referenceWindow);
                    if (previous != lastAdvantage)
                    {
                        update(lastAdvantage, -lastWeight);
                        update(previous, lastWeight);
                    }

                    lastHead = head;
                    lastLeftGap = gap;
                    lastAdvantage = mashAdvantage(gap, window, referenceWindow);
                    lastWeight = weight;
                    update(lastAdvantage, weight);
                }

                total += weight;
                return true;
            }

            public double[] Curve()
            {
                double[] curve = new double[mash_curve_points];
                if (total == 0)
                    return curve;

                using var enumerator = histogram.GetEnumerator();
                bool available = enumerator.MoveNext();
                int remaining = available ? enumerator.Current.Value : 0;
                double sum = 0;
                int taken = 0;
                for (int q = 0; q < curve.Length; q++)
                {
                    double exact = q / (double)(curve.Length - 1) * total;
                    int whole = Math.Min(total, (int)Math.Floor(exact));
                    // Repeated addition preserves the old sorted-list floating
                    // summation order even for many identical advantages.
                    while (taken < whole)
                    {
                        sum += enumerator.Current.Key;
                        taken++;
                        if (--remaining == 0)
                        {
                            available = enumerator.MoveNext();
                            remaining = available ? enumerator.Current.Value : 0;
                        }
                    }

                    double fraction = exact - whole;
                    double partial = whole < total ? enumerator.Current.Key * fraction : 0;
                    curve[q] = (sum + partial) / total;
                }

                return curve;
            }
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

            DifficultyValue();
            double variety = prefix.Variety(noteSeq.Count == objectCount);
            return double.IsFinite(variety) ? variety : 0;
        }

        public double AccScalarValue()
        {
            DifficultyValue();
            return 0.5 * spikiness + 0.5 * switches;
        }

        /// <summary>
        /// A note as played: column, head and, for a hold note, tail, in milliseconds.
        /// </summary>
        private readonly record struct TimedNote(int Column, double Head, double? Tail, int JudgementCount);
    }
}
