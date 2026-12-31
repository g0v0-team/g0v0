// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

// Ported from the Sunny rework by sunnyxxy (vernonlim/osu, branch author-port, c2f5ac34625264846a4379e313b96fc4debd06ac).

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Utils;

namespace osu.Game.Rulesets.Mania.Difficulty.Calculators
{
    public class Note
    {
        public int Column;  // key/column index
        public int Head;    // head (hit) time
        public int Tail;    // tail time (or -1 if not LN)
        public int ColumnIndex;

        public Note(int column, int head, int tail)
        {
            Column = column;
            Head = head;
            Tail = tail;
            ColumnIndex = 0;
        }
    }

    public struct SRParams
    {
        public double SR;
        public double Spikiness;
        public double Switches;
    }

    /// <summary>
    /// MACalculator computes the difficulty rating from noteSeq (a sequence of notes).
    /// All methods are static.
    /// </summary>
    public static class MACalculator
    {
        /// <param name="noteSeq">Notes from all columns.</param>
        /// <param name="noteSeqByColumn">The same notes grouped by column in time order.</param>
        /// <param name="keyCount">Number of keys.</param>
        /// <param name="x">Timing scale derived from the great hit window.</param>
        /// <param name="ContainsCL">Whether Classic scoring is active.</param>
        /// <param name="releaseJudged">Whether hold note releases are judged.</param>
        /// <param name="sameColumnFloor">Minimum rated gap in seconds between notes in one column.</param>
        /// <returns>Star rating, spikiness and switches.</returns>
        public static SRParams Calculate(List<Note> noteSeq, List<List<Note>> noteSeqByColumn, int keyCount, double x, bool ContainsCL, bool releaseJudged = true, double sameColumnFloor = 0)
            => calculate(noteSeq, noteSeqByColumn, keyCount, x, ContainsCL, releaseJudged, sameColumnFloor, null, null, null, null);

        private sealed class CornerAggregateState
        {
            public readonly CornerPointCache Anchor = new CornerPointCache();
            public readonly CornerPointCache Jack = new CornerPointCache();
            public readonly CornerPointCache Difficulty = new CornerPointCache();
        }

        internal sealed class PrefixState
        {
            private readonly List<Note> notes = new List<Note>();
            private readonly List<List<Note>> byColumn;
            private readonly HoldBodyIntegral holds = new HoldBodyIntegral();
            private CornerGrid? cornerGrid;
            private bool calculated;
            private RankPrefixCache? ordinaryRank;
            private RankPrefixCache? flooredRank;
            private CornerAggregateState? ordinaryAggregates;
            private CornerAggregateState? flooredAggregates;
            private bool cornerGridDisabled;
            private VarietyPrefix? variety;
            private bool varietyRequested;
            private bool incrementalVarietyDisabled;
            private double? cachedVariety;
            private bool cachedVarietyExact;

            public PrefixState(int columns)
            {
                byColumn = Enumerable.Range(0, columns).Select(_ => new List<Note>()).ToList();
            }

            public void Append(Note note)
            {
                // Untimed calculations never request a prefix result before the final note.
                // Keep their original one-shot cost and summation order.
                if (varietyRequested && !incrementalVarietyDisabled)
                {
                    if (variety == null)
                    {
                        variety = new VarietyPrefix(byColumn.Count);
                        foreach (var previous in notes)
                        {
                            if (!variety.TryAppend(previous))
                            {
                                incrementalVarietyDisabled = true;
                                break;
                            }
                        }
                    }

                    if (incrementalVarietyDisabled || !variety.TryAppend(note))
                    {
                        variety = null;
                        incrementalVarietyDisabled = true;
                    }
                }

                // Build the ordered event state only after an intermediate rating
                // was requested. One-shot full-map calculations retain their old path.
                if (calculated && !cornerGridDisabled)
                {
                    if (cornerGrid == null)
                    {
                        cornerGrid = new CornerGrid();
                        foreach (var previous in notes)
                        {
                            if (!cornerGrid.TryAppend(previous))
                            {
                                cornerGridDisabled = true;
                                break;
                            }
                        }
                    }

                    if (cornerGridDisabled || !cornerGrid.TryAppend(note))
                    {
                        cornerGrid = null;
                        cornerGridDisabled = true;
                    }
                }

                notes.Add(note);
                byColumn[note.Column].Add(note);
                if (note.Tail >= 0)
                    holds.Add(note.Head, note.Tail);

                cachedVariety = null;
            }

            public SRParams Calculate(double x, bool classic, bool releaseJudged, double sameColumnFloor = 0)
            {
                RankPrefixCache? rank = cornerGrid == null ? null : sameColumnFloor == 0
                    ? ordinaryRank ??= new RankPrefixCache()
                    : flooredRank ??= new RankPrefixCache();
                CornerAggregateState? aggregates = cornerGrid == null ? null : sameColumnFloor == 0
                    ? ordinaryAggregates ??= new CornerAggregateState()
                    : flooredAggregates ??= new CornerAggregateState();
                var result = calculate(notes, byColumn, byColumn.Count, x, classic, releaseJudged, sameColumnFloor, holds, cornerGrid, rank, aggregates);
                calculated = true;
                return result;
            }

            public double Variety(bool requireExact = false)
            {
                if (cachedVariety.HasValue && (!requireExact || cachedVarietyExact))
                    return cachedVariety.Value;

                // Preserve the final non-timed attributes exactly, including binary summation order.
                cachedVarietyExact = requireExact || variety == null;
                cachedVariety = cachedVarietyExact ? MACalculator.Variety(notes, byColumn) : variety!.Value;
                varietyRequested = true;
                return cachedVariety.Value;
            }
        }

        // Each note contributes a fixed set of corner events. Keep them ordered
        // across timed prefixes, including future offsets beyond the current T.
        // The terminal boundary is inserted at readout, not retained as an event.
        internal sealed class CornerGrid
        {
            private readonly SortedSet<int> baseEvents = new SortedSet<int> { 0 };
            private readonly SortedSet<int> aEvents = new SortedSet<int> { 0 };
            private int maxTime = -1;
            private (double[] Base, double[] A, double[] All)? cached;

            public int EndTime => maxTime + 1;

            public bool TryAppend(Note note)
            {
                // The original direct path remains available outside normal
                // nonnegative normalized integer time (including arithmetic overflow).
                if (note.Head < 0 || note.Head > int.MaxValue - 1001 || note.Tail < -1 || note.Tail > int.MaxValue - 1001)
                    return false;

                add(note.Head);
                if (note.Tail >= 0)
                    add(note.Tail);

                cached = null;
                return true;
            }

            private void add(int time)
            {
                maxTime = Math.Max(maxTime, time);
                baseEvents.Add(time);
                baseEvents.Add(time + 501);
                baseEvents.Add(time - 499);
                baseEvents.Add(time + 1);
                aEvents.Add(time);
                aEvents.Add(time + 1000);
                aEvents.Add(time - 1000);
            }

            private double[] clipped(SortedSet<int> events)
            {
                int end = EndTime;
                var result = new List<double>(events.Count + 1);
                foreach (int value in events)
                {
                    if (value < 0)
                        continue;
                    if (value > end)
                        break;
                    result.Add(value);
                }

                if (result.Count == 0 || result[^1] != end)
                    result.Add(end);
                return result.ToArray();
            }

            public (double[] Base, double[] A, double[] All) Build()
            {
                if (cached.HasValue)
                    return cached.Value;

                double[] baseCorners = clipped(baseEvents);
                double[] aCorners = clipped(aEvents);
                var all = new List<double>(baseCorners.Length + aCorners.Length);
                int a = 0, b = 0;
                while (a < baseCorners.Length || b < aCorners.Length)
                {
                    double next;
                    if (b >= aCorners.Length || (a < baseCorners.Length && baseCorners[a] < aCorners[b]))
                        next = baseCorners[a++];
                    else if (a >= baseCorners.Length || aCorners[b] < baseCorners[a])
                        next = aCorners[b++];
                    else
                    {
                        next = baseCorners[a++];
                        b++;
                    }
                    all.Add(next);
                }

                cached = (baseCorners, aCorners, all.ToArray());
                return cached.Value;
            }
        }

        // Q = (sum_ij n_i*n_j*d(i,j)) / N^2. Because d is symmetric and d(g,g)=0,
        // changing one count by delta changes the numerator by 2*delta*sum_j n_j*d(g,j).
        // In particular no new distance matrix is needed for each prefix.
        private sealed class IncrementalRaoEntropy
        {
            private readonly Dictionary<int, int> counts = new Dictionary<int, int>();
            private readonly int logIterations;
            private int total;
            private double numerator;
            private double compensation;

            public IncrementalRaoEntropy(int logIterations = 1)
            {
                this.logIterations = logIterations;
            }

            public void Update(int gap, int delta)
            {
                int count = counts.GetValueOrDefault(gap) + delta;
                if (count < 0)
                    throw new InvalidOperationException("Cannot remove a gap that is not present.");

                double cross = 0;
                double crossCompensation = 0;
                foreach (var p in counts)
                    compensatedAdd(ref cross, ref crossCompensation, p.Value * raoDistance(gap, p.Key, logIterations));

                compensatedAdd(ref numerator, ref compensation, 2 * delta * cross);
                total += delta;

                if (count == 0)
                    counts.Remove(gap);
                else
                    counts[gap] = count;

                // A zero or one-category distribution is exactly zero. Reset accumulated
                // rounding error when a tail-gap replacement collapses the distribution.
                if (counts.Count <= 1)
                    numerator = compensation = 0;
            }

            public double Value => total <= 0 ? 0 : Math.Max(0, numerator) / total / total;

            private static void compensatedAdd(ref double sum, ref double error, double value)
            {
                double corrected = value - error;
                double next = sum + corrected;
                error = (next - sum) - corrected;
                sum = next;
            }
        }

        // Head and per-column gaps append in play-time order. Real tails can be inserted
        // anywhere in sorted order; insertion replaces at most one existing adjacent gap.
        private sealed class VarietyPrefix
        {
            private readonly IncrementalRaoEntropy heads = new IncrementalRaoEntropy();
            private readonly IncrementalRaoEntropy tails = new IncrementalRaoEntropy();
            private readonly IncrementalRaoEntropy columns = new IncrementalRaoEntropy(2);
            private readonly int[] columnHeads;
            private readonly List<int> tailTimes = new List<int>();
            private int lastHead = -1;
            private int tapCount;

            public VarietyPrefix(int keyCount)
            {
                columnHeads = new int[keyCount];
                Array.Fill(columnHeads, -1);
            }

            public bool TryAppend(Note note)
            {
                if (note.Head < 0 || note.Head < lastHead || note.Tail < -1)
                    return false;

                if (lastHead >= 0)
                    heads.Update(note.Head - lastHead, 1);
                lastHead = note.Head;

                int previousColumnHead = columnHeads[note.Column];
                if (previousColumnHead >= 0)
                    columns.Update(note.Head - previousColumnHead, 1);
                columnHeads[note.Column] = note.Head;

                if (note.Tail < 0)
                {
                    // The old model includes zero gaps between non-holds but excludes
                    // the gap between the sentinel -1 and the first real tail.
                    if (tapCount++ > 0)
                        tails.Update(0, 1);
                    return true;
                }

                int index = tailTimes.BinarySearch(note.Tail);
                if (index >= 0)
                {
                    tails.Update(0, 1);
                    return true;
                }

                index = ~index;
                if (index > 0 && index < tailTimes.Count)
                    tails.Update(tailTimes[index] - tailTimes[index - 1], -1);
                if (index > 0)
                    tails.Update(note.Tail - tailTimes[index - 1], 1);
                if (index < tailTimes.Count)
                    tails.Update(tailTimes[index] - note.Tail, 1);
                tailTimes.Insert(index, note.Tail);
                return true;
            }

            public double Value => 0.5 * heads.Value + 0.11 * tails.Value + 0.45 * (2.5 * columns.Value);
        }

        // Maintain a piecewise-constant count rather than a millisecond-sized buffer. Integer
        // tenths make event insertion/removal exact; only the weighted integral is floating point.
        internal sealed class HoldBodyIntegral
        {
            private readonly SortedDictionary<int, int> events = new SortedDictionary<int, int>();
            private int[]? times;
            private double[]? levels;
            private double[]? sums;

            public void Add(int head, int tail)
            {
                int start = Math.Min(head + 60, tail);
                int middle = Math.Min(head + 120, tail);

                if (start < middle)
                {
                    addEvent(start, 13);
                    addEvent(middle, -13);
                }

                if (middle < tail)
                {
                    addEvent(middle, 10);
                    addEvent(tail, -10);
                }
            }

            private void addEvent(int time, int delta)
            {
                int value = events.GetValueOrDefault(time) + delta;
                if (value == 0)
                    events.Remove(time);
                else
                    events[time] = value;
                times = null;
            }

            private void ensureIndex()
            {
                if (times != null)
                    return;

                times = events.Keys.ToArray();
                levels = new double[times.Length];
                sums = new double[times.Length];
                int count = 0;

                for (int i = 0; i < times.Length; i++)
                {
                    if (i > 0)
                        sums[i] = sums[i - 1] + levels[i - 1] * (times[i] - times[i - 1]);

                    count += events[times[i]];
                    double level = count / 10.0;
                    levels[i] = Math.Min(level, 2.5 + 0.5 * level);
                }
            }

            private double prefix(int time)
            {
                ensureIndex();
                int i = Array.BinarySearch(times!, time);
                if (i < 0)
                    i = ~i - 1;

                return i < 0 ? 0 : sums![i] + levels![i] * (time - times![i]);
            }

            public double Sum(int from, int to) => prefix(to) - prefix(from);
        }

        // The normalized corner grid is integer-millisecond. A usage shoulder
        // has only 401 possible distances; evaluate the original expression once.
        private static readonly double[] left_usage_400 = createUsage400(-1);
        private static readonly double[] right_usage_400 = createUsage400(1);

        private static double[] createUsage400(int sign)
        {
            double[] values = new double[401];
            for (int d = 0; d < values.Length; d++)
                values[d] = 3.75 - 3.75 / Math.Pow(400, 2) * Math.Pow(sign * (double)d, 2);
            return values;
        }

        private static SRParams calculate(List<Note> noteSeq, List<List<Note>> noteSeqByColumn, int keyCount, double x, bool ContainsCL, bool releaseJudged, double sameColumnFloor, HoldBodyIntegral? holds, CornerGrid? cornerGrid, RankPrefixCache? rankCache, CornerAggregateState? aggregates)
        {
            // Fixed tuning constants.
            const double lambda_n = 5;
            const double lambda_1 = 0.11;
            const double lambda_3 = 24.0;
            const double lambda2 = 6.0;
            const double lambda_4 = 0.8;
            const double w0 = 0.4;
            const double w1 = 2.7;
            const double p1 = 1.5;
            const double w2 = 0.27;
            const double p0 = 1.0;

            // The column index is the stable tie-breaker for stacked notes sharing (head, column).
            // Assign it before sorting so equal (head, column) notes cannot swap between calls.
            for (int k = 0; k < keyCount; k++)
            {
                List<Note> columnNotes = noteSeqByColumn[k];
                for (int i = 0; i < columnNotes.Count; i++)
                    columnNotes[i].ColumnIndex = i;
            }

            // Normalized head times can collide after rounding. Skip sorting only
            // when (head, column, column index) is strictly increasing; preserve the old tie order otherwise.
            static int compareNotes(Note a, Note b)
            {
                int cmp = a.Head.CompareTo(b.Head);
                if (cmp != 0)
                    return cmp;

                cmp = a.Column.CompareTo(b.Column);
                return cmp != 0 ? cmp : a.ColumnIndex.CompareTo(b.ColumnIndex);
            }

            bool sorted = true;
            for (int i = 1; i < noteSeq.Count; i++)
            {
                if (compareNotes(noteSeq[i - 1], noteSeq[i]) >= 0)
                {
                    sorted = false;
                    break;
                }
            }

            if (!sorted)
                noteSeq.Sort(compareNotes);

            List<Note> LNSeq = noteSeq.Where(n => n.Tail >= 0).ToList();
            List<Note> tailSeq = LNSeq.OrderBy(n => n.Tail).ToList();

            int T;
            double[] allCorners, baseCorners, ACorners;
            if (cornerGrid != null)
            {
                T = cornerGrid.EndTime;
                (baseCorners, ACorners, allCorners) = cornerGrid.Build();
            }
            else
            {
                int maxHead = noteSeq.Max(n => n.Head);
                int maxTail = noteSeq.Max(n => n.Tail);
                T = Math.Max(maxHead, maxTail) + 1;

                // --- Determine Corner Times for base variables and for A ---
                HashSet<int> cornersBase = new HashSet<int>();
                foreach (var note in noteSeq)
                {
                    cornersBase.Add(note.Head);
                    if (note.Tail >= 0)
                        cornersBase.Add(note.Tail);
                }
                foreach (int s in cornersBase.ToList())
                {
                    cornersBase.Add(s + 501);
                    cornersBase.Add(s - 499);
                    cornersBase.Add(s + 1);
                }
                cornersBase.Add(0);
                cornersBase.Add(T);
                List<int> cornersBaseList = cornersBase.Where(s => s >= 0 && s <= T).ToList();
                cornersBaseList.Sort();

                HashSet<int> cornersA = new HashSet<int>();
                foreach (var note in noteSeq)
                {
                    cornersA.Add(note.Head);
                    if (note.Tail >= 0)
                        cornersA.Add(note.Tail);
                }
                foreach (int s in cornersA.ToList())
                {
                    cornersA.Add(s + 1000);
                    cornersA.Add(s - 1000);
                }
                cornersA.Add(0);
                cornersA.Add(T);
                List<int> cornersAList = cornersA.Where(s => s >= 0 && s <= T).ToList();
                cornersAList.Sort();

                HashSet<int> allCornersSet = new HashSet<int>(cornersBaseList);
                allCornersSet.UnionWith(cornersAList);
                List<int> allCornersList = allCornersSet.ToList();
                allCornersList.Sort();

                allCorners = allCornersList.Select(val => (double)val).ToArray();
                baseCorners = cornersBaseList.Select(val => (double)val).ToArray();
                ACorners = cornersAList.Select(val => (double)val).ToArray();
            }

            // Calculate KU
            // Allocate a boolean active–flag array per key over baseCorners.
            // (New bool arrays are false by default; no need to loop and set to false.)
            bool[][] key_usage = new bool[keyCount][];
            for (int k = 0; k < keyCount; k++)
            {
                key_usage[k] = new bool[baseCorners.Length];
            }

            // For each key, mark baseCorners that lie within the “active” interval for each note.
            // The active interval for a note is [max(note.Head - 150, 0), (note.Tail < 0 ? note.Head + 150 : min(note.Tail + 150, T - 1))).
            for (int k = 0; k < keyCount; k++)
            {
                // Get the note sequence for key k.
                List<Note> notes = noteSeqByColumn[k];
                foreach (var note in notes)
                {
                    int activeStart = Math.Max(note.Head - 150, 0);
                    int activeEnd = (note.Tail < 0) ? (note.Head + 150) : Math.Min(note.Tail + 150, T - 1);
                    // Use binary search to find the first baseCorner >= activeStart.
                    int startIdx = Array.BinarySearch(baseCorners, activeStart);
                    if (startIdx < 0)
                        startIdx = ~startIdx;
                    // Advance pointer until the base corner is no longer less than activeEnd.
                    int idx = startIdx;
                    while (idx < baseCorners.Length && baseCorners[idx] < activeEnd)
                    {
                        key_usage[k][idx] = true;
                        idx++;
                    }
                }
            }

            double[][] key_usage_400 = new double[keyCount][];
            for (int k = 0; k < keyCount; k++)
            {
                key_usage_400[k] = new double[baseCorners.Length];
            }

            for (int k = 0; k < keyCount; k++)
            {
                // Get the note sequence for key k.
                List<Note> notes = noteSeqByColumn[k];
                foreach (var note in notes)
                {
                    int activeStart = Math.Max(note.Head, 0);
                    int activeEnd = (note.Tail < 0) ? note.Head : Math.Min(note.Tail, T - 1);
                    // Use binary search to find the first baseCorner >= activeStart.
                    int start400Idx = Array.BinarySearch(baseCorners, (double)activeStart - 400);
                    int startIdx = Array.BinarySearch(baseCorners, activeStart);
                    int end400Idx = Array.BinarySearch(baseCorners, (double)activeEnd + 400);
                    int endIdx = Array.BinarySearch(baseCorners, activeEnd);

                    if (start400Idx < 0)
                        start400Idx = ~start400Idx;
                    if (startIdx < 0)
                        startIdx = ~startIdx;
                    if (end400Idx < 0)
                        end400Idx = ~end400Idx;
                    if (endIdx < 0)
                        endIdx = ~endIdx;

                    double[] usage = key_usage_400[k];
                    double bodyWeight = 3.75 + Math.Min(activeEnd - activeStart, 1500) / 150;
                    for (int i = startIdx; i < endIdx; i++)
                        usage[i] += bodyWeight;

                    for (int i = start400Idx; i < startIdx; i++)
                        usage[i] += left_usage_400[(int)(activeStart - baseCorners[i])];

                    for (int i = endIdx; i < end400Idx; i++)
                        usage[i] += right_usage_400[(int)(baseCorners[i] - activeEnd)];
                }
            }

            double[] anchor = new double[baseCorners.Length];
            double[] counts = new double[keyCount];
            CornerPointCache? anchorCache = baseCorners.Length >= 512 ? aggregates?.Anchor : null;
            int oldAnchor = 0;
            for (int i = 0; i < baseCorners.Length; i++)
            {
                if (anchorCache != null && anchorCache.TryReuse(baseCorners[i], i, key_usage_400, null, ref oldAnchor, out anchor[i]))
                    continue;
                for (int k = 0; k < keyCount; k++)
                    counts[k] = key_usage_400[k][i];

                Array.Sort(counts);
                double walk = 0;
                double maxWalk = 0;
                // Iterate in the original descending order, skipping nonpositive values.
                for (int k = keyCount - 1; k > 0 && counts[k - 1] > 0; k--)
                {
                    walk += counts[k] * (1 - 4 * Math.Pow(0.5 - (counts[k - 1] / counts[k]), 2));
                    maxWalk += counts[k];
                }

                double ratio = maxWalk > 0 ? walk / maxWalk : 0;
                anchor[i] = 1 + Math.Min(ratio - 0.18, 5 * Math.Pow(ratio - 0.22, 3));
            }
            anchorCache?.Capture(baseCorners, key_usage_400, null, anchor);

            // --- Section 2.3: Compute Jbar ---
            // Console.WriteLine("2.3");
            Func<double, double> jackNerfer = delta =>
            {
                return 1 - 7e-5 * Math.Pow(0.15 + Math.Abs(delta - 0.08), -4);
            };

            // Allocate arrays for each column. For each column k,
            // J_ks[k] will store the unsmoothed J values on baseCorners,
            // and delta_ks[k] will store the corresponding delta values.
            double[][] J_ks = new double[keyCount][];
            double[][] delta_ks = new double[keyCount][];
            for (int k = 0; k < keyCount; k++)
            {
                J_ks[k] = new double[baseCorners.Length];
                delta_ks[k] = new double[baseCorners.Length];
                // Initialize delta_ks to a large value.
                Array.Fill(delta_ks[k], 1e9);
            }

            double jTimingScale = lambda_1 * Math.Pow(x, 0.25);
            // For each column, compute unsmoothed J using a linear sweep over baseCorners.
            for (int k = 0; k < keyCount; k++)
            {
                List<Note> notes = noteSeqByColumn[k];
                int pointer = 0;  // pointer over the baseCorners array

                // For each adjacent note pair in the column.
                for (int i = 0; i < notes.Count - 1; i++)
                {
                    int start = notes[i].Head;
                    int end = notes[i + 1].Head;
                    double delta = Math.Max(0.001 * (end - start), sameColumnFloor);
                    double val = (1.0 / delta) * (1.0 / (delta + jTimingScale));
                    double J_val = val * jackNerfer(delta);

                    // Advance pointer until we reach the first base corner >= start.
                    while (pointer < baseCorners.Length && baseCorners[pointer] < start)
                    {
                        pointer++;
                    }
                    // For all base corners in [start, end), assign J_val and delta.
                    while (pointer < baseCorners.Length && baseCorners[pointer] < end)
                    {
                        J_ks[k][pointer] = J_val;
                        delta_ks[k][pointer] = delta;
                        pointer++;
                    }
                }
            }

            // Smooth each column’s J using a sliding ±500 window.
            double[][] Jbar_ks = new double[keyCount][];
            for (int k = 0; k < keyCount; k++)
            {
                Jbar_ks[k] = SmoothOnCorners(baseCorners, J_ks[k], 500, 0.001, "sum");
            }

            // Now, for each base corner, aggregate across columns using the lambda_n–power average.
            double[] Jbar_base = new double[baseCorners.Length];
            CornerPointCache? jackCache = baseCorners.Length >= 512 ? aggregates?.Jack : null;
            int oldJack = 0;
            for (int j = 0; j < baseCorners.Length; j++)
            {
                if (jackCache != null && jackCache.TryReuse(baseCorners[j], j, Jbar_ks, delta_ks, ref oldJack, out Jbar_base[j]))
                    continue;
                double num = 0.0, den = 0.0;
                for (int k = 0; k < keyCount; k++)
                {
                    double v = Math.Max(Jbar_ks[k][j], 0);
                    double weight = 1.0 / delta_ks[k][j];
                    num += Math.Pow(v, lambda_n) * weight;
                    den += weight;
                }
                double avg = num / Math.Max(1e-9, den);
                Jbar_base[j] = Math.Pow(avg, 1.0 / lambda_n);
            }

            jackCache?.Capture(baseCorners, Jbar_ks, delta_ks, Jbar_base);
            // Interpolate Jbar from baseCorners to allCorners.
            double[] Jbar = InterpValues(allCorners, baseCorners, Jbar_base);


            // --- Section 2.4: Compute Xbar ---
            // Console.WriteLine("2.4");
            List<List<double>> crossMatrix = new List<List<double>>()
            {
                new List<double> { -1 },
                new List<double> { 0.075, 0.075 },
                new List<double> { 0.125, 0.05, 0.125 },
                new List<double> { 0.125, 0.125, 0.125, 0.125 },
                new List<double> { 0.175, 0.25, 0.05, 0.25, 0.175 },
                new List<double> { 0.175, 0.25, 0.175, 0.175, 0.25, 0.175 },
                new List<double> { 0.225, 0.35, 0.25, 0.05, 0.25, 0.35, 0.225 },
                new List<double> { 0.225, 0.35, 0.25, 0.225, 0.225, 0.25, 0.35, 0.225 },
                new List<double> { 0.275, 0.45, 0.35, 0.25, 0.05, 0.25, 0.35, 0.45, 0.275 },
                new List<double> { 0.275, 0.45, 0.35, 0.25, 0.275, 0.275, 0.25, 0.35, 0.45, 0.275 },
                new List<double> { 0.325, 0.55, 0.45, 0.35, 0.25, 0.05, 0.25, 0.35, 0.45, 0.55, 0.325 }
            };

            double[] crossCoefficients = keyCount < crossMatrix.Count
                ? crossMatrix[keyCount].ToArray()
                : Enumerable.Repeat(0.4, keyCount + 1).ToArray();

            double[][] fastCross = new double[keyCount + 1][];
            for (int k = 0; k < fastCross.Length; k++)
                fastCross[k] = new double[baseCorners.Length];

            // Allocate an array for each key pair (for k=0..keyCount, total keyCount+1 arrays).
            double[][] X_ks = new double[keyCount + 1][];
            for (int k = 0; k <= keyCount; k++)
            {
                X_ks[k] = new double[baseCorners.Length]; // All values default to 0.
            }

            // For each k, compute a step function over the baseCorners that is constant over each interval.
            // Instead of checking every baseCorner for each interval, we “sweep” through baseCorners with a pointer.
            for (int k = 0; k <= keyCount; k++)
            {
                // Determine the merged note sequence for this key–pair:
                List<Note> notesInPair;
                if (k == 0)
                {
                    notesInPair = noteSeqByColumn[0];
                }
                else if (k == keyCount)
                {
                    notesInPair = noteSeqByColumn[keyCount - 1];
                }
                else
                {
                    // Merge the two sorted lists from columns (k–1) and k.
                    notesInPair = mergeSorted(noteSeqByColumn[k - 1], noteSeqByColumn[k]);
                }

                // pointer scans through baseCorners once.
                int pointer = 0;
                for (int i = 1; i < notesInPair.Count; i++)
                {
                    // For this note pair, define the interval [start, end)
                    int start = notesInPair[i - 1].Head;
                    int end = notesInPair[i].Head;
                    double delta = 0.001 * (end - start);
                    double val = 0.16 * Math.Pow(Math.Max(x, delta), -2);

                    // Advance the pointer until the current base corner is within [start, end)
                    while (pointer < baseCorners.Length && baseCorners[pointer] < start)
                    {
                        pointer++;
                    }

                    int pointer_start = pointer;

                    // Find the end value
                    while (pointer < baseCorners.Length && baseCorners[pointer] < end)
                    {
                        pointer++;
                    }

                    int pointer_end = pointer;


                    double crossVal = crossCoefficients[k];

                    bool leftKeyNotPresent = k == 0 || (!key_usage[k - 1][pointer_start] && !key_usage[k - 1][pointer_end]);
                    bool keyNotPresent = k == keyCount || (!key_usage[k][pointer_start] && !key_usage[k][pointer_end]);

                    if (leftKeyNotPresent || keyNotPresent)
                        val *= (1 - crossVal);


                    // One pair contributes the same value at every corner in its interval.
                    double fast = Math.Max(0, 0.4 * Math.Pow(Math.Max(Math.Max(delta, 0.06), 0.75 * x), -2) - 80);
                    for (int p = pointer_start; p < pointer_end; p++)
                    {
                        X_ks[k][p] = val;
                        fastCross[k][p] = fast;
                    }

                }
            }

            // Combine the X_ks values across k using the cross–matrix coefficients.
            // (The cross–matrix for keyCount returns a list of keyCount+1 coefficients.)
            double[] X_base = new double[baseCorners.Length];
            for (int i = 0; i < baseCorners.Length; i++)
            {
                double sum1 = 0.0;
                double sum2 = 0.0;
                for (int k = 0; k <= keyCount; k++)
                {
                    double crossVal = crossCoefficients[k];

                    sum1 += X_ks[k][i] * crossVal;

                }

                for (int k = 0; k < keyCount; k++)
                {
                    double crossVal = crossCoefficients[k];
                    double crossValNext = crossCoefficients[k + 1];

                    sum2 += Math.Sqrt(fastCross[k][i] * crossVal * fastCross[k + 1][i] * crossValNext);
                }

                X_base[i] = sum1 + sum2;
            }

            // Smooth and interpolate as in the rest of the algorithm.
            double[] Xbar_base = SmoothOnCorners(baseCorners, X_base, 500, 0.001, "sum");
            double[] Xbar = InterpValues(allCorners, baseCorners, Xbar_base);

            // --- Section 2.5: Compute Pbar ---
            // Console.WriteLine("2.5");

            // The prefix state already tracks these interval events as notes arrive.
            // Direct callers construct the same sparse integral once per calculation.
            if (holds == null)
            {
                holds = new HoldBodyIntegral();
                foreach (var note in LNSeq)
                    holds.Add(note.Head, note.Tail);
            }

            Func<int, int, double> LN_sum = holds.Sum;

            // Stream Booster
            Func<double, double> streamBooster = (delta) =>
            {
                double val = 7.5 / delta;
                if (val > 160 && val < 360)
                    return 1 + 1.7e-7 * (val - 160) * Math.Pow(val - 360, 2);
                return 1.0;
            };

            // Allocate P_step on the base grid.
            double[] P_step = new double[baseCorners.Length];
            for (int i = 0; i < baseCorners.Length; i++)
                P_step[i] = 0.0;

            // Process each adjacent pair of notes in noteSeq. Since noteSeq is sorted by head time,
            // the interval [h_l, h_r) for each pair will also be in increasing order.
            // We maintain a pointer into baseCorners that advances monotonically.
            int pointerP = 0;
            for (int i = 0; i < noteSeq.Count - 1; i++)
            {
                int h_l = noteSeq[i].Head;
                int h_r = noteSeq[i + 1].Head;
                double delta_time = h_r - h_l;

                if (delta_time < 1e-9)
                {
                    // Handle Dirac delta spikes when consecutive notes have identical times.
                    // Find the base corner exactly equal to h_l (using binary search is acceptable here)
                    int idx = Array.BinarySearch(baseCorners, h_l);
                    if (idx < 0)
                        idx = ~idx;
                    if (idx < baseCorners.Length && Math.Abs(baseCorners[idx] - h_l) < 1e-9)
                    {
                        double spike = 1000 * Math.Pow(0.02 * (4 / x - lambda_3), 0.25);
                        P_step[idx] += spike;
                    }
                    continue;
                }

                // Compute constant values for this interval.
                double delta = 0.001 * delta_time;
                double v = 1 + lambda2 * 0.001 * LN_sum(h_l, h_r);
                double bVal = streamBooster(delta);
                double inc;
                if (delta < 2 * x / 3)
                {
                    inc = (1.0 / delta) * Math.Pow(0.08 * (1.0 / x) *
                        (1 - lambda_3 * (1.0 / x) * Math.Pow(delta - x / 2, 2)), 0.25) * Math.Max(bVal, v);
                }
                else
                {
                    inc = (1.0 / delta) * Math.Pow(0.08 * (1.0 / x) *
                        (1 - lambda_3 * (1.0 / x) * Math.Pow(x / 6, 2)), 0.25) * Math.Max(bVal, v);
                }

                // Advance pointerP until the current base corner is at least h_l.
                while (pointerP < baseCorners.Length && baseCorners[pointerP] < h_l)
                    pointerP++;

                // For every base corner in the interval [h_l, h_r), add the increment.
                while (pointerP < baseCorners.Length && baseCorners[pointerP] < h_r)
                {
                    P_step[pointerP] += Math.Min(inc * anchor[pointerP], Math.Max(inc, inc * 2 - 10));
                    pointerP++;
                }
                // Since noteSeq is sorted, pointerP never resets backwards.
            }

            // Smooth and interpolate P_step as before.
            double[] Pbar_base = SmoothOnCorners(baseCorners, P_step, 500, 0.001, "sum");
            double[] Pbar = InterpValues(allCorners, baseCorners, Pbar_base);


            // --- Section 2.6: Compute Abar ---
            // Console.WriteLine("2.6");

            double[] A_step = new double[ACorners.Length];
            int cursorA = 0;
            int previousA = -1;
            double factorA = 1;
            for (int i = 0; i < ACorners.Length; i++)
            {
                while (cursorA + 1 < baseCorners.Length && baseCorners[cursorA] < ACorners[i])
                    cursorA++;

                if (cursorA != previousA)
                {
                    factorA = 1;
                    int previousKey = -1;
                    for (int k = 0; k < keyCount; k++)
                    {
                        if (!key_usage[k][cursorA])
                            continue;

                        if (previousKey >= 0)
                        {
                            double left = delta_ks[previousKey][cursorA];
                            double right = delta_ks[k][cursorA];
                            double maximum = Math.Max(left, right);
                            double d = Math.Abs(left - right) + 0.4 * Math.Max(0, maximum - 0.11);
                            if (d < 0.02)
                                factorA *= Math.Min(0.75 + 0.5 * maximum, 1);
                            else if (d < 0.07)
                                factorA *= Math.Min(0.65 + 5 * d + 0.5 * maximum, 1);
                        }

                        previousKey = k;
                    }

                    previousA = cursorA;
                }

                A_step[i] = factorA;
            }

            // Finally, smooth A_step on the ACorners with a ±500 window (using average smoothing),
            // then interpolate Abar from the ACorners to the overall grid.
            double[] Abar_A = SmoothOnCorners(ACorners, A_step, 250, 1.0, "avg");
            double[] Abar = InterpValues(allCorners, ACorners, Abar_A);


            // --- Section 2.7: Compute Rbar ---
            // Console.WriteLine("2.7");

            double[] R_base = new double[baseCorners.Length];
            double[] I_list = new double[tailSeq.Count];

            for (int note = 0; note < tailSeq.Count; note++)
            {
                Note currentNote = tailSeq[note];

                int nextNoteIndex = currentNote.ColumnIndex + 1;

                bool nextNoteExists = !(nextNoteIndex >= noteSeqByColumn[currentNote.Column].Count);

                Note? nextNote = nextNoteExists ? noteSeqByColumn[currentNote.Column][nextNoteIndex] : null;

                double currentI = 0.001 * Math.Abs(currentNote.Tail - currentNote.Head - 80.0) / x;

                if (nextNote is null)
                {
                    I_list[note] = 2 / (2 + Math.Exp(-5 * (currentI - 0.75)));
                    continue;
                }

                double nextI = 0.001 * Math.Abs(nextNote.Head - currentNote.Tail - 80.0) / x;

                I_list[note] = 2 / (2 + Math.Exp(-5 * (currentI - 0.75)) + Math.Exp(-5 * (nextI - 0.75)));
            }

            int previous_idx_start = 0;

            for (int i = 0; i < tailSeq.Count - 1; i++)
            {
                Note note = tailSeq[i];
                Note nextNote = tailSeq[i + 1];

                int startTime = note.Tail;
                int endTime = nextNote.Tail;

                int idx_start = -1;

                for (int j = previous_idx_start; j < baseCorners.Length; j++)
                {
                    if (baseCorners[j] >= startTime)
                    {
                        idx_start = j;
                        previous_idx_start = j;
                        break;
                    }
                }

                if (idx_start == -1)
                {
                    continue;
                }

                double delta_r = 0.001 * (nextNote.Tail - note.Tail);
                double release = 0.08 * Math.Pow(delta_r, -1.0 / 2.0) * (1 / x) * (1 + lambda_4 * (I_list[i] + I_list[i + 1]));

                for (int j = idx_start; j < baseCorners.Length; j++)
                {
                    if (baseCorners[j] >= endTime)
                        break;

                    R_base[j] = release;
                }
            }

            // With No Release, tails are not timed, so releasing is no difficulty.
            if (!releaseJudged)
                Array.Clear(R_base);

            // Smooth and interpolate as in the rest of the algorithm.
            double[] Rbar_base = SmoothOnCorners(baseCorners, R_base, 500, 0.001, "sum");
            double[] Rbar = InterpValues(allCorners, baseCorners, Rbar_base);


            // --- Section 3: Compute C and Ks ---
            // Console.WriteLine("3");
            List<int> noteHitTimes;
            List<int> noteHitTimesV2;
            noteHitTimes = noteSeq.Select(n => n.Head).ToList();
            noteHitTimesV2 = noteSeq.Select(n => n.Head)
                                .Concat(noteSeq.Where(n => n.Tail >= 0)
                                                .Select(n => n.Tail))
                                .ToList();
            noteHitTimes.Sort();
            noteHitTimesV2.Sort();
            double[] C_step = CountWindowSorted(baseCorners, noteHitTimes);
            double[] C_stepV2 = CountWindowSorted(baseCorners, noteHitTimesV2);
            double[] C_arr = StepInterpSorted(allCorners, baseCorners, C_step);
            double[] C_arrV2 = StepInterpSorted(allCorners, baseCorners, C_stepV2);

            double[] Ks_step = new double[baseCorners.Length];
            for (int i = 0; i < baseCorners.Length; i++)
            {
                int cntActive = 0;
                for (int k = 0; k < keyCount; k++)
                {
                    if (key_usage[k][i])
                        cntActive++;
                }
                Ks_step[i] = Math.Max(cntActive, 1);
            }
            double[] Ks_base = Ks_step;
            double[] Ks_arr = StepInterpSorted(allCorners, baseCorners, Ks_base);

            // --- Final Computations: Compute S, T, D ---
            int N = allCorners.Length;
            double[] D_all = new double[N];
            CornerPointCache? difficultyCache = N >= 512 ? aggregates?.Difficulty : null;
            double[][]? difficultyInputs = difficultyCache != null ? [Abar, Jbar, Xbar, Pbar, Rbar, C_arr, Ks_arr] : null;
            int oldDifficulty = 0;
            for (int i = 0; i < N; i++)
            {
                if (difficultyCache != null && difficultyCache.TryReuse(allCorners[i], i, difficultyInputs!, null, ref oldDifficulty, out D_all[i]))
                    continue;
                double A_val = Abar[i];
                double J_val = Jbar[i];
                double X_val = Xbar[i];
                double P_val = Pbar[i];
                double R_val = Rbar[i];
                double C_val = C_arr[i];
                double Ks_val = Ks_arr[i];

                double angleFactor = Math.Pow(A_val, 3.0 / Ks_val);
                double term1 = Math.Pow(angleFactor * Math.Min(J_val, 8 + 0.85 * J_val), 1.5);
                double term2 = Math.Pow(Math.Pow(A_val, 2.0 / 3.0) * (0.8 * P_val + R_val * 35.0 / (C_val + 8)), 1.5);
                double S_val = Math.Pow(w0 * term1 + (1 - w0) * term2, 2.0 / 3.0);
                double T_val = (angleFactor * X_val) / (X_val + S_val + 1);
                D_all[i] = w1 * Math.Pow(S_val, 0.5) * Math.Pow(T_val, p1) + S_val * w2;
            }

            if (difficultyCache != null)
                difficultyCache.Capture(allCorners, difficultyInputs!, null, D_all);
            // --- Weighted–Percentile Calculation ---
            double[] gaps = new double[N];
            if (N == 1)
                gaps[0] = 0;
            else
            {
                gaps[0] = (allCorners[1] - allCorners[0]) / 2.0;
                gaps[N - 1] = (allCorners[N - 1] - allCorners[N - 2]) / 2.0;
                for (int i = 1; i < N - 1; i++)
                    gaps[i] = (allCorners[i + 1] - allCorners[i - 1]) / 2.0;
            }
            double[] effectiveWeights = new double[N];
            for (int i = 0; i < N; i++)
            {
                if (ContainsCL)
                    effectiveWeights[i] = C_arr[i] * gaps[i];
                else
                    effectiveWeights[i] = C_arrV2[i] * gaps[i];
            }
            // The rating reads how much of the difficulty curve lies above each level. Each corner holds its value over the
            // midpoints to its neighbours, counted by how many notes are near it.
            ReadOnlySpan<double> targetPercentiles = stackalloc double[] { 0.945, 0.935, 0.925, 0.915, 0.845, 0.835, 0.825, 0.815 };
            Span<double> percentileValues = stackalloc double[8];
            DecreasingRearrangement? curve = null;
            if (rankCache == null || !rankCache.TryPercentiles(allCorners, D_all, effectiveWeights, targetPercentiles, percentileValues))
            {
                curve = new DecreasingRearrangement();
                for (int i = 0; i < N; i++)
                    curve.AddConstant(D_all[i], effectiveWeights[i]);
                curve.PercentilesDescending(targetPercentiles, percentileValues);
            }
            double percentile93 = 0.0, percentile83 = 0.0;
            for (int i = 0; i < 4; i++)
            {
                percentile93 += percentileValues[i] / 4.0;
                percentile83 += percentileValues[i + 4] / 4.0;
            }

            double weightedMean = curve != null ? curve.PowerMean(lambda_n)
                : Math.Pow(constantMean(D_all, effectiveWeights, rankCache!.TotalMeasure, x => Math.Pow(x, lambda_n)), 1 / lambda_n);

            double SR = (0.88 * percentile93) * 0.25 + (0.94 * percentile83) * 0.2 + weightedMean * 0.55;
            SR = Math.Pow(SR, p0) / Math.Pow(8, p0) * 8;

            // length weighting
            double totalNotes = noteSeq.Count + 0.5 * LNSeq.Sum(ln => Math.Min(ln.Tail - ln.Head, 1000) / 200.0);
            SR *= totalNotes / (totalNotes + 60);

            SR = rescaleHigh(SR);
            SR *= 0.975;

            double mean8 = Math.Pow(weightedMean, 8);
            double variance = curve != null ? curve.Mean(d => Math.Pow(Math.Pow(d, 8) - mean8, 2))
                : constantMean(D_all, effectiveWeights, rankCache!.TotalMeasure, d => Math.Pow(Math.Pow(d, 8) - mean8, 2));
            double weighted_variance = Math.Pow(variance, 1.0 / 8.0);

            double spikiness = Math.Sqrt(weighted_variance) / weightedMean;
            double switches = Switches(noteSeq, tailSeq, allCorners, Ks_arr, D_all);
            SRParams pr = new SRParams
            {
                SR = SR,
                Spikiness = spikiness,
                Switches = switches,
            };

            return pr;
        }

        // Keep the exact original chronological accumulation order for the
        // moments. Tree grouping is used only for percentiles.
        private static double constantMean(double[] levels, double[] weights, double measure, Func<double, double> transform)
        {
            if (!(measure > 0))
                return 0;

            double sum = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] > 0)
                    sum += transform(Math.Max(0, levels[i])) * weights[i];
            }
            return sum / measure;
        }

        #region Helper Methods

        private static double rescaleHigh(double sr)
        {
            if (sr <= 9)
                return sr;

            return 9 + (sr - 9) * (1.0 / 1.2);
        }

        // Returns the cumulative sum array for f evaluated on x.
        private static double[] cumulativeSum(double[] x, double[] f)
        {
            int n = x.Length;
            double[] F = new double[n];
            F[0] = 0.0;
            for (int i = 1; i < n; i++)
            {
                F[i] = F[i - 1] + f[i - 1] * (x[i] - x[i - 1]);
            }
            return F;
        }

        // Query cumulative sum at q.
        private static double queryCumsum(double q, double[] x, double[] F, double[] f, ref int cursor)
        {
            if (q <= x[0])
                return 0.0;
            if (q >= x[x.Length - 1])
                return F[x.Length - 1];
            while (cursor < x.Length && x[cursor] < q)
                cursor++;
            int i = cursor - 1;
            return F[i] + f[i] * (q - x[i]);
        }

        // Smooth values f (defined on x) over a symmetric window.
        // If mode is "avg", returns the average; otherwise multiplies the integral by scale.
        internal static double[] SmoothOnCorners(double[] x, double[] f, double window, double scale, string mode)
        {
            int n = f.Length;
            double[] F = cumulativeSum(x, f);
            double[] g = new double[n];
            int lowCursor = 1, highCursor = 1;
            for (int i = 0; i < n; i++)
            {
                double s = x[i];
                double a = Math.Max(s - window, x[0]);
                double b = Math.Min(s + window, x[x.Length - 1]);
                double val = queryCumsum(b, x, F, f, ref highCursor) - queryCumsum(a, x, F, f, ref lowCursor);
                if (mode == "avg")
                    g[i] = (b - a) > 0 ? val / (b - a) : 0.0;
                else
                    g[i] = scale * val;
            }
            return g;
        }

        // Linear interpolation from old_x, old_vals to new_x.
        internal static double[] InterpValues(double[] new_x, double[] old_x, double[] old_vals)
        {
            int n = new_x.Length;
            double[] new_vals = new double[n];
            int cursor = 1;
            for (int i = 0; i < n; i++)
            {
                double x_val = new_x[i];
                if (x_val <= old_x[0])
                    new_vals[i] = old_vals[0];
                else if (x_val >= old_x[old_x.Length - 1])
                    new_vals[i] = old_vals[old_x.Length - 1];
                else
                {
                    while (cursor < old_x.Length && old_x[cursor] < x_val)
                        cursor++;
                    int j = cursor - 1;
                    double t = (x_val - old_x[j]) / (old_x[j + 1] - old_x[j]);
                    new_vals[i] = old_vals[j] + t * (old_vals[j + 1] - old_vals[j]);
                }
            }
            return new_vals;
        }

        // Step–function interpolation (zero–order hold).
        internal static double[] StepInterp(double[] new_x, double[] old_x, double[] old_vals)
        {
            int n = new_x.Length;
            double[] new_vals = new double[n];
            for (int i = 0; i < n; i++)
            {
                double x_val = new_x[i];
                int idx = Array.BinarySearch(old_x, x_val);
                if (idx < 0)
                    idx = ~idx - 1;
                if (idx < 0)
                    idx = 0;
                if (idx >= old_vals.Length)
                    idx = old_vals.Length - 1;
                new_vals[i] = old_vals[idx];
            }
            return new_vals;
        }

        internal static double[] StepInterpSorted(double[] newX, double[] oldX, double[] oldValues)
        {
            double[] values = new double[newX.Length];
            int cursor = 0;
            for (int i = 0; i < newX.Length; i++)
            {
                while (cursor + 1 < oldX.Length && oldX[cursor + 1] <= newX[i])
                    cursor++;
                values[i] = oldValues[cursor];
            }

            return values;
        }

        internal static double[] CountWindowSorted(double[] corners, List<int> times)
        {
            double[] counts = new double[corners.Length];
            int lowCursor = 0, highCursor = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                int low = (int)(corners[i] - 500);
                int high = (int)(corners[i] + 500);
                // Time grids are nondecreasing; retain old behavior if an integer
                // boundary wraps outside the ordinary normalized chart domain.
                if (i > 0 && (low < (int)(corners[i - 1] - 500) || high < (int)(corners[i - 1] + 500)))
                {
                    lowCursor = lowerBound(times, low);
                    highCursor = lowerBound(times, high);
                }

                while (lowCursor < times.Count && times[lowCursor] < low)
                    lowCursor++;
                while (highCursor < times.Count && times[highCursor] < high)
                    highCursor++;
                counts[i] = highCursor - lowCursor;
            }

            return counts;
        }

        // Merges two sorted lists of Note (sorted by Head) into one sorted list.
        private static List<Note> mergeSorted(List<Note> list1, List<Note> list2)
        {
            List<Note> merged = new List<Note>();
            int i = 0, j = 0;
            while (i < list1.Count && j < list2.Count)
            {
                if (list1[i].Head <= list2[j].Head)
                {
                    merged.Add(list1[i]);
                    i++;
                }
                else
                {
                    merged.Add(list2[j]);
                    j++;
                }
            }
            while (i < list1.Count)
            {
                merged.Add(list1[i]);
                i++;
            }
            while (j < list2.Count)
            {
                merged.Add(list2[j]);
                j++;
            }
            return merged;
        }

        // Implements lower_bound: first index at which list[index] >= value.
        private static int lowerBound(List<int> list, int value)
        {
            int low = 0;
            int high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid] < value)
                    low = mid + 1;
                else
                    high = mid;
            }
            return low;
        }

        /// <param name="values">A collection of integer values (treated as categories).</param>
        /// <param name="logIterations">A constant added inside the logarithm (default is 1.0).</param>
        /// <returns>The Rao Quadratic Entropy Q.</returns>
        public static double RaoQuadraticEntropyLog(IEnumerable<int> values, int logIterations = 1)
        {
            // Convert the input values to a list.
            List<int> valList = new List<int>(values);

            // Determine the unique categories and their counts.
            // Using a dictionary to map each unique value to its count.
            Dictionary<int, int> counts = new Dictionary<int, int>();
            foreach (int v in valList)
            {
                counts[v] = counts.GetValueOrDefault(v) + 1;
            }

            // Create arrays for the unique values and their corresponding relative frequencies.
            int nUnique = counts.Count;
            int[] unique = new int[nUnique];
            double[] p = new double[nUnique];
            int index = 0;
            int totalCount = valList.Count;
            foreach (KeyValuePair<int, int> kvp in counts)
            {
                unique[index] = kvp.Key;
                p[index] = (double)kvp.Value / totalCount;
                index++;
            }

            // Compute the distance (dissimilarity) matrix for the unique values.
            double[,] distMatrix = new double[nUnique, nUnique];
            for (int i = 0; i < nUnique; i++)
            {
                for (int j = 0; j < nUnique; j++)
                {
                    distMatrix[i, j] = raoDistance(unique[i], unique[j], logIterations);
                }
            }

            // Compute Rao's Quadratic Entropy:
            // Q = sum_{i,j} p[i] * p[j] * distMatrix[i, j]
            double Q = 0.0;
            for (int i = 0; i < nUnique; i++)
            {
                for (int j = 0; j < nUnique; j++)
                {
                    Q += p[i] * p[j] * distMatrix[i, j];
                }
            }

            return Q;
        }

        private static double raoDistance(int x, int y, int logIterations)
        {
            double acc = Math.Abs(x - y);
            for (int i = 0; i < logIterations; i++)
                acc = Math.Log(1 + acc);
            return acc;
        }

        /// <param name="noteSeq">Notes from all columns.</param>
        /// <param name="noteSeqByColumn">The same notes grouped by column in time order.</param>
        /// <returns>The variety measure computed from the head gaps and tail gaps.</returns>
        public static double Variety(List<Note> noteSeq, List<List<Note>> noteSeqByColumn)
        {
            // Extract heads and tails.
            List<Note> tailSeq = noteSeq.OrderBy(n => n.Tail).ToList();

            // Compute the gaps between consecutive head values.
            List<int> headGaps = new List<int>();
            for (int i = 0; i < noteSeq.Count - 1; i++)
            {
                headGaps.Add(noteSeq[i + 1].Head - noteSeq[i].Head);
            }

            // Compute the gaps between consecutive tail values.
            List<int> tailGaps = new List<int>();
            for (int i = 0; i < tailSeq.Count - 1; i++)
            {
                // Notes without a tail are marked by -1 and keep their gaps of zero. The gap from -1 to the first real tail
                // would depend on where the beatmap is in time, so it is left out.
                if (tailSeq[i].Tail < 0 && tailSeq[i + 1].Tail >= 0)
                    continue;

                tailGaps.Add(tailSeq[i + 1].Tail - tailSeq[i].Tail);
            }

            // Compute the variety measures using Rao's Quadratic Entropy function.
            double headVariety = RaoQuadraticEntropyLog(headGaps);
            double tailVariety = RaoQuadraticEntropyLog(tailGaps);

            List<int> headGapsNew = new List<int>();
            for (int k = 0; k < noteSeqByColumn.Count; k++)
            {
                List<Note> heads = noteSeqByColumn[k];

                List<int> headGapsColumn = new List<int>();
                for (int i = 0; i < heads.Count - 1; i++)
                {
                    headGapsColumn.Add(heads[i + 1].Head - heads[i].Head);
                }

                headGapsNew.AddRange(headGapsColumn);
            }

            double colVariety = 2.5 * RaoQuadraticEntropyLog(headGapsNew, 2);

            return 0.5 * headVariety + 0.11 * tailVariety + 0.45 * colVariety;
        }
        /// <summary>
        /// Computes the switch measure.
        /// noteSeq: List of notes used for heads.
        /// tailSeq: List of notes used for tails.
        /// allCorners: Sorted list of int values.
        /// KsArr, weights: Arrays of doubles.
        /// </summary>
        public static int LowerBound(double[] sortedArray, double value)
        {
            int index = Array.BinarySearch(sortedArray, value);
            // If not found, BinarySearch returns a negative number which is the bitwise complement of the index of the next element that is larger than value.
            return index < 0 ? ~index : index;
        }

        /// <summary>
        /// Computes the switch measure.
        /// noteSeq: List of notes used for heads.
        /// tailSeq: List of notes used for tails.
        /// allCorners: Sorted array of double values.
        /// KsArr, weights: Arrays of double values.
        /// </summary>
        public static double Switches(List<Note> noteSeq, List<Note> tailSeq, double[] allCorners, double[] KsArr, double[] weights)
        {
            var (headSignature, headRef, headGaps) = switchSignature(noteSeq, static n => n.Head, allCorners, KsArr, weights);
            var (tailSignature, tailRef, tailGaps) = switchSignature(tailSeq, static n => n.Tail, allCorners, KsArr, weights);

            double numerator = headSignature * headGaps + tailSignature * tailGaps;
            double denominator = headRef * headGaps + tailRef * tailGaps;
            if (denominator <= 0)
                return 1;

            return numerator / denominator / 2.0 + 0.5;
        }

        private static (double signature, double reference, int gapCount) switchSignature(List<Note> notes, Func<Note, int> timeSelector, double[] allCorners, double[] ksArr, double[] weights)
        {
            if (notes.Count < 2)
                return (0, 0, 0);

            int gapCount = notes.Count - 1;
            if (timeSelector(notes[gapCount]) <= timeSelector(notes[0]))
                return (0, 0, 0);

            double signature = 0.0;
            double sumRef = 0.0;

            for (int i = 0; i < gapCount; i++)
            {
                int time = timeSelector(notes[i]);
                double gap = (double)timeSelector(notes[i + 1]) - time;
                int start = Math.Max(0, i - 50);
                int end = Math.Min(i + 50, gapCount - 1);
                double avg = ((double)timeSelector(notes[end + 1]) - timeSelector(notes[start])) / (end - start + 1);
                if (gap <= 0 || avg <= 0)
                    continue;

                int index = LowerBound(allCorners, time);
                double weight = weights[index];
                if (weight <= 0)
                    continue;

                double ratio = gap / avg;
                signature += Math.Sqrt(ratio / gapCount * weight) * Math.Pow(ksArr[index], 0.25);
                sumRef += ratio * weight;
            }

            return (signature, Math.Sqrt(sumRef), gapCount);
        }
        #endregion
    }
}
