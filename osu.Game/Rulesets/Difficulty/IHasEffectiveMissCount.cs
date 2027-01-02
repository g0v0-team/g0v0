// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Rulesets.Difficulty
{
    /// <summary>
    /// Performance attributes that report the miss count used by the performance calculator.
    /// </summary>
    public interface IHasEffectiveMissCount
    {
        double EffectiveMissCount { get; }
    }
}
