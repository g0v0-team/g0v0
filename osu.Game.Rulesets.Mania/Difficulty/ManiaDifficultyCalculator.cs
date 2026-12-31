// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Extensions;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Difficulty.Preprocessing;
using osu.Game.Rulesets.Mania.Difficulty.Skills;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mania.Scoring;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Mania.Difficulty
{
    public class ManiaDifficultyCalculator : DifficultyCalculator
    {
        private readonly bool isForCurrentRuleset;

        public override int Version => 20261228;

        public ManiaDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
            isForCurrentRuleset = beatmap.BeatmapInfo.Ruleset.MatchesOnlineID(ruleset);
        }

        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        {
            if (beatmap.HitObjects.Count == 0)
                return new ManiaDifficultyAttributes { Mods = mods };

            var sunny = skills.OfType<SunnySkill>().Single();

            ManiaDifficultyAttributes attributes = new ManiaDifficultyAttributes
            {
                StarRating = sunny.DifficultyValue(),
                Variety = sunny.VarietyValue(),
                AccScalar = sunny.AccScalarValue(),
                TotalNotes = beatmap.HitObjects.Count,
                FlooredStarRating = sunny.FlooredStarRatingValue(),
                ReferenceWindowRatio = ReferenceWindowRatioFor(beatmap),
                MashCurve = sunny.MashCurveValue(),
                Mods = mods,
                MaxCombo = beatmap.HitObjects.Sum(maxComboForObject),
            };

            return attributes;
        }

        private static int maxComboForObject(HitObject hitObject)
        {
            if (hitObject is HoldNote hold)
                return 1 + (int)((hold.EndTime - hold.StartTime) / 100);

            return 1;
        }

        protected override Mod CreatePlayableMod(Mod mod)
        {
            if (mod is not ModDifficultyAdjust adjust)
                return base.CreatePlayableMod(mod);

            var within = adjust.CreateWithinNormalLimits();

            // An overall difficulty below the normal limit widens the hit windows and makes the beatmap easier, so it is rated as set.
            // Above the limit it is rated at the limit.
            if (adjust is ManiaModDifficultyAdjust maniaAdjust && within is ManiaModDifficultyAdjust maniaWithin
                && maniaAdjust.OverallDifficulty.Value is float od && maniaWithin.OverallDifficulty.Value is float limit && od < limit)
            {
                maniaWithin.ExtendedLimits.Value = true;
                maniaWithin.OverallDifficulty.Value = od;
            }

            return within;
        }

        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
        {
            var sortedObjects = beatmap.HitObjects.ToArray();
            int totalColumns = ((ManiaBeatmap)beatmap).TotalColumns;

            double clockRate = ModUtils.CalculateRateWithMods(mods);

            // Wind Up and Wind Down change the rate over the beatmap. Time every object as it is played.
            var ramp = mods.OfType<ModTimeRamp>().FirstOrDefault();

            // The Sunny rework reads notes by time, then column.
            sortedObjects = sortedObjects.OrderBy(h => h.StartTime).ThenBy(h => ((ManiaHitObject)h).Column).ToArray();

            List<DifficultyHitObject> objects = new List<DifficultyHitObject>(beatmap.HitObjects.Count);
            List<DifficultyHitObject>[] perColumnObjects = new List<DifficultyHitObject>[totalColumns];

            for (int column = 0; column < totalColumns; column++)
                perColumnObjects[column] = new List<DifficultyHitObject>();

            // Every note counts, the first one included, which is its own previous object.
            for (int i = 0; i < sortedObjects.Length; i++)
            {
                var current = sortedObjects[i];
                var last = sortedObjects[Math.Max(0, i - 1)];

                var currentObject = ramp == null
                    ? new ManiaDifficultyHitObject(current, last, clockRate, objects, perColumnObjects, objects.Count)
                    : new ManiaDifficultyHitObject(current, last, ramp.ApplyToRate(current.StartTime), ramp.ToPlayTime, objects, perColumnObjects, objects.Count);

                objects.Add(currentObject);
                perColumnObjects[currentObject.Column].Add(currentObject);
            }

            return objects;
        }

        // Sorting is done in CreateDifficultyHitObjects, since the full list of hitobjects is required.
        protected override IEnumerable<DifficultyHitObject> SortObjects(IEnumerable<DifficultyHitObject> input) => input;

        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => new Skill[]
        {
            new SunnySkill(mods, ((ManiaBeatmap)beatmap).TotalColumns, beatmap.HitObjects.Count, greatHitWindow(beatmap, mods), mods.Any(m => m is ModClassic),
                ReferenceWindowRatioFor(beatmap))
        };

        /// <summary>
        /// The overall difficulty below which mashing is accounted for. At and above it, hit windows are tight enough that mashing gains nothing.
        /// </summary>
        public const double MASH_REFERENCE_OVERALL_DIFFICULTY = 8;

        /// <summary>
        /// The great window at <see cref="MASH_REFERENCE_OVERALL_DIFFICULTY"/> over the one at this overall difficulty, both without mods, at most 1.
        /// Mods scale both windows alike, so the ratio holds for the window the player has.
        /// </summary>
        internal static double ReferenceWindowRatioFor(IBeatmap beatmap)
        {
            // Classic converts use a discrete Great window, not the ordinary OD curve.
            // Read the applied note settings so the reference uses the same judging configuration.
            foreach (var hitObject in beatmap.HitObjects)
            {
                var windows = hitObject is HoldNote hold ? hold.Head.HitWindows : hitObject.HitWindows;
                if (windows is not ManiaHitWindows applied)
                    continue;

                if (applied.ClassicModActive && applied.IsConvert && !applied.ScoreV2Active)
                {
                    var classicReference = new ManiaHitWindows
                    {
                        ClassicModActive = true,
                        IsConvert = true,
                        SpeedMultiplier = applied.SpeedMultiplier,
                        DifficultyMultiplier = applied.DifficultyMultiplier,
                    };
                    classicReference.SetDifficulty(MASH_REFERENCE_OVERALL_DIFFICULTY);
                    return Math.Min(1, classicReference.WindowFor(HitResult.Great) / applied.WindowFor(HitResult.Great));
                }

                break;
            }

            var atReference = new ManiaHitWindows();
            atReference.SetDifficulty(MASH_REFERENCE_OVERALL_DIFFICULTY);
            var atBeatmap = new ManiaHitWindows();
            atBeatmap.SetDifficulty(beatmap.Difficulty.OverallDifficulty);
            return Math.Min(1, atReference.WindowFor(HitResult.Great) / atBeatmap.WindowFor(HitResult.Great));
        }

        /// <summary>
        /// The great hit window in real time, as the first note is judged with every mod applied.
        /// Hit windows are in map time: rate mods widen them there so that they stay the same in real time,
        /// and ramps leave them as they are, so dividing by the rate gives the window the player has.
        /// </summary>
        private static double greatHitWindow(IBeatmap beatmap, Mod[] mods)
            => greatHitWindowInMapTime(beatmap) / ModUtils.CalculateEffectiveRateWithMods(mods);

        private static double greatHitWindowInMapTime(IBeatmap beatmap)
        {
            foreach (var hitObject in beatmap.HitObjects)
            {
                var windows = hitObject is HoldNote hold ? hold.Head.HitWindows : hitObject.HitWindows;

                if (windows is ManiaHitWindows)
                    return windows.WindowFor(HitResult.Great);
            }

            var fallback = new ManiaHitWindows();
            fallback.SetDifficulty(beatmap.Difficulty.OverallDifficulty);
            return fallback.WindowFor(HitResult.Great);
        }

        protected override Mod[] DifficultyAdjustmentMods
        {
            get
            {
                var mods = new Mod[]
                {
                    new ManiaModDoubleTime(),
                    new ManiaModHalfTime(),
                    new ManiaModEasy(),
                    new ManiaModHardRock(),
                };

                if (isForCurrentRuleset)
                    return mods;

                // if we are a convert, we can be played in any key mod.
                return mods.Concat(new Mod[]
                {
                    new ManiaModKey1(),
                    new ManiaModKey2(),
                    new ManiaModKey3(),
                    new ManiaModKey4(),
                    new ManiaModKey5(),
                    new MultiMod(new ManiaModKey5(), new ManiaModDualStages()),
                    new ManiaModKey6(),
                    new MultiMod(new ManiaModKey6(), new ManiaModDualStages()),
                    new ManiaModKey7(),
                    new MultiMod(new ManiaModKey7(), new ManiaModDualStages()),
                    new ManiaModKey8(),
                    new MultiMod(new ManiaModKey8(), new ManiaModDualStages()),
                    new ManiaModKey9(),
                    new MultiMod(new ManiaModKey9(), new ManiaModDualStages()),
                }).ToArray();
            }
        }
    }
}
