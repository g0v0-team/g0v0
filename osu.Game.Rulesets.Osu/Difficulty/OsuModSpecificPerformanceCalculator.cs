// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

namespace osu.Game.Rulesets.Osu.Difficulty
{
    /// <summary>
    /// Uses the dedicated Relax skill and its route penalties. Manual scores use the same
    /// calculation in both modes.
    /// </summary>
    public class OsuModSpecificPerformanceCalculator : OsuPerformanceCalculator
    {
        public const double RELAX_MULTIPLIER = 1.18;
        public const double RELAX_TOUCH_MOTION_EXPONENT = 0.5;

        private protected override bool UseRelaxSkill => true;
    }
}
