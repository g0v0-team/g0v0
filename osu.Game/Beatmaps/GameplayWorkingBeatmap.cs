// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Threading;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Beatmaps
{
    /// <summary>
    /// Exposes the playable objects to difficulty calculation without applying defaults or mods again.
    /// </summary>
    public sealed class GameplayWorkingBeatmap : FlatWorkingBeatmap, IAlreadyPlayableWorkingBeatmap
    {
        public bool ModsAlreadyApplied => true;

        public GameplayWorkingBeatmap(IBeatmap beatmap)
            : base(beatmap)
        {
        }

        public override IBeatmap GetPlayableBeatmap(IRulesetInfo ruleset, IReadOnlyList<Mod> mods, CancellationToken cancellationToken)
            => GetBeatmap();
    }
}
