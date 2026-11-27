// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class UserInterfaceStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.UserInterface";

        /// <summary>
        /// "User Interface"
        /// </summary>
        public static LocalisableString UserInterfaceSectionHeader => new TranslatableString(getKey(@"user_interface_section_header"), @"User Interface");

        /// <summary>
        /// "Rotate cursor when dragging"
        /// </summary>
        public static LocalisableString CursorRotation => new TranslatableString(getKey(@"cursor_rotation"), @"Rotate cursor when dragging");

        /// <summary>
        /// "Menu cursor size"
        /// </summary>
        public static LocalisableString MenuCursorSize => new TranslatableString(getKey(@"menu_cursor_size"), @"Menu cursor size");

        /// <summary>
        /// "Menu tips"
        /// </summary>
        public static LocalisableString ShowMenuTips => new TranslatableString(getKey(@"show_menu_tips"), @"Menu tips");

        /// <summary>
        /// "Parallax"
        /// </summary>
        public static LocalisableString Parallax => new TranslatableString(getKey(@"parallax"), @"Parallax");

        /// <summary>
        /// "Hold-to-confirm activation time"
        /// </summary>
        public static LocalisableString HoldToConfirmActivationTime => new TranslatableString(getKey(@"hold_to_confirm_activation_time"), @"Hold-to-confirm activation time");

        /// <summary>
        /// "Main Menu"
        /// </summary>
        public static LocalisableString MainMenuHeader => new TranslatableString(getKey(@"main_menu_header"), @"Main Menu");

        /// <summary>
        /// "Interface voices"
        /// </summary>
        public static LocalisableString InterfaceVoices => new TranslatableString(getKey(@"interface_voices"), @"Interface voices");

        /// <summary>
        /// "g0v0! music theme"
        /// </summary>
        public static LocalisableString OsuMusicTheme => new TranslatableString(getKey(@"osu_music_theme"), @"g0v0! music theme");

        /// <summary>
        /// "Intro sequence"
        /// </summary>
        public static LocalisableString IntroSequence => new TranslatableString(getKey(@"intro_sequence"), @"Intro sequence");

        /// <summary>
        /// "Random"
        /// </summary>
        public static LocalisableString IntroRandom => new TranslatableString(getKey(@"intro_random"), @"Random");

        /// <summary>
        /// "Background source"
        /// </summary>
        public static LocalisableString BackgroundSource => new TranslatableString(getKey(@"background_source"), @"Background source");

        /// <summary>
        /// "Seasonal backgrounds"
        /// </summary>
        public static LocalisableString SeasonalBackgrounds => new TranslatableString(getKey(@"seasonal_backgrounds"), @"Seasonal backgrounds");

        /// <summary>
        /// "Song Select"
        /// </summary>
        public static LocalisableString SongSelectHeader => new TranslatableString(getKey(@"song_select_header"), @"Song Select");

        /// <summary>
        /// "Right mouse drag to absolute scroll"
        /// </summary>
        public static LocalisableString RightMouseScroll => new TranslatableString(getKey(@"right_mouse_scroll"), @"Right mouse drag to absolute scroll");

        /// <summary>
        /// "Show converts"
        /// </summary>
        public static LocalisableString ShowConverts => new TranslatableString(getKey(@"show_converts"), @"Show converts");

        /// <summary>
        /// "Show converted beatmaps"
        /// </summary>
        public static LocalisableString ShowConvertedBeatmaps => new TranslatableString(getKey(@"show_converted_beatmaps"), @"Show converted beatmaps");

        /// <summary>
        /// "Display beatmaps from"
        /// </summary>
        public static LocalisableString StarsMinimum => new TranslatableString(getKey(@"stars_minimum"), @"Display beatmaps from");

        /// <summary>
        /// "up to"
        /// </summary>
        public static LocalisableString StarsMaximum => new TranslatableString(getKey(@"stars_maximum"), @"up to");

        /// <summary>
        /// "Random selection algorithm"
        /// </summary>
        public static LocalisableString RandomSelectionAlgorithm => new TranslatableString(getKey(@"random_selection_algorithm"), @"Random selection algorithm");

        /// <summary>
        /// "Mod select hotkey style"
        /// </summary>
        public static LocalisableString ModSelectHotkeyStyle => new TranslatableString(getKey(@"mod_select_hotkey_style"), @"Mod select hotkey style");

        /// <summary>
        /// "Automatically focus search text box in mod select"
        /// </summary>
        public static LocalisableString ModSelectTextSearchStartsActive => new TranslatableString(getKey(@"mod_select_text_search_starts_active"), @"Automatically focus search text box in mod select");

        /// <summary>
        /// "no limit"
        /// </summary>
        public static LocalisableString NoLimit => new TranslatableString(getKey(@"no_limit"), @"no limit");

        /// <summary>
        /// "Beatmap (with storyboard / video)"
        /// </summary>
        public static LocalisableString BeatmapWithStoryboard => new TranslatableString(getKey(@"beatmap_with_storyboard"), @"Beatmap (with storyboard / video)");

        /// <summary>
        /// "Always"
        /// </summary>
        public static LocalisableString AlwaysSeasonalBackground => new TranslatableString(getKey(@"always_seasonal_backgrounds"), @"Always");

        /// <summary>
        /// "Never"
        /// </summary>
        public static LocalisableString NeverSeasonalBackground => new TranslatableString(getKey(@"never_seasonal_backgrounds"), @"Never");

        /// <summary>
        /// "Sometimes"
        /// </summary>
        public static LocalisableString SometimesSeasonalBackground => new TranslatableString(getKey(@"sometimes_seasonal_backgrounds"), @"Sometimes");

        /// <summary>
        /// "Sequential"
        /// </summary>
        public static LocalisableString SequentialHotkeyStyle => new TranslatableString(getKey(@"mods_sequential_hotkeys"), @"Sequential");

        /// <summary>
        /// "Classic"
        /// </summary>
        public static LocalisableString ClassicHotkeyStyle => new TranslatableString(getKey(@"mods_classic_hotkeys"), @"Classic");

        /// <summary>
        /// "Never repeat"
        /// </summary>
        public static LocalisableString NeverRepeat => new TranslatableString(getKey(@"never_repeat_random"), @"Never repeat");

        /// <summary>
        /// "True random"
        /// </summary>
        public static LocalisableString TrueRandom => new TranslatableString(getKey(@"true_random"), @"True random");

        /// <summary>
        /// "Selected Mods"
        /// </summary>
        public static LocalisableString SelectedMods => new TranslatableString(getKey(@"selected_mods"), @"Selected Mods");

        /// <summary>
        /// "hold for menu"
        /// </summary>
        public static LocalisableString HoldForMenu => new TranslatableString(getKey(@"hold_for_menu"), @"hold for menu");

        /// <summary>
        /// "press for menu"
        /// </summary>
        public static LocalisableString PressForMenu => new TranslatableString(getKey(@"press_for_menu"), @"press for menu");

        /// <summary>
        /// "Device"
        /// </summary>
        public static LocalisableString Device => new TranslatableString(getKey(@"device"), @"Device");

        /// <summary>
        /// "Show hidden"
        /// </summary>
        public static LocalisableString ShowHidden => new TranslatableString(getKey(@"show_hidden"), @"Show hidden");

        /// <summary>
        /// "Currently online"
        /// </summary>
        public static LocalisableString CurrentlyOnline => new TranslatableString(getKey(@"currently_online"), @"Currently online");

        /// <summary>
        /// "User search"
        /// </summary>
        public static LocalisableString UserSearch => new TranslatableString(getKey(@"user_search"), @"User search");

        /// <summary>
        /// "Song Select Appearance"
        /// </summary>
        public static LocalisableString SongSelectAppearanceHeader => new TranslatableString(getKey(@"song_select_appearance_header"), @"Song Select Appearance");

        /// <summary>
        /// "Legacy song select"
        /// </summary>
        public static LocalisableString LegacySongSelect => new TranslatableString(getKey(@"legacy_song_select"), @"Legacy song select");

        /// <summary>
        /// "Use a stable-style song select with a skinnable footer and rank panel, without the modern filter bar or information wedges. Includes the legacy footer. Reopen song select to apply."
        /// </summary>
        public static LocalisableString LegacySongSelectDescription => new TranslatableString(getKey(@"legacy_song_select_description"), @"Use a stable-style song select with a skinnable footer and rank panel, without the modern filter bar or information wedges. Includes the legacy footer. Reopen song select to apply.");

        /// <summary>
        /// "Skin aspect ratio"
        /// </summary>
        public static LocalisableString LegacySongSelectAspectRatio => new TranslatableString(getKey(@"legacy_song_select_aspect_ratio"), @"Skin aspect ratio");

        /// <summary>
        /// "Use the same aspect ratio for legacy song select, loading, gameplay and legacy results to match your skin."
        /// </summary>
        public static LocalisableString LegacySongSelectAspectRatioDescription => new TranslatableString(getKey(@"legacy_song_select_aspect_ratio_description"), @"Use the same aspect ratio for legacy song select, loading, gameplay and legacy results to match your skin.");

        /// <summary>
        /// "Follow window"
        /// </summary>
        public static LocalisableString LegacySongSelectFollowWindow => new TranslatableString(getKey(@"legacy_song_select_follow_window"), @"Follow window");

        /// <summary>
        /// "Use Inter font in legacy song select"
        /// </summary>
        public static LocalisableString UseInterFont => new TranslatableString(getKey(@"use_inter_font"), @"Use Inter font in legacy song select");

        /// <summary>
        /// "Use Inter instead of the default UI font in legacy song select components. Reopen song select to apply."
        /// </summary>
        public static LocalisableString UseInterFontDescription => new TranslatableString(getKey(@"use_inter_font_description"), @"Use Inter instead of the default UI font in legacy song select components. Reopen song select to apply.");

        /// <summary>
        /// "Legacy song select footer"
        /// </summary>
        public static LocalisableString LegacySongSelectFooter => new TranslatableString(getKey(@"legacy_song_select_footer"), @"Legacy song select footer");

        /// <summary>
        /// "Show the stable-style footer and rank panel over the standard song select interface. Always enabled when legacy song select is on; your separate footer preference is preserved. Reopen song select to apply."
        /// </summary>
        public static LocalisableString LegacySongSelectFooterDescription => new TranslatableString(getKey(@"legacy_song_select_footer_description"), @"Show the stable-style footer and rank panel over the standard song select interface. Always enabled when legacy song select is on; your separate footer preference is preserved. Reopen song select to apply.");

        /// <summary>
        /// "What do you want to do with this beatmap?"
        /// </summary>
        public static LocalisableString LegacyBeatmapOptionsPrompt => new TranslatableString(getKey(@"legacy_beatmap_options_prompt"), @"What do you want to do with this beatmap?");

        /// <summary>
        /// "Remove from Unplayed"
        /// </summary>
        public static LocalisableString LegacyBeatmapOptionsRemoveFromUnplayed => new TranslatableString(getKey(@"legacy_beatmap_options_remove_from_unplayed"), @"Remove from Unplayed");

        /// <summary>
        /// "Clear local scores"
        /// </summary>
        public static LocalisableString LegacyBeatmapOptionsClearLocalScores => new TranslatableString(getKey(@"legacy_beatmap_options_clear_local_scores"), @"Clear local scores");

        /// <summary>
        /// "Legacy main menu"
        /// </summary>
        public static LocalisableString LegacyMainMenu => new TranslatableString(getKey(@"legacy_main_menu"), @"Legacy main menu");

        /// <summary>
        /// "Use the stable classic main menu with circular logo button, two-tier submenu, and top-right music controls."
        /// </summary>
        public static LocalisableString LegacyMainMenuDescription => new TranslatableString(getKey(@"legacy_main_menu_description"), @"Use the stable classic main menu with circular logo button, two-tier submenu, and top-right music controls.");

        /// <summary>
        /// "Legacy mod select"
        /// </summary>
        public static LocalisableString LegacyModSelect => new TranslatableString(getKey(@"legacy_mod_select"), @"Legacy mod select");

        /// <summary>
        /// "Use the stable classic 3-category mod selection dialog with score multiplier display and hotkeys."
        /// </summary>
        public static LocalisableString LegacyModSelectDescription => new TranslatableString(getKey(@"legacy_mod_select_description"), @"Use the stable classic 3-category mod selection dialog with score multiplier display and hotkeys.");

        /// <summary>
        /// "Mod Customization"
        /// </summary>
        public static LocalisableString ModCustomizationTitle => new TranslatableString(getKey(@"mod_customization_title"), @"Mod Customization");

        /// <summary>
        /// "Difficulty Reduction"
        /// </summary>
        public static LocalisableString DifficultyReduction => new TranslatableString(getKey(@"difficulty_reduction"), @"Difficulty Reduction");

        /// <summary>
        /// "Difficulty Increase"
        /// </summary>
        public static LocalisableString DifficultyIncrease => new TranslatableString(getKey(@"difficulty_increase"), @"Difficulty Increase");

        /// <summary>
        /// "Special"
        /// </summary>
        public static LocalisableString SpecialMods => new TranslatableString(getKey(@"special_mods"), @"Special");

        /// <summary>
        /// "1. Reset all mods"
        /// </summary>
        public static LocalisableString ResetAllMods => new TranslatableString(getKey(@"reset_all_mods"), @"1. Reset all mods");

        /// <summary>
        /// "2. Close"
        /// </summary>
        public static LocalisableString CloseDialog => new TranslatableString(getKey(@"close_dialog"), @"2. Close");

        /// <summary>
        /// "Legacy options menu"
        /// </summary>
        public static LocalisableString LegacyOptions => new TranslatableString(getKey(@"legacy_options"), @"Legacy options menu");

        /// <summary>
        /// "Restore stable's classic sliding options sidebar appearance and styling."
        /// </summary>
        public static LocalisableString LegacyOptionsDescription => new TranslatableString(getKey(@"legacy_options_description"), @"Restore stable's classic sliding options sidebar appearance and styling.");

        /// <summary>
        /// "Restart the game to apply this change."
        /// </summary>
        public static LocalisableString LegacyOptionsRestartRequired => new TranslatableString(getKey(@"legacy_options_restart_required"), @"Restart the game to apply this change.");

        /// <summary>
        /// "Legacy FPS counter"
        /// </summary>
        public static LocalisableString LegacyFpsCounter => new TranslatableString(getKey(@"legacy_fps_counter"), @"Legacy FPS counter");

        /// <summary>
        /// "Show the frame rate counter as stable draws it."
        /// </summary>
        public static LocalisableString LegacyFpsCounterDescription => new TranslatableString(getKey(@"legacy_fps_counter_description"), @"Show the frame rate counter as stable draws it.");

        /// <summary>
        /// "Legacy notifications"
        /// </summary>
        public static LocalisableString LegacyNotifications => new TranslatableString(getKey(@"legacy_notifications"), @"Legacy notifications");

        /// <summary>
        /// "Show notifications as stable's toasts in the bottom right corner. They are still kept in the notification panel."
        /// </summary>
        public static LocalisableString LegacyNotificationsDescription => new TranslatableString(getKey(@"legacy_notifications_description"), @"Show notifications as stable's toasts in the bottom right corner. They are still kept in the notification panel.");

        /// <summary>
        /// "Online users"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersHeader => new TranslatableString(getKey(@"legacy_online_users_header"), @"Online users");

        /// <summary>
        /// "{0} users connected"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersConnected(string count) => new TranslatableString(getKey(@"legacy_online_users_connected"), @"{0} users connected", count);

        /// <summary>
        /// "Name"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersSortName => new TranslatableString(getKey(@"legacy_online_users_sort_name"), @"Name");

        /// <summary>
        /// "Rank"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersSortRank => new TranslatableString(getKey(@"legacy_online_users_sort_rank"), @"Rank");

        /// <summary>
        /// "Location"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersSortLocation => new TranslatableString(getKey(@"legacy_online_users_sort_location"), @"Location");

        /// <summary>
        /// "Filter:"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersFilter => new TranslatableString(getKey(@"legacy_online_users_filter"), @"Filter:");

        /// <summary>
        /// "Search:"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersSearch => new TranslatableString(getKey(@"legacy_online_users_search"), @"Search:");

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersFilterAll => new TranslatableString(getKey(@"legacy_online_users_filter_all"), @"All");

        /// <summary>
        /// "Friends"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersFilterFriends => new TranslatableString(getKey(@"legacy_online_users_filter_friends"), @"Friends");

        /// <summary>
        /// "Country"
        /// </summary>
        public static LocalisableString LegacyOnlineUsersFilterCountry => new TranslatableString(getKey(@"legacy_online_users_filter_country"), @"Country");

        /// <summary>
        /// "Has never played."
        /// </summary>
        public static LocalisableString LegacyOnlineUsersNeverPlayed => new TranslatableString(getKey(@"legacy_online_users_never_played"), @"Has never played.");

        /// <summary>
        /// "Legacy gameplay screens"
        /// </summary>
        public static LocalisableString LegacyGameplayScreens => new TranslatableString(getKey(@"legacy_gameplay_screens"), @"Legacy gameplay screens");

        /// <summary>
        /// "Show the loading, pause and fail screens as stable draws them, using the skin's pause and fail textures. Applies from the next play."
        /// </summary>
        public static LocalisableString LegacyGameplayScreensDescription => new TranslatableString(getKey(@"legacy_gameplay_screens_description"),
            @"Show the loading, pause and fail screens as stable draws them, using the skin's pause and fail textures. Applies from the next play.");

        /// <summary>
        /// "Background dim:"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsBackgroundDim => new TranslatableString(getKey(@"legacy_visual_settings_background_dim"), @"Background dim:");

        /// <summary>
        /// "{0}% dimmed"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsDimTooltip(int percent) => new TranslatableString(getKey(@"legacy_visual_settings_dim_tooltip"), @"{0}% dimmed", percent);

        /// <summary>
        /// "Toggles"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsToggles => new TranslatableString(getKey(@"legacy_visual_settings_toggles"), @"Toggles");

        /// <summary>
        /// "Disable storyboard"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsDisableStoryboard => new TranslatableString(getKey(@"legacy_visual_settings_disable_storyboard"), @"Disable storyboard");

        /// <summary>
        /// "Ignore beatmap skin"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsIgnoreBeatmapSkin => new TranslatableString(getKey(@"legacy_visual_settings_ignore_beatmap_skin"), @"Ignore beatmap skin");

        /// <summary>
        /// "Ignore beatmap hitsounds"
        /// </summary>
        public static LocalisableString LegacyVisualSettingsIgnoreBeatmapHitsounds => new TranslatableString(getKey(@"legacy_visual_settings_ignore_beatmap_hitsounds"), @"Ignore beatmap hitsounds");

        /// <summary>
        /// "Legacy gameplay leaderboard"
        /// </summary>
        public static LocalisableString LegacyGameplayLeaderboard => new TranslatableString(getKey(@"legacy_gameplay_leaderboard"), @"Legacy gameplay leaderboard");

        /// <summary>
        /// "Use stable's scoreboard in legacy skins' default HUD. It shows during breaks, or throughout while the leaderboard is toggled on. Applies from the next play."
        /// </summary>
        public static LocalisableString LegacyGameplayLeaderboardDescription => new TranslatableString(getKey(@"legacy_gameplay_leaderboard_description"),
            @"Use stable's scoreboard in legacy skins' default HUD. It shows during breaks, or throughout while the leaderboard is toggled on. Applies from the next play.");

        /// <summary>
        /// "Press F1 to view replay"
        /// </summary>
        public static LocalisableString LegacyFailViewReplay => new TranslatableString(getKey(@"legacy_fail_view_replay"), @"Press F1 to view replay");

        /// <summary>
        /// "Gameplay aspect ratio"
        /// </summary>
        public static LocalisableString GameplayAspectRatio => new TranslatableString(getKey(@"gameplay_aspect_ratio"), @"Gameplay aspect ratio");

        /// <summary>
        /// "Letterbox the loading screen and gameplay to a fixed aspect ratio, for skins designed for that size."
        /// </summary>
        public static LocalisableString GameplayAspectRatioDescription => new TranslatableString(getKey(@"gameplay_aspect_ratio_description"), @"Letterbox the loading screen and gameplay to a fixed aspect ratio, for skins designed for that size.");

        /// <summary>
        /// "Skip"
        /// </summary>
        public static LocalisableString LegacySkip => new TranslatableString(getKey(@"legacy_skip"), @"Skip");

        /// <summary>
        /// "Mods provide different ways to enjoy gameplay. Some have an effect on the score you can achieve during ranked play. Others are just for fun."
        /// </summary>
        public static LocalisableString LegacyModsDescription => new TranslatableString(getKey(@"legacy_mods_description"), @"Mods provide different ways to enjoy gameplay. Some have an effect on the score you can achieve during ranked play. Others are just for fun.");

        /// <summary>
        /// "Guest"
        /// </summary>
        public static LocalisableString LegacyGuest => new TranslatableString(getKey(@"legacy_guest"), @"Guest");

        /// <summary>
        /// "Click to sign in!"
        /// </summary>
        public static LocalisableString LegacySignIn => new TranslatableString(getKey(@"legacy_sign_in"), @"Click to sign in!");

        /// <summary>
        /// "Please sign in to enable online facilities."
        /// </summary>
        public static LocalisableString LegacyOnlinePrompt => new TranslatableString(getKey(@"legacy_online_prompt"), @"Please sign in to enable online facilities.");

        /// <summary>
        /// "You have {0} beatmaps available!"
        /// </summary>
        public static LocalisableString LegacyBeatmapCount(int count) => new TranslatableString(getKey(@"legacy_beatmap_count"), @"You have {0} beatmaps available!", count);

        /// <summary>
        /// "Score Multiplier: {0}"
        /// </summary>
        public static LocalisableString LegacyScoreMultiplier(string multiplier) => new TranslatableString(getKey(@"legacy_score_multiplier"), @"Score Multiplier: {0}", multiplier);

        /// <summary>
        /// "3. More mods"
        /// </summary>
        public static LocalisableString MoreMods => new TranslatableString(getKey(@"more_mods"), @"3. More mods");

        /// <summary>
        /// "Select any channel you wish to join!"
        /// </summary>
        public static LocalisableString LegacyChannelListTitle => new TranslatableString(getKey(@"legacy_channel_list_title"), @"Select any channel you wish to join!");

        /// <summary>
        /// "No description available"
        /// </summary>
        public static LocalisableString LegacyChannelListNoDescription => new TranslatableString(getKey(@"legacy_channel_list_no_description"), @"No description available");

        /// <summary>
        /// "{0} ({1} users)"
        /// </summary>
        public static LocalisableString LegacyChannelListTopicAndUsers(LocalisableString topic, int users) =>
            new TranslatableString(getKey(@"legacy_channel_list_topic_and_users"), @"{0} ({1} users)", topic, users);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}

