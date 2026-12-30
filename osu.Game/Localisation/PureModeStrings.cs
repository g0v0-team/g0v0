// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class PureModeStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.PureMode";

        /// <summary>
        /// "Hold to enter pure mode"
        /// </summary>
        public static LocalisableString HoldToEnter => new TranslatableString(getKey(@"hold_to_enter"), @"Hold to enter pure mode");

        /// <summary>
        /// "Hold to exit pure mode"
        /// </summary>
        public static LocalisableString HoldToExit => new TranslatableString(getKey(@"hold_to_exit"), @"Hold to exit pure mode");

        /// <summary>
        /// "Shuffle"
        /// </summary>
        public static LocalisableString Shuffle => new TranslatableString(getKey(@"shuffle"), @"Shuffle");

        /// <summary>
        /// "Song list"
        /// </summary>
        public static LocalisableString SongList => new TranslatableString(getKey(@"song_list"), @"Song list");

        /// <summary>
        /// "Pin bar"
        /// </summary>
        public static LocalisableString Pin => new TranslatableString(getKey(@"pin"), @"Pin bar");

        private static string getKey(string key) => $"{prefix}:{key}";
    }
}
