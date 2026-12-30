// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.DebugSettings
{
    public partial class LoggingSettings : SettingsSubsection
    {
        protected override LocalisableString Header => DebugSettingsStrings.LoggingHeader;

        private readonly Bindable<SettingsNote.Data?> debugLogLevelNote = new Bindable<SettingsNote.Data?>();

        [BackgroundDependencyLoader]
        private void load(FrameworkConfigManager frameworkConfig)
        {
            var logLevel = frameworkConfig.GetBindable<LogLevel>(FrameworkSetting.LogLevel);

            Add(new SettingsItemV2(new FormEnumDropdown<LogLevel>
            {
                Caption = DebugSettingsStrings.LogOutputLevel,
                Current = logLevel,
            })
            {
                Keywords = new[] { @"log", @"logging", @"verbose", @"debug" },
                Note = { BindTarget = debugLogLevelNote },
            });

            logLevel.BindValueChanged(level =>
            {
                debugLogLevelNote.Value = level.NewValue == LogLevel.Debug
                    ? new SettingsNote.Data(DebugSettingsStrings.DebugLogLevelWarning, SettingsNote.Type.Warning)
                    : null;
            }, true);
        }
    }
}
