// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Osu.Statistics
{
    internal static class PerformanceTimeline
    {
        public readonly record struct Sample(double Time, double PP, int Combo, HitResult Result)
        {
            public bool IsSliderBreak => Result != HitResult.Miss && Result.BreaksCombo();
        }

        public static bool HasTimeSpan(IReadOnlyList<HitEvent> events)
        {
            if (events.Count < 2)
                return false;

            double start = events[0].HitObject.GetEndTime();
            double end = events[^1].HitObject.GetEndTime();
            return double.IsFinite(end - start) && end > start;
        }

        public static List<Sample> Calculate(ScoreInfo score, IBeatmap beatmap, List<TimedDifficultyAttributes> difficulty, CancellationToken token)
        {
            var samples = new List<Sample>(score.HitEvents.Count);
            var calculator = ModSpecificCalculation.CreatePerformanceCalculator(new OsuRuleset());
            if (difficulty.Count == 0 || calculator == null)
                return samples;

            using var processor = new OsuScoreProcessor();
            processor.Mods.Value = score.Mods;
            if (score.IsLegacyScore && !processor.ScoreV2Active)
                processor.ScoreV1Active = true;

            processor.ApplyBeatmap(beatmap);
            var live = new ScoreInfo(score.BeatmapInfo, score.Ruleset) { Mods = score.Mods };

            // Keep judgement order, including nested slider objects. Sorting by object time would
            // move early hits past late hits and change the combo on either side of a break.
            foreach (var e in score.HitEvents)
            {
                token.ThrowIfCancellationRequested();
                var obj = e.HitObject;
                processor.ApplyResult(new JudgementResult(obj, obj.Judgement) { Type = e.Result });

                if (e.Result.IsBonus() || !e.Result.IsScorable())
                    continue;

                double time = obj.GetEndTime() + e.TimeOffset;
                if (!double.IsFinite(time))
                    continue;

                // A non-classic slider's parent only supplies an IgnoreHit/IgnoreMiss. Fold its
                // final difficulty update into the tail so the tooltip retains the tail judgement.
                var snapshot = obj is SliderTailCircle { Parent: Slider slider } && !slider.Judgement.MaxResult.IsScorable() ? slider : obj;
                var attributes = TimedDifficultyAttributes.ForHitObject(difficulty, snapshot);
                processor.PopulateScore(live);
                double pp = calculator.Calculate(live, attributes).Total;
                if (!double.IsFinite(pp))
                    continue;

                if (samples.Count > 0)
                    time = Math.Max(time, samples[^1].Time);

                samples.Add(new Sample(time, pp, live.Combo, e.Result));
            }

            return samples;
        }
    }
}
