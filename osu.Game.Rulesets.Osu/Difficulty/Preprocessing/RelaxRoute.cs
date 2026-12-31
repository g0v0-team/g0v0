// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osuTK;

namespace osu.Game.Rulesets.Osu.Difficulty.Preprocessing
{
    /// <summary>
    /// Estimates how much head-to-head cursor motion remains when Relax skips objects.
    /// Each pair is (miss count, fraction of the original cost), followed by
    /// cumulative timing savings for Ok and incremental savings for Meh.
    /// </summary>
    internal static class RelaxRoute
    {
        internal const int MAX_POINTS = 16;
        private const int timing_points = 8;
        internal const int TIMING_SIZE = 2 * timing_points;

        // Keep per-object work bounded on long maps. Prefixes and suffixes can always be skipped.
        private const int max_lookback = 64;

        public static double[] Calculate(IReadOnlyList<OsuDifficultyHitObject> objects)
        {
            if (objects.Count == 0)
                return Array.Empty<double>();

            int n = objects.Count + 1;
            readHeads(objects, out var centres, out double[] time, out double[] early, out double[] late, out double[] radius);

            // Approximate edges are only used to choose subsequences. Independently
            // overlapping pairs need not have one common cursor position.
            int width = Math.Min(n - 1, max_lookback);
            double[,] edges = new double[n, width];

            for (int j = 1; j < n; j++)
            {
                for (int i = j - 1; i >= Math.Max(0, j - width); i--)
                {
                    if (radius[i] == 0 || radius[j] == 0)
                        continue;

                    double distance = Math.Max(0, (centres[j] - centres[i]).Length - radius[i] - radius[j]);
                    edges[j, j - i - 1] = distance * distance / (time[j] - time[i] + early[i] + late[j]);
                }
            }

            double[] best = new double[n];
            int[] previous = new int[n];
            int[] route = new int[n];
            Vector2[] cursor = new Vector2[n];
            double[] hit = new double[n];

            for (int i = 0; i < n; i++)
                route[i] = i;

            double total = 0;
            for (int j = 1; j < n; j++)
                total += edges[j, 0];

            double full = measure(n);
            if (full <= 0)
                return Array.Empty<double>();

            int stationary = stationaryHits(centres, radius);
            if (stationary >= n)
                return Array.Empty<double>();

            // For a moving overlap stream every adjacent pair may intersect.
            // Use centre distances to propose routes, still scoring actual hit areas.
            if (total <= 0)
            {
                for (int j = 1; j < n; j++)
                {
                    for (int i = j - 1; i >= Math.Max(0, j - width); i--)
                    {
                        if (radius[i] > 0 && radius[j] > 0)
                            edges[j, j - i - 1] = (centres[j] - centres[i]).LengthSquared / (time[j] - time[i]);
                    }

                    total += edges[j, 0];
                }
            }

            double[] timing = timingSavings(objects, centres, radius, time, cursor, hit, full);

            // Minimise travel + price * skipped heads. Vary the price at the
            // intersection of adjacent solutions to find a compact lower envelope.
            var points = new List<(int misses, double cost, double motion)> { (0, total, full), (n - stationary, 0, 0) };
            var intervals = new Queue<(int left, int right)>();
            intervals.Enqueue((0, 1));

            while (points.Count < MAX_POINTS && intervals.TryDequeue(out var interval))
            {
                var left = points[interval.left];
                var right = points[interval.right];
                if (right.misses <= left.misses + 1)
                    continue;

                double price = (left.cost - right.cost) / (right.misses - left.misses);
                if (price <= 0)
                    continue;

                double minimum = double.PositiveInfinity;
                int end = 0;

                for (int j = 0; j < n; j++)
                {
                    best[j] = price * j;
                    previous[j] = -1;

                    for (int i = j - 1; i >= Math.Max(0, j - width); i--)
                    {
                        double cost = best[i] + edges[j, j - i - 1] + price * (j - i - 1);
                        if (cost >= best[j])
                            continue;

                        previous[j] = i;
                        best[j] = cost;
                    }

                    double withSuffix = best[j] + price * (n - j - 1);

                    if (withSuffix < minimum)
                    {
                        minimum = withSuffix;
                        end = j;
                    }
                }

                int kept = 0;
                double travel = 0;

                for (int i = end; i >= 0; i = previous[i])
                {
                    route[kept++] = i;
                    if (previous[i] >= 0)
                        travel += edges[i, i - previous[i] - 1];
                }

                int misses = n - kept;
                if (misses <= left.misses || misses >= right.misses)
                    continue;

                Array.Reverse(route, 0, kept);
                int index = points.Count;
                points.Add((misses, travel, measure(kept)));
                intervals.Enqueue((interval.left, index));
                intervals.Enqueue((index, interval.right));
            }

            points.Sort((x, y) => x.misses.CompareTo(y.misses));
            double[] curve = new double[2 * points.Count + TIMING_SIZE];
            double fraction = 1;

            for (int i = 0; i < points.Count; i++)
            {
                fraction = Math.Min(fraction, points[i].motion / full);
                curve[2 * i] = points[i].misses;
                curve[2 * i + 1] = fraction;
            }

            timing.CopyTo(curve, 2 * points.Count);
            return curve;

            // One position per hit. Minimise the integral of squared velocity
            // by projecting each neighbour interpolation into the hit area.
            double measure(int count)
            {
                for (int k = 0; k < count; k++)
                {
                    cursor[k] = centres[route[k]];
                    hit[k] = time[route[k]];
                }

                for (int pass = 0; pass < 12; pass++)
                {
                    for (int j = 0; j < count; j++)
                    {
                        int k = pass % 2 == 0 ? j : count - 1 - j;
                        int i = route[k];
                        bool first = k == 0 || radius[route[k - 1]] == 0;
                        bool last = k == count - 1 || radius[route[k + 1]] == 0;
                        if (radius[i] == 0 || (first && last))
                            continue;

                        Vector2 target = first ? cursor[k + 1]
                            : last ? cursor[k - 1]
                            : Vector2.Lerp(cursor[k - 1], cursor[k + 1], (float)((hit[k] - hit[k - 1]) / (hit[k + 1] - hit[k - 1])));
                        Vector2 delta = target - centres[i];
                        cursor[k] = delta.Length <= radius[i] ? target : centres[i] + delta * (float)(radius[i] / delta.Length);

                        // Redistribute time after skipping heads. The minimum-energy
                        // split gives both legs the same speed within the RX window.
                        double lo = time[i] - early[i];
                        double hi = time[i] + late[i];

                        if (first || last)
                        {
                            hit[k] = first ? lo : hi;
                            continue;
                        }

                        lo = Math.Max(lo, hit[k - 1] + 0.00001);
                        hi = Math.Min(hi, hit[k + 1] - 0.00001);
                        double into = (cursor[k] - cursor[k - 1]).Length;
                        double away = (cursor[k + 1] - cursor[k]).Length;
                        if (lo < hi && into + away > 0)
                            hit[k] = Math.Clamp(hit[k - 1] + (hit[k + 1] - hit[k - 1]) * into / (into + away), lo, hi);
                    }
                }

                double energy = 0;

                for (int k = 1; k < count; k++)
                {
                    if (radius[route[k]] > 0 && radius[route[k - 1]] > 0)
                        energy += (cursor[k] - cursor[k - 1]).LengthSquared / (hit[k] - hit[k - 1]);
                }

                return energy;
            }
        }

        // Sweep the boundary of a hit disc. A point on it can cover every head
        // whose angular interval contains it. Sampling anchors on long maps can
        // miss the largest intersection, but every counted set has a witness.
        private static int stationaryHits(Vector2[] centres, double[] radius)
        {
            int best = 1;
            int step = (centres.Length + max_lookback - 1) / max_lookback;
            var events = new List<(double angle, int delta)>();

            for (int i = 0; i < centres.Length; i += step)
            {
                if (radius[i] == 0)
                    continue;

                events.Clear();
                int count = 0;

                for (int j = 0; j < centres.Length; j++)
                {
                    // Spinners do not require a head, so do not charge them against the skip budget.
                    if (radius[j] == 0 || centres[i] == centres[j])
                    {
                        count++;
                        continue;
                    }

                    Vector2 offset = centres[j] - centres[i];
                    double d = offset.Length;
                    if (d > radius[i] + radius[j])
                        continue;

                    if (d + radius[i] <= radius[j])
                    {
                        count++;
                        continue;
                    }

                    if (d + radius[j] < radius[i])
                        continue;

                    double angle = Math.Atan2(offset.Y, offset.X);
                    double cosHalfWidth = Math.Clamp((radius[i] * radius[i] + d * d - radius[j] * radius[j]) / (2 * radius[i] * d), -1, 1);
                    double halfWidth = Math.Acos(cosHalfWidth);
                    double start = (angle - halfWidth + Math.Tau) % Math.Tau;
                    double end = (angle + halfWidth + Math.Tau) % Math.Tau;
                    if (start > end)
                        count++;

                    events.Add((start, 1));
                    events.Add((end, -1));
                }

                best = Math.Max(best, count);
                events.Sort((a, b) => a.angle != b.angle ? a.angle.CompareTo(b.angle) : b.delta.CompareTo(a.delta));

                foreach (var change in events)
                {
                    count += change.delta;
                    best = Math.Max(best, count);
                }
            }

            return best;
        }

        // Hold neighbouring arrival times fixed and optimise the two legs through a
        // late hit. This is a local approximation, not a reconstruction of the replay.
        private static double[] timingSavings(IReadOnlyList<OsuDifficultyHitObject> objects, Vector2[] centres, double[] radius,
                                              double[] time, Vector2[] cursor, double[] hit, double full)
        {
            var candidates = new List<(int index, double ok, double meh)>();

            for (int i = 1; i < hit.Length; i++)
            {
                if (radius[i] == 0 || radius[i - 1] == 0)
                    continue;

                var obj = objects[i - 1];
                double great = time[i] + obj.HitWindowGreat / 2;
                if (hit[i] < great - 0.001)
                    continue;

                // A path already inside the target cannot defer an automatic click.
                if ((cursor[i] - centres[i]).Length < radius[i] - 0.001 ||
                    Vector2.Dot(cursor[i - 1] - cursor[i], cursor[i] - centres[i]) < 0 ||
                    (cursor[i - 1] - centres[i]).Length <= radius[i])
                    continue;

                double into = (cursor[i] - cursor[i - 1]).Length;
                bool last = i + 1 == hit.Length || radius[i + 1] == 0;
                double away = last ? 0 : (cursor[i + 1] - cursor[i]).Length;
                if (into <= 0)
                    continue;

                double optimum = last ? double.PositiveInfinity : hit[i - 1] + (hit[i + 1] - hit[i - 1]) * into / (into + away);
                if (optimum <= great)
                    continue;

                double energy(double arrival) => into * into / (arrival - hit[i - 1])
                                                 + (away > 0 ? away * away / (hit[i + 1] - arrival) : 0);

                double before = energy(hit[i]);
                double saving(double window) => Math.Max(0, before - energy(Math.Min(optimum, time[i] + window)));

                if (obj.RelaxOkWindow > obj.HitWindowGreat / 2 && obj.RelaxMehWindow >= obj.RelaxOkWindow)
                    candidates.Add((i, saving(obj.RelaxOkWindow), saving(obj.RelaxMehWindow)));
            }

            // Never spend the same leg twice. Sample cumulative savings at budgets
            // 1, 2, 4, ..., 128 and interpolate for the score's actual counts.
            candidates.Sort((a, b) =>
            {
                int cmp = b.meh.CompareTo(a.meh);
                if (cmp != 0)
                    return cmp;

                cmp = b.ok.CompareTo(a.ok);
                return cmp != 0 ? cmp : a.index.CompareTo(b.index);
            });
            bool[] blocked = new bool[hit.Length + 1];
            var ok = new List<double>();
            var extra = new List<double>();

            foreach (var c in candidates)
            {
                if (blocked[c.index])
                    continue;

                blocked[c.index - 1] = blocked[c.index + 1] = true;
                ok.Add(c.ok);
                extra.Add(Math.Max(0, c.meh - c.ok));
            }

            double[] result = new double[TIMING_SIZE];
            // Use the same ordering for both curves. The first Meh budget upgrades
            // already-selected Ok hits rather than spending a single judgement twice.
            sample(ok, 0);
            sample(extra, timing_points);
            return result;

            void sample(List<double> values, int offset)
            {
                int used = 0;
                double sum = 0;

                for (int j = 0; j < timing_points; j++)
                {
                    while (used < values.Count && used < (1 << j))
                        sum += values[used++];

                    result[offset + j] = Math.Min(1, sum / full);
                }
            }
        }

        /// <summary>
        /// On a touch device either of two fingers can tap each head. Returns the least motion two fingers need,
        /// as a fraction of the motion one cursor needs. Each finger pays squared distance over time between its own taps,
        /// measured edge to edge with the same Relax timing slack as <see cref="Calculate"/>.
        /// Required slider tracking travel is shared by both one-cursor and two-finger routes.
        /// Alternating between two spots of circles needs no motion, while a stream needs as much as with one cursor.
        /// </summary>
        public static double TouchMotion(IReadOnlyList<OsuDifficultyHitObject> objects)
        {
            int n = objects.Count + 1;
            if (n < 3)
                return 1;

            readHeads(objects, out var centres, out double[] time, out double[] early, out double[] late, out double[] radius);

            double edge(int i, int j)
            {
                if (radius[i] == 0 || radius[j] == 0)
                    return 0;

                double distance = Math.Max(0, (centres[j] - centres[i]).Length - radius[i] - radius[j]);
                return distance * distance / (time[j] - time[i] + early[i] + late[j]);
            }

            double single = 0;
            for (int j = 1; j < n; j++)
                single += edge(j - 1, j);

            if (single <= 0)
                return 1;

            // State: the idle finger last tapped head j - m (m = 1..window). Slot 0 means it is free,
            // either because it has not tapped yet or because its last tap is too far back to matter.
            int window = Math.Min(n, max_lookback);
            double[] cost = new double[window + 1];
            double[] next = new double[window + 1];
            Array.Fill(cost, double.PositiveInfinity);
            cost[0] = 0;

            for (int j = 0; j + 1 < n; j++)
            {
                Array.Fill(next, double.PositiveInfinity);
                double move = edge(j, j + 1);

                for (int m = 0; m <= window; m++)
                {
                    if (double.IsPositiveInfinity(cost[m]))
                        continue;

                    // The finger on j also taps j + 1, and the idle finger ages by one head.
                    int aged = m == 0 || m + 1 > window ? 0 : m + 1;
                    next[aged] = Math.Min(next[aged], cost[m] + move);

                    // The idle finger taps j + 1, and the finger on j becomes idle.
                    next[1] = Math.Min(next[1], cost[m] + (m == 0 ? 0 : edge(j - m, j + 1)));
                }

                (cost, next) = (next, cost);
            }

            double tracking = 0;

            foreach (var obj in objects)
            {
                if (obj.RelaxTravelDistance <= 0 || obj.TravelTime <= 0)
                    continue;

                double travel = obj.RelaxTravelDistance * ((OsuHitObject)obj.BaseObject).Radius / OsuDifficultyHitObject.NORMALISED_RADIUS;
                tracking += travel * travel / obj.TravelTime;
            }

            return Math.Clamp((cost.Min() + tracking) / (single + tracking), 0, 1);
        }

        private static void readHeads(IReadOnlyList<OsuDifficultyHitObject> objects, out Vector2[] centres, out double[] time, out double[] early, out double[] late,
                                      out double[] radius)
        {
            int n = objects.Count + 1;
            centres = new Vector2[n];
            time = new double[n];
            early = new double[n];
            late = new double[n];
            radius = new double[n];

            for (int i = 0; i < n; i++)
            {
                var head = (OsuHitObject)(i == 0 ? objects[0].LastObject : objects[i - 1].BaseObject);
                centres[i] = head.StackedPosition;

                // Spinners separate independent routes. Keeping them costs nothing.
                radius[i] = head is Spinner ? 0 : head.Radius;
                var obj = objects[Math.Max(0, i - 1)];
                double start = obj.ToPlayTime(head.StartTime);
                time[i] = i == 0 ? start : Math.Max(start, time[i - 1] + 0.001);
                early[i] = Math.Min(OsuModRelax.RELAX_LENIENCY / obj.ClockRate, i == 0 ? double.PositiveInfinity : time[i] - time[i - 1]);
                late[i] = obj.HitWindowGreat / 2;
            }
        }

        internal static bool IsValid(double[] curve)
        {
            int end = curve.Length - TIMING_SIZE;
            if (end < 4 || end > 2 * MAX_POINTS || end % 2 != 0 || curve[0] != 0 || curve[1] != 1)
                return false;

            for (int i = 0; i < end; i += 2)
            {
                if (!double.IsFinite(curve[i]) || curve[i] % 1 != 0 || !double.IsFinite(curve[i + 1]) || curve[i + 1] < 0 ||
                    (i > 0 && (curve[i] <= curve[i - 2] || curve[i + 1] > curve[i - 1])))
                    return false;
            }

            for (int i = end; i < curve.Length; i++)
            {
                if (!double.IsFinite(curve[i]) || curve[i] < 0 || curve[i] > 1 ||
                    ((i - end) % timing_points != 0 && curve[i] < curve[i - 1]))
                    return false;
            }

            return curve[end - 1] == 0 && curve[^1] + curve[^(timing_points + 1)] <= 1.000001;
        }

        public static double Fraction(double[]? curve, int misses, int ok, int meh)
        {
            if (curve == null || !IsValid(curve))
                return 1;

            int end = curve.Length - TIMING_SIZE;
            double motion = 1;

            if (misses > 0)
            {
                motion = curve[end - 1];

                for (int i = 2; i < end; i += 2)
                {
                    if (misses > curve[i])
                        continue;

                    double t = (misses - curve[i - 2]) / (curve[i] - curve[i - 2]);
                    motion = curve[i - 1] + (curve[i + 1] - curve[i - 1]) * t;
                    break;
                }
            }

            // A worse judgement must never restore movement. A skipped head can
            // save at least as much as a late hit. Take the stronger bound, since
            // the late and skipped routes may be simplifying the same jumps.
            double timing = saved(end, ok + meh + misses) + saved(end + timing_points, meh + misses);
            // Small savings overlap with the existing score penalty. Once skipping
            // removes most of the movement, fade out the reward for isolated peaks.
            double remaining = motion * (2 - motion) * DiffUtils.Smoothstep(motion, 0, 0.5);
            return Math.Min(remaining, Math.Max(0, 1 - timing));

            double saved(int offset, int count)
            {
                if (count <= 0)
                    return 0;

                int j = 0;
                while (j < timing_points - 1 && (1 << j) < count)
                    j++;

                if (j == 0 || count >= (1 << j))
                    return curve[offset + j];

                double t = (double)count / (1 << (j - 1)) - 1;
                return curve[offset + j - 1] + (curve[offset + j] - curve[offset + j - 1]) * t;
            }
        }
    }
}
