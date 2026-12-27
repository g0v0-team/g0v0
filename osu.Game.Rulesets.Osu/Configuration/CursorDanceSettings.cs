// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Threading;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Rulesets.Osu.Configuration
{
    public enum CursorDanceMover
    {
        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceMoverSpline))]
        Spline,

        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceMoverBezier))]
        Bezier,

        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceMoverHalfCircle))]
        HalfCircle,

        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceMoverLinear))]
        Linear,

        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceMoverAxis))]
        Axis,
    }

    public enum CursorDanceSpinnerMover
    {
        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceSpinnerMoverCircle))]
        Circle,

        [LocalisableDescription(typeof(RulesetSettingsStrings), nameof(RulesetSettingsStrings.CursorDanceSpinnerMoverHeart))]
        Heart,
    }

    /// <summary>
    /// Immutable snapshot of the cursor dance settings used while generating an autoplay replay.
    /// </summary>
    public sealed record CursorDanceConfig(bool Enabled, CursorDanceMover Mover, CursorDanceSpinnerMover SpinnerMover, double SpinnerRadius)
    {
        public static CursorDanceConfig Default { get; } = new CursorDanceConfig(false, CursorDanceMover.Spline, CursorDanceSpinnerMover.Circle, 80);
    }

    /// <summary>
    /// Exposes the live client ruleset cursor dance configuration to autoplay replay generation, which has no access to ruleset configuration.
    /// Detached configuration copies (such as replay export snapshots) never update this.
    /// </summary>
    public static class OsuCursorDanceSettingsProvider
    {
        private static CursorDanceConfig current = CursorDanceConfig.Default;

        public static CursorDanceConfig Current => Volatile.Read(ref current);

        public static void SetCurrent(CursorDanceConfig config) => Volatile.Write(ref current, config);
    }
}
