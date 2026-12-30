// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Notifications
{
    /// <summary>
    /// A notification warning that debug logging is enabled when starting a non-debug build.
    /// </summary>
    public partial class DebugLogLevelNotification : HeadingNotification
    {
        public DebugLogLevelNotification()
            : base(FontAwesome.Solid.ExclamationTriangle)
        {
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours) => IconContent.Colour = colours.Yellow;

        protected override LocalisableString Heading => DebugSettingsStrings.DebugLogLevelNotificationHeading;

        protected override ColourInfo GetHeadingColour(OsuColour colours) => colours.Yellow;

        protected override void AddBody() => AddBodyParagraph(DebugSettingsStrings.DebugLogLevelWarning);
    }
}
