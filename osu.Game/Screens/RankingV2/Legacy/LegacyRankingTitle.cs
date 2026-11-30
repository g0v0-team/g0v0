// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Scoring;
using osu.Game.Skinning;

namespace osu.Game.Screens.RankingV2.Legacy
{
    /// <summary>
    /// The skin's ranking-title, or the classic skin's when it has none. Like the legacy client, nothing is drawn when neither has one.
    /// </summary>
    /// <seealso href="https://github.com/peppy/osu-the legacy client-reference/blob/6b3838c41c4b8005cadf7db0b503ae967776d9f9/the game/GameModes/Ranking/#L671-L675"/>
    public partial class LegacyRankingTitle : CompositeDrawable, ISerialisableDrawable
    {
        // Note that `IBindable<IScoreInfo>` is resolved as required but not used
        // in order to constrain the ability to place this skinnable component to the results screen.
        [BackgroundDependencyLoader]
        private void load(IBindable<IScoreInfo> _, ISkinSource skin, SkinManager? skins)
        {
            AutoSizeAxes = Axes.Both;

            var texture = skin.GetStableTexture(@"ranking-title") ?? skins?.DefaultClassicSkin.GetStableTexture(@"ranking-title");

            InternalChild = texture == null ? Empty() : new Sprite { Texture = texture };
        }

        #region ISerialisableDrawable

        public bool UsesFixedAnchor { get; set; }

        #endregion
    }
}
