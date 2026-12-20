// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Configuration
{
    /// <summary>
    /// The overall visual language used by the game interface.
    /// </summary>
    public enum InterfaceStyle
    {
        /// <summary>
        /// The classic dark interface.
        /// </summary>
        [LocalisableDescription(typeof(UserInterfaceStrings), nameof(UserInterfaceStrings.InterfaceStyleClassic))]
        Classic,

        /// <summary>
        /// The light glass interface. Only screens which have been adapted for it are changed;
        /// other screens continue to use the classic layout.
        /// </summary>
        [LocalisableDescription(typeof(UserInterfaceStrings), nameof(UserInterfaceStrings.InterfaceStyleGlass))]
        Glass,
    }
}
