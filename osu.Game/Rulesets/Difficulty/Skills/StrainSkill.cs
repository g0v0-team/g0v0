// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Rulesets.Difficulty.Skills
{
    /// <summary>
    /// A skill whose strain jumps at each object and decays exponentially in between, rated from the peak strain over the
    /// trailing section (see <see cref="TrailingPeak"/>) instead of from sections aligned to absolute time.
    /// </summary>
    public abstract class StrainSkill : Skill
    {
        /// <summary>
        /// The fraction of strain left after one second. It must match the decay applied in <see cref="StrainValueAt"/>.
        /// </summary>
        protected abstract double StrainDecayBase { get; }

        /// <summary>
        /// The length of each strain section.
        /// </summary>
        protected virtual int SectionLength => 400;

        /// <summary>
        /// The weight by which each strain value decays.
        /// </summary>
        protected virtual double DecayWeight => 0.9;

        // The time of each object. The strain right after it is its object difficulty.
        private double origin;
        private readonly List<double> times = new List<double>();

        /// <summary>
        /// Rates a combined peak curve with the same window and rank weights as this skill.
        /// </summary>
        public double RatePeakCurve(DecreasingRearrangement curve) => curve.WeightedSum(SectionLength, rank => Math.Pow(DecayWeight, rank));

        public override double DifficultyValue() => RatePeakCurve(TrailingPeak.Curve(times, ObjectDifficulties, StrainDecayBase, SectionLength));

        /// <summary>
        /// The peak curve in time order, including silent intervals, for combining skills before ranking.
        /// </summary>
        public IEnumerable<StrainPeak> GetStrainPeaks() => TrailingPeak.Pieces(times, ObjectDifficulties, StrainDecayBase, SectionLength);

        protected StrainSkill(Mod[] mods)
            : base(mods)
        {
        }

        protected sealed override double ProcessInternal(DifficultyHitObject current)
        {
            if (times.Count == 0)
                origin = current.StartTime;

            times.Add(current.StartTime - origin);
            return StrainValueAt(current);
        }

        /// <summary>
        /// Returns the strain right after <paramref name="current"/>.
        /// </summary>
        protected abstract double StrainValueAt(DifficultyHitObject current);

        /// <summary>
        /// The sum of section peaks averaged over every alignment of the sections.
        /// </summary>
        protected double AverageSum() => TrailingPeak.AverageSum(times, ObjectDifficulties, StrainDecayBase, SectionLength);

        /// <summary>
        /// The weighted sum of sorted section peaks, with weights by rank, averaged over every alignment of the sections.
        /// </summary>
        protected double WeightedSum(Func<int, double> rankWeight)
            => TrailingPeak.Curve(times, ObjectDifficulties, StrainDecayBase, SectionLength).WeightedSum(SectionLength, rankWeight);

        /// <summary>
        /// The continuous weighted sum of the sorted strains, with the highest <paramref name="reducedLength"/> of them
        /// scaled up from <paramref name="reducedBaseline"/> and sorted again.
        /// </summary>
        protected double ReducedWeightedSum(double reducedLength, double reducedBaseline)
            => TrailingPeak.Curve(times, ObjectDifficulties, StrainDecayBase, SectionLength, true).ReducedWeightedSum(SectionLength, DecayWeight, reducedLength, reducedBaseline);

        /// <summary>
        /// Calculates the number of strains weighted against the top strain.
        /// </summary>
        public double CountTopWeightedStrains(double difficultyValue) => countTopWeighted(ObjectDifficulties, difficultyValue, ObjectDifficulties.Count);

        /// <summary>
        /// Calculates the number of slider strains weighted against the top strain.
        /// </summary>
        protected double CountTopWeightedSliders(IReadOnlyList<double> sliderStrains, double difficultyValue) => countTopWeighted(sliderStrains, difficultyValue, 0);

        private double countTopWeighted(IReadOnlyList<double> strains, double difficultyValue, double withoutTopStrain)
        {
            if (strains.Count == 0)
                return 0;

            double consistentTopStrain = difficultyValue * (1 - DecayWeight); // What would the top strain be if all strain values were identical

            if (consistentTopStrain == 0)
                return withoutTopStrain;

            // Use a weighted sum of all strains. Constants are arbitrary and give nice values
            return strains.Sum(s => DiffUtils.Logistic(s / consistentTopStrain, 0.88, 10, 1.1));
        }
    }
}
