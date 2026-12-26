// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    internal interface IAimSkill
    {
        bool IncludeSliders { get; }
        double DifficultyValue();
        double CountTopWeightedStrains(double difficultyValue);
        double CountTopWeightedSliders(double difficultyValue);
        double GetDifficultSliders();
    }
}
