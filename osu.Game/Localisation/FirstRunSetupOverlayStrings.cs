// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class FirstRunSetupOverlayStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.FirstRunSetupOverlay";

        /// <summary>
        /// "Get started"
        /// </summary>
        public static LocalisableString GetStarted => new TranslatableString(getKey(@"get_started"), @"Get started");

        /// <summary>
        /// "Click to resume first-run setup at any point"
        /// </summary>
        public static LocalisableString ClickToResumeFirstRunSetupAtAnyPoint =>
            new TranslatableString(getKey(@"click_to_resume_first_run_setup_at_any_point"), @"Click to resume first-run setup at any point");

        /// <summary>
        /// "First-run setup"
        /// </summary>
        public static LocalisableString FirstRunSetupTitle => new TranslatableString(getKey(@"first_run_setup_title"), @"First-run setup");

        /// <summary>
        /// "Set up g0v0! to suit you"
        /// </summary>
        public static LocalisableString FirstRunSetupDescription => new TranslatableString(getKey(@"first_run_setup_description"), @"Set up g0v0! to suit you");

        /// <summary>
        /// "Welcome"
        /// </summary>
        public static LocalisableString WelcomeTitle => new TranslatableString(getKey(@"welcome_title"), @"Welcome");

        /// <summary>
        /// "Welcome to the first-run setup guide!
        ///
        /// g0v0! is a very configurable game, and diving straight into the settings can sometimes be overwhelming. This guide will help you get the important choices out of the way to ensure a great first experience!"
        /// </summary>
        public static LocalisableString WelcomeDescription => new TranslatableString(getKey(@"welcome_description"), @"Welcome to the first-run setup guide!

g0v0! is a very configurable game, and diving straight into the settings can sometimes be overwhelming. This guide will help you get the important choices out of the way to ensure a great first experience!");

        /// <summary>
        /// "The size of the g0v0! user interface can be adjusted to your liking."
        /// </summary>
        public static LocalisableString UIScaleDescription => new TranslatableString(getKey(@"ui_scale_description"), @"The size of the g0v0! user interface can be adjusted to your liking.");

        /// <summary>
        /// "Behaviour"
        /// </summary>
        public static LocalisableString Behaviour => new TranslatableString(getKey(@"behaviour"), @"Behaviour");

        /// <summary>
        /// "Some new defaults for game behaviours have been implemented, with the aim of improving the game experience and making it more accessible to everyone.
        ///
        /// We recommend you give the new defaults a try, but if you&#39;d like to have things feel more like stable, you can easily apply some sane defaults below."
        /// </summary>
        public static LocalisableString BehaviourDescription => new TranslatableString(getKey(@"behaviour_description"),
            @"Some new defaults for game behaviours have been implemented, with the aim of improving the game experience and making it more accessible to everyone.

We recommend you give the new defaults a try, but if you'd like to have things feel more like stable, you can easily apply some sane defaults below.");

        /// <summary>
        /// "New defaults"
        /// </summary>
        public static LocalisableString NewDefaults => new TranslatableString(getKey(@"new_defaults"), @"New defaults");

        /// <summary>
        /// "Classic defaults"
        /// </summary>
        public static LocalisableString ClassicDefaults => new TranslatableString(getKey(@"classic_defaults"), @"Classic defaults");

        /// <summary>
        /// "Welcome to g0v0!"
        /// </summary>
        public static LocalisableString WelcomeGreeting => new TranslatableString(getKey(@"welcome_greeting"), @"Welcome to g0v0!");

        /// <summary>
        /// "Choose your language"
        /// </summary>
        public static LocalisableString LanguageSelectionTitle => new TranslatableString(getKey(@"language_selection_title"), @"Choose your language");

        /// <summary>
        /// "View all languages"
        /// </summary>
        public static LocalisableString ViewAllLanguages => new TranslatableString(getKey(@"view_all_languages"), @"View all languages");

        /// <summary>
        /// "Preferences"
        /// </summary>
        public static LocalisableString PreferencesTitle => new TranslatableString(getKey(@"preferences_title"), @"Preferences");

        /// <summary>
        /// "Let&#39;s start with a few questions..."
        /// </summary>
        public static LocalisableString PreferencesDescription => new TranslatableString(getKey(@"preferences_description"), @"Let's start with a few questions...");

        /// <summary>
        /// "Have you played a rhythm game before?"
        /// </summary>
        public static LocalisableString QuestionPlayedBefore => new TranslatableString(getKey(@"question_played_before"), @"Have you played a rhythm game before?");

        /// <summary>
        /// "Yes"
        /// </summary>
        public static LocalisableString AnswerYes => new TranslatableString(getKey(@"answer_yes"), @"Yes");

        /// <summary>
        /// "No"
        /// </summary>
        public static LocalisableString AnswerNo => new TranslatableString(getKey(@"answer_no"), @"No");

        /// <summary>
        /// "Do you have a preference between lazer and stable?"
        /// </summary>
        public static LocalisableString QuestionPreferredVersion => new TranslatableString(getKey(@"question_preferred_version"), @"Do you have a preference between lazer and stable?");

        /// <summary>
        /// "I prefer lazer"
        /// </summary>
        public static LocalisableString AnswerPreferLazer => new TranslatableString(getKey(@"answer_prefer_lazer"), @"I prefer lazer");

        /// <summary>
        /// "I still have a soft spot for stable"
        /// </summary>
        public static LocalisableString AnswerPreferStable => new TranslatableString(getKey(@"answer_prefer_stable"), @"I still have a soft spot for stable");

        /// <summary>
        /// "Either is fine"
        /// </summary>
        public static LocalisableString AnswerEitherVersion => new TranslatableString(getKey(@"answer_either_version"), @"Either is fine");

        /// <summary>
        /// "How do you plan to use g0v0!?"
        /// </summary>
        public static LocalisableString QuestionPlannedUsage => new TranslatableString(getKey(@"question_planned_usage"), @"How do you plan to use g0v0!?");

        /// <summary>
        /// "It will be my main client!"
        /// </summary>
        public static LocalisableString AnswerMainClient => new TranslatableString(getKey(@"answer_main_client"), @"It will be my main client!");

        /// <summary>
        /// "I want to use it alongside other clients!"
        /// </summary>
        public static LocalisableString AnswerAlongside => new TranslatableString(getKey(@"answer_alongside"), @"I want to use it alongside other clients!");

        /// <summary>
        /// "I just want to try it out first!"
        /// </summary>
        public static LocalisableString AnswerTryOut => new TranslatableString(getKey(@"answer_try_out"), @"I just want to try it out first!");

        /// <summary>
        /// "Please note that g0v0! does not support connecting to the official servers. If you want to play on the official servers, download the official client instead."
        /// </summary>
        public static LocalisableString OfficialServerWarning => new TranslatableString(getKey(@"official_server_warning"), @"Please note that g0v0! does not support connecting to the official servers. If you want to play on the official servers, download the official client instead.");

        /// <summary>
        /// "Download the official client"
        /// </summary>
        public static LocalisableString DownloadOfficialClient => new TranslatableString(getKey(@"download_official_client"), @"Download the official client");

        /// <summary>
        /// "Account"
        /// </summary>
        public static LocalisableString AccountTitle => new TranslatableString(getKey(@"account_title"), @"Account");

        /// <summary>
        /// "Using a g0v0! account gives you a richer experience!"
        /// </summary>
        public static LocalisableString AccountDescription => new TranslatableString(getKey(@"account_description"), @"Using a g0v0! account gives you a richer experience!");

        /// <summary>
        /// "Signed in"
        /// </summary>
        public static LocalisableString SignedIn => new TranslatableString(getKey(@"signed_in"), @"Signed in");

        /// <summary>
        /// "Import"
        /// </summary>
        public static LocalisableString ImportTitle => new TranslatableString(getKey(@"import_title"), @"Import");

        /// <summary>
        /// "Have an existing installation? Import your data into g0v0! right here."
        /// </summary>
        public static LocalisableString ImportDescription => new TranslatableString(getKey(@"import_description"), @"Have an existing installation? Import your data into g0v0! right here.");

        /// <summary>
        /// "Customise"
        /// </summary>
        public static LocalisableString CustomiseTitle => new TranslatableString(getKey(@"customise_title"), @"Customise");

        /// <summary>
        /// "Based on your answers, we&#39;ve adjusted some settings for you. You can also tweak them to your liking."
        /// </summary>
        public static LocalisableString CustomiseDescription => new TranslatableString(getKey(@"customise_description"), @"Based on your answers, we've adjusted some settings for you. You can also tweak them to your liking.");

        /// <summary>
        /// "Interface style"
        /// </summary>
        public static LocalisableString StyleTitle => new TranslatableString(getKey(@"style_title"), @"Interface style");

        /// <summary>
        /// "lazer style"
        /// </summary>
        public static LocalisableString StyleLazer => new TranslatableString(getKey(@"style_lazer"), @"lazer style");

        /// <summary>
        /// "The modern interface."
        /// </summary>
        public static LocalisableString StyleLazerDescription => new TranslatableString(getKey(@"style_lazer_description"), @"The modern interface.");

        /// <summary>
        /// "stable style"
        /// </summary>
        public static LocalisableString StyleStable => new TranslatableString(getKey(@"style_stable"), @"stable style");

        /// <summary>
        /// "A classic layout many players are used to."
        /// </summary>
        public static LocalisableString StyleStableDescription => new TranslatableString(getKey(@"style_stable_description"), @"A classic layout many players are used to.");

        /// <summary>
        /// "Custom"
        /// </summary>
        public static LocalisableString StyleCustom => new TranslatableString(getKey(@"style_custom"), @"Custom");

        /// <summary>
        /// "Pick each legacy interface option yourself."
        /// </summary>
        public static LocalisableString StyleCustomDescription => new TranslatableString(getKey(@"style_custom_description"), @"Pick each legacy interface option yourself.");

        /// <summary>
        /// "Legacy interface options"
        /// </summary>
        public static LocalisableString LegacyOptionsTitle => new TranslatableString(getKey(@"legacy_options_title"), @"Legacy interface options");

        /// <summary>
        /// "Game modes"
        /// </summary>
        public static LocalisableString RulesetsTitle => new TranslatableString(getKey(@"rulesets_title"), @"Game modes");

        /// <summary>
        /// "g0v0! also supports these game modes. One of them might suit you!"
        /// </summary>
        public static LocalisableString RulesetsDescription => new TranslatableString(getKey(@"rulesets_description"), @"g0v0! also supports these game modes. One of them might suit you!");

        /// <summary>
        /// "More features"
        /// </summary>
        public static LocalisableString FeaturesTitle => new TranslatableString(getKey(@"features_title"), @"More features");

        /// <summary>
        /// "g0v0! has even more features..."
        /// </summary>
        public static LocalisableString FeaturesDescription => new TranslatableString(getKey(@"features_description"), @"g0v0! has even more features...");

        /// <summary>
        /// "View g0v0! documentation"
        /// </summary>
        public static LocalisableString OpenDocumentationButton => new TranslatableString(getKey(@"open_documentation_button"), @"View g0v0! documentation");

        /// <summary>
        /// "Toolbar icon management"
        /// </summary>
        public static LocalisableString FeatureToolbarTitle => new TranslatableString(getKey(@"feature_toolbar_title"), @"Toolbar icon management");

        /// <summary>
        /// "Reorder and hide the icons on the top toolbar so only the ones you actually use are shown."
        /// </summary>
        public static LocalisableString FeatureToolbarDescription => new TranslatableString(getKey(@"feature_toolbar_description"), @"Reorder and hide the icons on the top toolbar so only the ones you actually use are shown.");

        /// <summary>
        /// "Pure mode"
        /// </summary>
        public static LocalisableString FeaturePureModeTitle => new TranslatableString(getKey(@"feature_pure_mode_title"), @"Pure mode");

        /// <summary>
        /// "Hold the pure mode button on the main menu to hide all menu clutter, leaving only the background and a compact player bar.
        ///
        /// Hold again to bring everything back."
        /// </summary>
        public static LocalisableString FeaturePureModeDescription => new TranslatableString(getKey(@"feature_pure_mode_description"), @"Hold the pure mode button on the main menu to hide all menu clutter, leaving only the background and a compact player bar.

Hold again to bring everything back.");

        /// <summary>
        /// "Recording and streaming"
        /// </summary>
        public static LocalisableString FeatureRecordingTitle => new TranslatableString(getKey(@"feature_recording_title"), @"Recording and streaming");

        /// <summary>
        /// "Record or stream your gameplay in real time, or export a video after a play. Powered by ffmpeg, with Media Foundation also available on Windows.
        ///
        /// Start from the results screen, a leaderboard context menu or the legacy song select."
        /// </summary>
        public static LocalisableString FeatureRecordingDescription => new TranslatableString(getKey(@"feature_recording_description"), @"Record or stream your gameplay in real time, or export a video after a play. Powered by ffmpeg, with Media Foundation also available on Windows.

Start from the results screen, a leaderboard context menu or the legacy song select.");

        /// <summary>
        /// "Screenshot management"
        /// </summary>
        public static LocalisableString FeatureScreenshotsTitle => new TranslatableString(getKey(@"feature_screenshots_title"), @"Screenshot management");

        /// <summary>
        /// "Browse all your uploaded screenshots in one place, copy their links or delete the ones you no longer need."
        /// </summary>
        public static LocalisableString FeatureScreenshotsDescription => new TranslatableString(getKey(@"feature_screenshots_description"), @"Browse all your uploaded screenshots in one place, copy their links or delete the ones you no longer need.");

        /// <summary>
        /// "Custom theme music"
        /// </summary>
        public static LocalisableString FeatureThemeMusicTitle => new TranslatableString(getKey(@"feature_theme_music_title"), @"Custom theme music");

        /// <summary>
        /// "Set any beatmap set as the main menu theme song, optionally starting from its preview point.
        ///
        /// Configure it in Settings → User Interface."
        /// </summary>
        public static LocalisableString FeatureThemeMusicDescription => new TranslatableString(getKey(@"feature_theme_music_description"), @"Set any beatmap set as the main menu theme song, optionally starting from its preview point.

Configure it in Settings → User Interface.");

        /// <summary>
        /// "Background editor"
        /// </summary>
        public static LocalisableString FeatureBackgroundEditorTitle => new TranslatableString(getKey(@"feature_background_editor_title"), @"Background editor");

        /// <summary>
        /// "Right-click and hold on the main menu to open the background editor: choose a skin, beatmap or seasonal background, pin one so it always shows, or export the current background as a PNG."
        /// </summary>
        public static LocalisableString FeatureBackgroundEditorDescription => new TranslatableString(getKey(@"feature_background_editor_description"), @"Right-click and hold on the main menu to open the background editor: choose a skin, beatmap or seasonal background, pin one so it always shows, or export the current background as a PNG.");

        /// <summary>
        /// "Image preview and wiki"
        /// </summary>
        public static LocalisableString FeatureImagePreviewTitle => new TranslatableString(getKey(@"feature_image_preview_title"), @"Image preview and wiki");

        /// <summary>
        /// "Preview images from wiki pages and other places, with zoom, copy link and save actions."
        /// </summary>
        public static LocalisableString FeatureImagePreviewDescription => new TranslatableString(getKey(@"feature_image_preview_description"), @"Preview images from wiki pages and other places, with zoom, copy link and save actions.");

        /// <summary>
        /// "Legacy / stable style interface"
        /// </summary>
        public static LocalisableString FeatureLegacyStyleTitle => new TranslatableString(getKey(@"feature_legacy_style_title"), @"Legacy / stable style interface");

        /// <summary>
        /// "Prefer the familiar stable look? Legacy style covers the main menu, song select, gameplay, results, notifications and more, and can be toggled per part."
        /// </summary>
        public static LocalisableString FeatureLegacyStyleDescription => new TranslatableString(getKey(@"feature_legacy_style_description"), @"Prefer the familiar stable look? Legacy style covers the main menu, song select, gameplay, results, notifications and more, and can be toggled per part.");

        /// <summary>
        /// "Setup complete"
        /// </summary>
        public static LocalisableString FinishHeadingSmall => new TranslatableString(getKey(@"finish_heading_small"), @"Setup complete");

        /// <summary>
        /// "Enjoy g0v0!"
        /// </summary>
        public static LocalisableString FinishHeadingLarge => new TranslatableString(getKey(@"finish_heading_large"), @"Enjoy g0v0!");

        /// <summary>
        /// "Some changes will take effect after a restart. We recommend restarting soon for the best experience."
        /// </summary>
        public static LocalisableString RestartRequiredNote => new TranslatableString(getKey(@"restart_required_note"), @"Some changes will take effect after a restart. We recommend restarting soon for the best experience.");

        /// <summary>
        /// "Restart now"
        /// </summary>
        public static LocalisableString RestartNow => new TranslatableString(getKey(@"restart_now"), @"Restart now");

        /// <summary>
        /// "Restart later"
        /// </summary>
        public static LocalisableString RestartLater => new TranslatableString(getKey(@"restart_later"), @"Restart later");

        /// <summary>
        /// "Done"
        /// </summary>
        public static LocalisableString FinishButton => new TranslatableString(getKey(@"finish_button"), @"Done");

        /// <summary>
        /// "Restart now?"
        /// </summary>
        public static LocalisableString RestartConfirmTitle => new TranslatableString(getKey(@"restart_confirm_title"), @"Restart now?");

        /// <summary>
        /// "g0v0! will close and restart to apply some changes."
        /// </summary>
        public static LocalisableString RestartConfirmBody => new TranslatableString(getKey(@"restart_confirm_body"), @"g0v0! will close and restart to apply some changes.");

        /// <summary>
        /// "Exit setup guide?"
        /// </summary>
        public static LocalisableString ExitWizardTitle => new TranslatableString(getKey(@"exit_wizard_title"), @"Exit setup guide?");

        /// <summary>
        /// "You can run the setup guide again at any time from settings."
        /// </summary>
        public static LocalisableString ExitWizardDescription => new TranslatableString(getKey(@"exit_wizard_description"), @"You can run the setup guide again at any time from settings.");

        /// <summary>
        /// "Exit"
        /// </summary>
        public static LocalisableString ExitWizardConfirm => new TranslatableString(getKey(@"exit_wizard_confirm"), @"Exit");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
