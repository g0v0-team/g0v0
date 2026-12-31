// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// A working beatmap whose GetPlayableBeatmap returns an already converted, defaulted and modded beatmap
    /// instead of converting on demand.
    /// </summary>
    public interface IAlreadyPlayableWorkingBeatmap
    {
        /// <summary>
        /// Whether the mods passed to the difficulty calculator have already been applied to the returned beatmap.
        /// </summary>
        bool ModsAlreadyApplied { get; }
    }
}
