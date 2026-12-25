// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;

namespace osu.Game.Screens.Manage
{
    /// <summary>
    /// The menu bar shown at the top of the manage screen, in the same style as the editor's menu bar.
    /// </summary>
    public partial class ManageMenuBar : ScreenMenuBar
    {
        public ManageMenuBar()
            : base(OsuIcon.ArrowCycle, ManageScreenStrings.WordmarkPrefix, ManageScreenStrings.WordmarkSuffix)
        {
        }
    }
}
