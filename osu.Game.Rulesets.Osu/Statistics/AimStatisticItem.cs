// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Localisation;
using osu.Game.Screens.Ranking.Statistics;

namespace osu.Game.Rulesets.Osu.Statistics
{
    internal partial class AimStatisticItem : SimpleStatisticItem, IHasTooltip
    {
        public LocalisableString TooltipText { get; }

        public AimStatisticItem(LocalisableString title, double value, LocalisableString tooltip)
            : base(title)
        {
            Value = value.ToLocalisableString("N2");
            TooltipText = tooltip;
        }
    }
}
