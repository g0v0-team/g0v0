// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Screens.Play.HUD
{
    public abstract partial class PerformancePointsCounter : RollingCounter<int>
    {
        public bool UsesFixedAnchor { get; set; }

        [Resolved]
        private ScoreProcessor? scoreProcessor { get; set; }

        [Resolved]
        private GameplayState? gameplayState { get; set; }

        private List<TimedDifficultyAttributes>? timedAttributes;

        private readonly CancellationTokenSource loadCancellationSource = new CancellationTokenSource();

        private JudgementResult? lastJudgement;
        private PerformanceCalculator? performanceCalculator;
        private ScoreInfo? scoreInfo;

        private Mod[]? clonedMods;

        [BackgroundDependencyLoader]
        private void load(BeatmapDifficultyCache difficultyCache)
        {
            if (gameplayState != null)
            {
                performanceCalculator = ModSpecificCalculation.CreatePerformanceCalculator(gameplayState.Ruleset);
                clonedMods = gameplayState.Mods.Select(m => m.DeepClone()).ToArray();

                scoreInfo = new ScoreInfo(gameplayState.Score.ScoreInfo.BeatmapInfo, gameplayState.Score.ScoreInfo.Ruleset) { Mods = clonedMods };

                // Re-run the conversion with the calculator's playable mods so difficulty and pp use
                // the same bounded values as post-play calculation (extended difficulty limits).
                IWorkingBeatmap difficultyWorkingBeatmap = canReconvertSource(gameplayState)
                    ? gameplayState.SourceWorkingBeatmap!
                    : new GameplayWorkingBeatmap(gameplayState.Beatmap);
                difficultyCache.GetTimedDifficultyAttributesAsync(difficultyWorkingBeatmap, gameplayState.Ruleset, clonedMods, loadCancellationSource.Token)
                               .ContinueWith(task => Schedule(() =>
                               {
                                   timedAttributes = task.GetResultSafely();

                                   IsValid = true;

                                   if (lastJudgement != null)
                                       onJudgementChanged(lastJudgement);
                               }), TaskContinuationOptions.OnlyOnRanToCompletion);
            }
        }

        private static bool canReconvertSource(GameplayState state)
        {
            if (state.SourceWorkingBeatmap is not { } source || source is DummyWorkingBeatmap || !source.BeatmapLoaded)
                return false;

            // Converting native ruleset objects reuses the same instances. Difficulty calculation runs
            // off the update thread, so re-applying defaults to objects the live gameplay beatmap still
            // owns would clear and rebuild their nested objects underneath loaded drawables.
            var gameplayObjects = new HashSet<HitObject>(state.Beatmap.HitObjects);

            foreach (var hitObject in source.Beatmap.HitObjects)
            {
                if (gameplayObjects.Contains(hitObject))
                    return false;
            }

            return true;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (scoreProcessor != null)
            {
                scoreProcessor.NewJudgement += onJudgementChanged;
                scoreProcessor.JudgementReverted += onJudgementChanged;
            }

            if (gameplayState?.LastJudgementResult.Value != null)
                onJudgementChanged(gameplayState.LastJudgementResult.Value);
        }

        public virtual bool IsValid { get; set; }

        private void onJudgementChanged(JudgementResult judgement)
        {
            lastJudgement = judgement;

            var attrib = getAttributeAtTime(judgement);

            if (gameplayState == null || attrib == null || scoreProcessor == null)
            {
                IsValid = false;
                return;
            }

            scoreProcessor.PopulateScore(scoreInfo!);
            Current.Value = (int)Math.Round(performanceCalculator?.Calculate(scoreInfo!, attrib).Total ?? 0, MidpointRounding.AwayFromZero);
            IsValid = true;
        }

        private DifficultyAttributes? getAttributeAtTime(JudgementResult judgement)
        {
            if (timedAttributes == null || timedAttributes.Count == 0)
                return null;

            return TimedDifficultyAttributes.ForHitObject(timedAttributes, judgement.HitObject);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (scoreProcessor != null)
            {
                scoreProcessor.NewJudgement -= onJudgementChanged;
                scoreProcessor.JudgementReverted -= onJudgementChanged;
            }

            loadCancellationSource.Cancel();
        }
    }
}
