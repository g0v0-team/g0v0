// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Users;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    /// <summary>
    /// Rates a score with misses as a full combo on the beatmap made of the objects that were hit.
    /// </summary>
    /// <remarks>
    /// A player who misses half of a map that is hard all the way through has in effect played an easier map: the half they hit.
    /// As many objects as were missed are removed, the ones that leave the easiest map (see <see cref="Thin"/>), and the
    /// remaining map is rated with no misses.
    /// The difficulty of such thinned maps is calculated ahead of time for a few kept fractions (<see cref="KEEP_FRACTIONS"/>),
    /// and a score's pp is interpolated between the two nearest. A score is never worth more than it is on the full map.
    /// Relax rates misses by its own route and does not use this.
    /// </remarks>
    public static class OsuThinning
    {
        /// <summary>
        /// The fractions of a beatmap's circles and sliders kept in the thinned difficulties. A score that kept more than the
        /// last of them is rated on the full map only.
        /// </summary>
        public static readonly double[] KEEP_FRACTIONS = { 0.02, 0.05, 0.1, 0.15, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8 };

        /// <summary>
        /// The numbers of circles and sliders to keep out of <paramref name="count"/>, one for each of <see cref="KEEP_FRACTIONS"/>
        /// that gives a new number.
        /// </summary>
        public static int[] KeptCounts(int count)
        {
            if (count < 2)
                return Array.Empty<int>();

            return KEEP_FRACTIONS.Select(f => Math.Clamp((int)Math.Round(f * count), 1, count - 1)).Distinct().ToArray();
        }

        /// <summary>
        /// The time between two objects below which the speed between them is counted as if it were this long, in milliseconds.
        /// </summary>
        public const double MIN_DELTA_TIME = 25;

        /// <summary>
        /// The normalised distance added to every movement when choosing what to keep, so that between subsets that move the
        /// cursor equally little the one with fewer and further-spaced objects is kept.
        /// </summary>
        public const double MOVEMENT_OFFSET = 50;

        /// <summary>
        /// Keeps the <paramref name="keep"/> circles and sliders in <paramref name="objects"/> that are easiest to play in a row,
        /// and every spinner.
        /// </summary>
        /// <remarks>
        /// The missed objects are not known, so the easiest subset is taken: a player who misses half of a map most likely
        /// hit what they could move to in time. Objects are removed one at a time, each time the one whose removal lowers the
        /// sum over consecutive objects of (normalised distance + <see cref="MOVEMENT_OFFSET"/>) / time the most.
        /// This rates back-and-forth jumps missed on one side as a stack, and a map that hides easy objects among hard ones
        /// as those easy objects, wherever they sit in the map.
        /// Each subset is taken from the one that kept more, so a score that missed more is rated on fewer of the same objects.
        /// </remarks>
        public static List<HitObject> Thin(IEnumerable<HitObject> objects, int keep)
        {
            var all = objects.ToList();
            var chain = all.Where(h => h is not Spinner).Cast<OsuHitObject>().ToList();
            int count = chain.Count;

            if (keep >= count)
                return all;

            int[] previous = new int[count];
            int[] next = new int[count];
            int[] version = new int[count];
            bool[] removed = new bool[count];

            for (int i = 0; i < count; i++)
            {
                previous[i] = i - 1;
                next[i] = i + 1 < count ? i + 1 : -1;
            }

            double speed(int from, int to)
            {
                if (from < 0 || to < 0)
                    return 0;

                var start = chain[from];
                var end = chain[to];
                double distance = (end.StackedPosition - start.StackedEndPosition).Length * OsuDifficultyHitObject.NORMALISED_RADIUS / end.Radius;
                double time = Math.Max(end.StartTime - start.StartTime, MIN_DELTA_TIME);

                return (distance + MOVEMENT_OFFSET) / time;
            }

            double saving(int i) => speed(previous[i], i) + speed(i, next[i]) - speed(previous[i], next[i]);

            // Ties go to the earlier object, so the result does not depend on the queue.
            var queue = new PriorityQueue<(int index, int version), (double saving, int index)>(
                Comparer<(double saving, int index)>.Create((a, b) => a.saving != b.saving ? b.saving.CompareTo(a.saving) : a.index.CompareTo(b.index)));

            for (int i = 0; i < count; i++)
                queue.Enqueue((i, 0), (saving(i), i));

            int left = count;

            while (left > keep && queue.TryDequeue(out var item, out _))
            {
                int i = item.index;

                if (removed[i] || item.version != version[i])
                    continue;

                removed[i] = true;
                left--;

                int before = previous[i];
                int after = next[i];

                if (before >= 0)
                    next[before] = after;
                if (after >= 0)
                    previous[after] = before;

                foreach (int neighbour in new[] { before, after })
                {
                    if (neighbour < 0)
                        continue;

                    version[neighbour]++;
                    queue.Enqueue((neighbour, version[neighbour]), (saving(neighbour), neighbour));
                }
            }

            var kept = new HashSet<HitObject>(chain.Where((_, i) => !removed[i]));
            return all.Where(h => h is Spinner || kept.Contains(h)).ToList();
        }

        /// <summary>
        /// Rates <paramref name="score"/> on the thinned beatmap and returns that rating if it is lower than <paramref name="full"/>.
        /// </summary>
        /// <param name="score">The score.</param>
        /// <param name="attributes">The difficulty of the full beatmap, with its thinned difficulties.</param>
        /// <param name="full">The score's rating on the full beatmap.</param>
        /// <param name="rate">Rates a score against difficulty attributes, without thinning.</param>
        public static T Apply<T>(IScoreInfo score, OsuDifficultyAttributes attributes, T full, Func<IScoreInfo, OsuDifficultyAttributes, T> rate)
            where T : OsuPerformanceAttributes
        {
            int misses = score.Statistics.GetValueOrDefault(HitResult.Miss);
            int count = attributes.HitCircleCount + attributes.SliderCount;
            int points = attributes.ThinnedDifficultyCount;

            if (misses <= 0 || count < 2 || points == 0)
                return full;

            int keep = count - Math.Min(misses, count - 1);

            // Kept counts of the thinned difficulties, in increasing order.
            int upper = -1;

            for (int i = 0; i < points; i++)
            {
                if (kept(attributes.GetThinnedDifficulty(i)) >= keep)
                {
                    upper = i;
                    break;
                }
            }

            if (upper < 0)
            {
                // Kept more than the last thinned difficulty: rate on the full map only, unless exactly on it.
                return full;
            }

            var high = attributes.GetThinnedDifficulty(upper);
            T highRating = rateThinned(score, attributes, high, keep, rate);
            T result;

            if (kept(high) == keep || upper == 0)
                result = highRating;
            else
            {
                var low = attributes.GetThinnedDifficulty(upper - 1);
                T lowRating = rateThinned(score, attributes, low, keep, rate);
                double t = (double)(keep - kept(low)) / (kept(high) - kept(low));

                result = t >= 0.5 ? highRating : lowRating;
                result.Aim = interpolate(lowRating.Aim, highRating.Aim, t);
                result.Speed = interpolate(lowRating.Speed, highRating.Speed, t);
                result.Accuracy = interpolate(lowRating.Accuracy, highRating.Accuracy, t);
                result.Flashlight = interpolate(lowRating.Flashlight, highRating.Flashlight, t);
                result.Reading = interpolate(lowRating.Reading, highRating.Reading, t);
                result.Total = interpolate(lowRating.Total, highRating.Total, t);
            }

            // Any subset of what was hit could have been hit with more misses, so missing more can never be rated higher:
            // also rate the score on every thinned difficulty that kept more, and keep the lowest.
            for (int i = kept(high) == keep || upper == 0 ? upper + 1 : upper; i < points; i++)
            {
                // Rated afresh: the interpolation above may have written into the high rating.
                var other = rateThinned(score, attributes, attributes.GetThinnedDifficulty(i), keep, rate);

                if (other.Total < result.Total)
                    result = other;
            }

            return result.Total < full.Total ? result : full;
        }

        private static int kept(OsuDifficultyAttributes thinned) => thinned.HitCircleCount + thinned.SliderCount;

        // Log-linear, as pp scales roughly geometrically with the number of objects kept.
        private static double interpolate(double low, double high, double t)
        {
            if (low > 0 && high > 0)
                return Math.Exp(Math.Log(low) + (Math.Log(high) - Math.Log(low)) * t);

            return low + (high - low) * t;
        }

        /// <summary>
        /// Rates the score's hits as a full combo on a thinned beatmap, with its hit counts scaled to the objects that beatmap kept.
        /// </summary>
        private static T rateThinned<T>(IScoreInfo score, OsuDifficultyAttributes full, OsuDifficultyAttributes thinned, int keep, Func<IScoreInfo, OsuDifficultyAttributes, T> rate)
        {
            int count = full.HitCircleCount + full.SliderCount;
            int thinnedKept = kept(thinned);

            var statistics = new Dictionary<HitResult, int>(score.Statistics);

            int great = statistics.GetValueOrDefault(HitResult.Great);
            int ok = statistics.GetValueOrDefault(HitResult.Ok);
            int meh = statistics.GetValueOrDefault(HitResult.Meh);
            int hits = great + ok + meh;

            if (hits > 0)
            {
                // The hits fill the objects kept, spinners included.
                double scale = (double)(thinnedKept + full.SpinnerCount) / (keep + full.SpinnerCount);
                int target = Math.Max(1, (int)Math.Round(hits * scale));
                int scaledOk = (int)Math.Round(ok * (double)target / hits);
                int scaledMeh = Math.Min(target - scaledOk, (int)Math.Round(meh * (double)target / hits));

                statistics[HitResult.Great] = target - scaledOk - scaledMeh;
                statistics[HitResult.Ok] = scaledOk;
                statistics[HitResult.Meh] = scaledMeh;
            }

            statistics[HitResult.Miss] = 0;

            if (statistics.TryGetValue(HitResult.SliderTailHit, out int tails))
                statistics[HitResult.SliderTailHit] = Math.Min(tails, thinned.SliderCount);

            if (statistics.TryGetValue(HitResult.LargeTickMiss, out int tickMisses))
                statistics[HitResult.LargeTickMiss] = (int)Math.Round((double)tickMisses * thinnedKept / count);

            // Dropping the misses can only raise accuracy. Keep the score's own accuracy, which counts slider ticks, as a floor.
            double hitAccuracy = hits == 0 ? 0 : (300.0 * great + 100.0 * ok + 50.0 * meh) / (300.0 * hits);

            return rate(new ThinnedScore(score, statistics, thinned.MaxCombo, Math.Max(score.Accuracy, hitAccuracy)), thinned);
        }

        private class ThinnedScore : IScoreInfo
        {
            private readonly IScoreInfo score;

            public ThinnedScore(IScoreInfo score, IReadOnlyDictionary<HitResult, int> statistics, int maxCombo, double accuracy)
            {
                this.score = score;
                Statistics = statistics;
                MaxCombo = maxCombo;
                Accuracy = accuracy;
            }

            public long OnlineID => score.OnlineID;
            public IUser User => score.User;
            public long TotalScore => score.TotalScore;
            public int MaxCombo { get; }
            public double Accuracy { get; }
            public long LegacyOnlineID => score.LegacyOnlineID;

            // The legacy total score belongs to the full map, so the thinned rating estimates combo breaks from combo alone.
            public long? LegacyTotalScore => null;

            public DateTimeOffset Date => score.Date;
            public double? PP => null;
            public IBeatmapInfo? Beatmap => score.Beatmap;
            public IRulesetInfo Ruleset => score.Ruleset;
            public ScoreRank Rank => score.Rank;
            public IEnumerable<IConfiguredMod> Mods => score.Mods;
            public IReadOnlyDictionary<HitResult, int> Statistics { get; }
            public IReadOnlyDictionary<HitResult, int> MaximumStatistics => score.MaximumStatistics;
            public bool IsReplayAvailable => score.IsReplayAvailable;
        }
    }
}
