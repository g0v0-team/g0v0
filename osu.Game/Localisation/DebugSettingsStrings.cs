// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class DebugSettingsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.DebugSettings";

        /// <summary>
        /// "Import files"
        /// </summary>
        public static LocalisableString ImportFiles => new TranslatableString(getKey(@"import_files"), @"Import files");

        /// <summary>
        /// "Import selected file"
        /// </summary>
        public static LocalisableString ImportSelectedFile => new TranslatableString(getKey(@"import_selected_file"), @"Import selected file");

        /// <summary>
        /// "Import all files from directory"
        /// </summary>
        public static LocalisableString ImportAllFilesFromDirectory => new TranslatableString(getKey(@"import_all_files_from_directory"), @"Import all files from directory");

        /// <summary>
        /// "Imports all g0v0! files from selected directory"
        /// </summary>
        public static LocalisableString ImportAllFilesFromDirectoryTooltip => new TranslatableString(getKey(@"import_all_files_from_directory_tooltip"), @"Imports all g0v0! files from selected directory");

        /// <summary>
        /// "Select a file"
        /// </summary>
        public static LocalisableString SelectFile => new TranslatableString(getKey(@"select_file"), @"Select a file");

        /// <summary>
        /// "Run latency certifier"
        /// </summary>
        public static LocalisableString RunLatencyCertifier => new TranslatableString(getKey(@"run_latency_certifier"), @"Run latency certifier");

        /// <summary>
        /// "Logging"
        /// </summary>
        public static LocalisableString LoggingHeader => new TranslatableString(getKey(@"logging_header"), @"Logging");

        /// <summary>
        /// "Log output level"
        /// </summary>
        public static LocalisableString LogOutputLevel => new TranslatableString(getKey(@"log_output_level"), @"Log output level");

        /// <summary>
        /// "Debug level writes a large amount of data to the log files, including input events such as key presses. This can contain sensitive information, including passwords."
        /// </summary>
        public static LocalisableString DebugLogLevelWarning => new TranslatableString(getKey(@"debug_log_level_warning"), @"Debug level writes a large amount of data to the log files, including input events such as key presses. This can contain sensitive information, including passwords.");

        /// <summary>
        /// "Debug logging enabled"
        /// </summary>
        public static LocalisableString DebugLogLevelNotificationHeading => new TranslatableString(getKey(@"debug_log_level_notification_heading"), @"Debug logging enabled");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
