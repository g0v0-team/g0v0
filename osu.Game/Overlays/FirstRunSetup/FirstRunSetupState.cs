// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Game.Configuration;
using osu.Game.Rulesets;

namespace osu.Game.Overlays.FirstRunSetup
{
    public enum RhythmGameExperience
    {
        Yes,
        No,
    }

    public enum ClientPreference
    {
        Lazer,
        Stable,
        Either,
    }

    public enum PlannedUsage
    {
        MainClient,
        Alongside,
        TryOut,
    }

    public enum InterfaceStylePreset
    {
        Lazer,
        Stable,
        Custom,
    }

    /// <summary>
    /// Answers collected by the first-run questionnaire.
    /// </summary>
    // ReSharper disable NotAccessedPositionalProperty.Global
    public record FirstRunQuestionnaireAnswers(RhythmGameExperience? PlayedRhythmGames, ClientPreference? PreferredClient, PlannedUsage? PlannedUsage);
    // ReSharper restore NotAccessedPositionalProperty.Global

    /// <summary>
    /// Shared state of a first-run setup run. Cached by <see cref="FirstRunSetupOverlay"/> so that every screen can access it.
    /// </summary>
    public class FirstRunSetupState
    {
        /// <summary>
        /// The legacy-style toggles controlled by the interface style preset.
        /// </summary>
        public static readonly IReadOnlyList<OsuSetting> LEGACY_STYLE_SETTINGS = new[]
        {
            OsuSetting.LegacyMainMenu,
            OsuSetting.LegacyFooterUseSkin,
            OsuSetting.LegacySongSelectFooter,
            OsuSetting.LegacyModSelect,
            OsuSetting.LegacyFont,
            OsuSetting.LegacyGameplayScreens,
            OsuSetting.LegacyOptions,
            OsuSetting.LegacyFpsCounter,
            OsuSetting.LegacyNotifications,
            OsuSetting.LegacyDialogs,
        };

        public Bindable<RhythmGameExperience?> PlayedRhythmGames { get; private set; } = new Bindable<RhythmGameExperience?>();
        public Bindable<ClientPreference?> PreferredClient { get; private set; } = new Bindable<ClientPreference?>();
        public Bindable<PlannedUsage?> PlannedUsage { get; private set; } = new Bindable<PlannedUsage?>();

        /// <summary>
        /// The style preset suggested by the questionnaire, if any.
        /// </summary>
        public Bindable<InterfaceStylePreset?> SuggestedStyle { get; private set; } = new Bindable<InterfaceStylePreset?>();

        /// <summary>
        /// The style currently selected on the customisation screen.
        /// </summary>
        public Bindable<InterfaceStylePreset> SelectedStyle { get; private set; } = new Bindable<InterfaceStylePreset>(InterfaceStylePreset.Lazer);

        /// <summary>
        /// The preset last applied to the configuration during this run.
        /// </summary>
        public InterfaceStylePreset? AppliedPreset { get; set; }

        public bool HasAnswers => PlayedRhythmGames.Value != null && PreferredClient.Value != null && PlannedUsage.Value != null;

        private bool snapshotValid;

        private bool snapshotLegacyOptions;
        private string snapshotCustomApiUrl = string.Empty;
        private bool snapshotUseCustomThemeMusic;
        private string snapshotThemeMusicBeatmapId = string.Empty;
        private bool snapshotBlockUnseenRulesets;
        private bool snapshotRulesetPendingUpdates;

        /// <summary>
        /// Resets the answers and captures the current configuration so that changes requiring a restart can be detected later.
        /// </summary>
        public void Reset(OsuConfigManager config, RulesetStore? rulesets)
        {
            // Fresh instances drop any stale subscriptions left behind by screens of a previous run.
            PlayedRhythmGames = new Bindable<RhythmGameExperience?>();
            PreferredClient = new Bindable<ClientPreference?>();
            PlannedUsage = new Bindable<PlannedUsage?>();
            SuggestedStyle = new Bindable<InterfaceStylePreset?>();
            SelectedStyle = new Bindable<InterfaceStylePreset>(InterfaceStylePreset.Lazer);
            AppliedPreset = null;

            snapshotLegacyOptions = config.Get<bool>(OsuSetting.LegacyOptions);
            snapshotCustomApiUrl = config.Get<string>(OsuSetting.CustomApiUrl);
            snapshotUseCustomThemeMusic = config.Get<bool>(OsuSetting.UseCustomThemeMusic);
            snapshotThemeMusicBeatmapId = config.Get<string>(OsuSetting.ThemeMusicBeatmapSetId);
            snapshotBlockUnseenRulesets = rulesets?.BlockUnseenRulesets.Value ?? false;
            snapshotRulesetPendingUpdates = rulesets?.HasPendingUpdates ?? false;
            snapshotValid = true;
        }

        /// <summary>
        /// Whether any setting changed during the wizard requires a game restart to take effect.
        /// </summary>
        public bool RequiresRestart(OsuConfigManager config, RulesetStore? rulesets)
        {
            if (!snapshotValid)
                return false;

            if (config.Get<bool>(OsuSetting.LegacyOptions) != snapshotLegacyOptions)
                return true;

            if (config.Get<string>(OsuSetting.CustomApiUrl) != snapshotCustomApiUrl)
                return true;

            if (config.Get<bool>(OsuSetting.UseCustomThemeMusic) != snapshotUseCustomThemeMusic)
                return true;

            if (config.Get<string>(OsuSetting.ThemeMusicBeatmapSetId) != snapshotThemeMusicBeatmapId)
                return true;

            if ((rulesets?.BlockUnseenRulesets.Value ?? false) != snapshotBlockUnseenRulesets)
                return true;

            if ((rulesets?.HasPendingUpdates ?? false) != snapshotRulesetPendingUpdates)
                return true;

            return false;
        }

        /// <summary>
        /// Applies one of the interface style presets to the configuration.
        /// </summary>
        public void ApplyStylePreset(OsuConfigManager config, InterfaceStylePreset preset)
        {
            if (preset == InterfaceStylePreset.Custom)
                return;

            bool legacy = preset == InterfaceStylePreset.Stable;

            foreach (var setting in LEGACY_STYLE_SETTINGS)
                config.SetValue(setting, legacy);

            config.SetValue(OsuSetting.ResultsScreenStyle, legacy ? ResultsScreenStyle.Legacy : ResultsScreenStyle.V2);
            config.SetValue(OsuSetting.LegacySongSelectAspectRatio, legacy ? LegacySongSelectAspectRatio.Widescreen : LegacySongSelectAspectRatio.FollowWindow);

            AppliedPreset = preset;
        }

        /// <summary>
        /// Submits the questionnaire answers to the questionnaire API.
        /// </summary>
        public void SubmitQuestionnaire()
        {
            FirstRunQuestionnaireAnswers answers = new FirstRunQuestionnaireAnswers(
                PlayedRhythmGames.Value,
                PreferredClient.Value,
                PlannedUsage.Value);

            // TODO: submit the answers to the questionnaire API once the endpoint and payload format are defined.
            _ = answers;
        }
    }
}
