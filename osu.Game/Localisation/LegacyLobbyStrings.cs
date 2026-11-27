// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// osu!stable's multiplayer lobby (<c>Lobby</c>, <c>LobbyMatch</c> and <c>JoinGameDialog</c>).
    /// </summary>
    public static class LegacyLobbyStrings
    {
        private const string prefix = @"g0v0.Game.Resources.Localisation.LegacyLobby";

        /// <summary>
        /// "Multiplayer Lobby"
        /// </summary>
        public static LocalisableString Header => new TranslatableString(getKey(@"header"), @"Multiplayer Lobby");

        /// <summary>
        /// "Showing {0} of {1} matches"
        /// </summary>
        public static LocalisableString FilteredMatches(int shown, int total) => new TranslatableString(getKey(@"filtered_matches"), @"Showing {0} of {1} matches", shown, total);

        /// <summary>
        /// "Loading..."
        /// </summary>
        public static LocalisableString Loading => new TranslatableString(getKey(@"loading"), @"Loading...");

        /// <summary>
        /// "There are no matches available."
        /// </summary>
        public static LocalisableString NoMatch => new TranslatableString(getKey(@"no_match"), @"There are no matches available.");

        /// <summary>
        /// "Click &#39;New Game&#39; to start a new game!"
        /// </summary>
        public static LocalisableString NoMatchHint => new TranslatableString(getKey(@"no_match_hint"), @"Click 'New Game' to start a new game!");

        /// <summary>
        /// "New Game"
        /// </summary>
        public static LocalisableString NewGame => new TranslatableString(getKey(@"new_game"), @"New Game");

        /// <summary>
        /// "Quick Join"
        /// </summary>
        public static LocalisableString QuickJoin => new TranslatableString(getKey(@"quick_join"), @"Quick Join");

        /// <summary>
        /// "Back to Menu"
        /// </summary>
        public static LocalisableString BackToMenu => new TranslatableString(getKey(@"back_to_menu"), @"Back to Menu");

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString All => new TranslatableString(getKey(@"all"), @"All");

        /// <summary>
        /// "Owned Beatmaps"
        /// </summary>
        public static LocalisableString OwnedBeatmaps => new TranslatableString(getKey(@"owned_beatmaps"), @"Owned Beatmaps");

        /// <summary>
        /// "Games with Friends"
        /// </summary>
        public static LocalisableString GamesWithFriends => new TranslatableString(getKey(@"games_with_friends"), @"Games with Friends");

        /// <summary>
        /// "Show Full"
        /// </summary>
        public static LocalisableString ShowFull => new TranslatableString(getKey(@"show_full"), @"Show Full");

        /// <summary>
        /// "Show Locked"
        /// </summary>
        public static LocalisableString ShowLocked => new TranslatableString(getKey(@"show_locked"), @"Show Locked");

        /// <summary>
        /// "Show In-Progress"
        /// </summary>
        public static LocalisableString ShowInProgress => new TranslatableString(getKey(@"show_in_progress"), @"Show In-Progress");

        /// <summary>
        /// "Search:"
        /// </summary>
        public static LocalisableString Search => new TranslatableString(getKey(@"search"), @"Search:");

        /// <summary>
        /// "(In Progress)"
        /// </summary>
        public static LocalisableString InProgress => new TranslatableString(getKey(@"in_progress"), @"(In Progress)");

        /// <summary>
        /// "Changing beatmap..."
        /// </summary>
        public static LocalisableString ChangingBeatmap => new TranslatableString(getKey(@"changing_beatmap"), @"Changing beatmap...");

        /// <summary>
        /// "Quick join failed!"
        /// </summary>
        public static LocalisableString QuickJoinFail => new TranslatableString(getKey(@"quick_join_fail"), @"Quick join failed!");

        /// <summary>
        /// "This match is full!"
        /// </summary>
        public static LocalisableString MatchFull => new TranslatableString(getKey(@"match_full"), @"This match is full!");

        /// <summary>
        /// "Joining match failed!"
        /// </summary>
        public static LocalisableString JoinFail => new TranslatableString(getKey(@"join_fail"), @"Joining match failed!");

        /// <summary>
        /// "Joining Game..."
        /// </summary>
        public static LocalisableString Joining => new TranslatableString(getKey(@"joining"), @"Joining Game...");

        /// <summary>
        /// "Joining this game requires a password..."
        /// </summary>
        public static LocalisableString PasswordRequired => new TranslatableString(getKey(@"password_required"), @"Joining this game requires a password...");

        /// <summary>
        /// "Password:"
        /// </summary>
        public static LocalisableString Password => new TranslatableString(getKey(@"password"), @"Password:");

        /// <summary>
        /// "Join Game"
        /// </summary>
        public static LocalisableString JoinGame => new TranslatableString(getKey(@"join_game"), @"Join Game");

        /// <summary>
        /// "Enter a password before attempting to start the game..."
        /// </summary>
        public static LocalisableString EnterPassword => new TranslatableString(getKey(@"enter_password"), @"Enter a password before attempting to start the game...");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
