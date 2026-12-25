// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Graphics.UserInterface;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;

namespace osu.Game.Screens.Edit.Components.Menus
{
    public partial class EditorMenuBar : ScreenMenuBar
    {
        public EditorMenuBar()
            : base(OsuIcon.EditCircle, @"g0v0!", @"editor")
        {
        }

        protected override DrawableMenuItem CreateDrawableMenuItem(MenuItem item) => new DrawableEditorBarMenuItem(item);

        internal partial class DrawableEditorBarMenuItem : DrawableMenuBarItem
        {
            public DrawableEditorBarMenuItem(MenuItem item)
                : base(item)
            {
            }
        }
    }
}
