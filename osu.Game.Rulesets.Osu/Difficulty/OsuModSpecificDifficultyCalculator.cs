// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Skills;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Osu.Difficulty
{
    /// <summary>
    /// The mod-specific difficulty calculator for the osu! ruleset.
    /// </summary>
    /// <remarks>
    /// This extends the upstream calculator with fork-specific mod handling, most notably
    /// the dedicated <see cref="Relax"/> skill used by the Relax mod.
    /// </remarks>
    public class OsuModSpecificDifficultyCalculator : OsuDifficultyCalculator
    {
        public OsuModSpecificDifficultyCalculator(IRulesetInfo ruleset, IWorkingBeatmap beatmap)
            : base(ruleset, beatmap)
        {
        }

        private protected override OsuDifficultyCalculator CreateReferenceCalculator()
            => new OsuModSpecificDifficultyCalculator(TargetRulesetInfo, WorkingBeatmap);

        private protected override Skill CreateAimSkill(Mod[] mods, bool includeSliders) =>
            mods.Any(m => m is OsuModRelax) ? new Relax(mods, includeSliders) : base.CreateAimSkill(mods, includeSliders);

        protected override Mod[] DifficultyAdjustmentMods => new Mod[]
        {
            new OsuModTouchDevice(),
            new OsuModDoubleTime(),
            new OsuModHalfTime(),
            new OsuModEasy(),
            new OsuModHardRock(),
            new OsuModRelax(),
            new OsuModFlashlight(),
            new OsuModHidden(),
        };
    }
}
