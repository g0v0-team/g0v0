// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Rulesets.Difficulty.Skills
{
    /// <summary>
    /// A constant or exponentially decaying interval of a trailing peak curve, in milliseconds.
    /// A zero decay time denotes a constant interval.
    /// </summary>
    public readonly record struct StrainPeak(double Start, double Span, double Top, double DecayTime)
    {
        public double End => Start + Span;

        public double ValueAt(double time) => DecayTime > 0 ? Top * Math.Exp((Start - time) / DecayTime) : Top;
    }
}
