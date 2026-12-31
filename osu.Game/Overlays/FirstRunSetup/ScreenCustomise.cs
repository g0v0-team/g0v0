// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    [LocalisableDescription(typeof(FirstRunSetupOverlayStrings), nameof(FirstRunSetupOverlayStrings.CustomiseTitle))]
    public partial class ScreenCustomise : WizardScreen
    {
        private FirstRunSetupState state = null!;
        private OsuConfigManager config = null!;

        private FillFlowContainer legacyOptionsFlow = null!;

        [BackgroundDependencyLoader]
        private void load(FirstRunSetupState state, OsuConfigManager config, FrameworkConfigManager frameworkConfig)
        {
            this.state = state;
            this.config = config;

            // Apply the style suggested by the questionnaire the first time this screen is shown.
            // The preset is applied once the screen has loaded so that configuration changes happen on the update thread.
            if (state.SuggestedStyle.Value is InterfaceStylePreset suggested && state.AppliedPreset != suggested)
                state.SelectedStyle.Value = suggested;

            legacyOptionsFlow = createLegacyOptionsFlow();

            var styleGroup = new FormRadioGroup<InterfaceStylePreset>
            {
                Title = FirstRunSetupOverlayStrings.StyleTitle,
                Current = state.SelectedStyle,
                Items = new[]
                {
                    new FormRadioOption<InterfaceStylePreset>
                    {
                        Title = FirstRunSetupOverlayStrings.StyleLazer,
                        Description = FirstRunSetupOverlayStrings.StyleLazerDescription,
                        Value = InterfaceStylePreset.Lazer,
                    },
                    new FormRadioOption<InterfaceStylePreset>
                    {
                        Title = FirstRunSetupOverlayStrings.StyleStable,
                        Description = FirstRunSetupOverlayStrings.StyleStableDescription,
                        Value = InterfaceStylePreset.Stable,
                    },
                    new FormRadioOption<InterfaceStylePreset>
                    {
                        Title = FirstRunSetupOverlayStrings.StyleCustom,
                        Description = FirstRunSetupOverlayStrings.StyleCustomDescription,
                        Value = InterfaceStylePreset.Custom,
                    },
                },
            };

            Content.Children = new Drawable[]
            {
                new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: CONTENT_FONT_SIZE))
                {
                    Text = FirstRunSetupOverlayStrings.CustomiseDescription,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                },
                new FormCheckBox
                {
                    Caption = GeneralSettingsStrings.PreferOriginalMetadataLanguage,
                    Current = frameworkConfig.GetBindable<bool>(FrameworkSetting.ShowUnicode),
                },
                new FormCheckBox
                {
                    Caption = GeneralSettingsStrings.Prefer24HourTimeDisplay,
                    Current = config.GetBindable<bool>(OsuSetting.Prefer24HourTime),
                },
                new FormSliderBar<float>
                {
                    Caption = GraphicsSettingsStrings.UIScaling,
                    Current = config.GetBindable<float>(OsuSetting.UIScale),
                    KeyboardStep = 0.01f,
                    LabelFormat = v => $"{v:0.##}x",
                },
                styleGroup,
                legacyOptionsFlow,
                new FormEnumDropdown<ResultsScreenStyle>
                {
                    Caption = UserInterfaceStrings.ResultsScreenStyle,
                    HintText = UserInterfaceStrings.ResultsScreenStyleDescription,
                    Current = config.GetBindable<ResultsScreenStyle>(OsuSetting.ResultsScreenStyle),
                },
                new FormEnumDropdown<BackgroundSource>
                {
                    Caption = UserInterfaceStrings.BackgroundSource,
                    Current = config.GetBindable<BackgroundSource>(OsuSetting.MenuBackgroundSource),
                },
                new FormEnumDropdown<MainMenuLightingStyle>
                {
                    Caption = UserInterfaceStrings.MainMenuLightingStyle,
                    HintText = UserInterfaceStrings.MainMenuLightingStyleDescription,
                    Current = config.GetBindable<MainMenuLightingStyle>(OsuSetting.MainMenuLightingStyle),
                },
                new FormSliderBar<float>
                {
                    Caption = UserInterfaceStrings.Parallax,
                    Current = config.GetBindable<float>(OsuSetting.MenuParallaxScale),
                    DisplayAsPercentage = true,
                    LabelFormat = v => v == 0 ? CommonStrings.Disabled : FormSliderBar<float>.DefaultLabelFormat(v, true),
                },
                new FormSliderBar<double>
                {
                    Caption = GameplaySettingsStrings.BackgroundDim,
                    Current = config.GetBindable<double>(OsuSetting.DimLevel),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                },
                new FormSliderBar<double>
                {
                    Caption = GameplaySettingsStrings.BackgroundBlur,
                    Current = config.GetBindable<double>(OsuSetting.BlurLevel),
                    KeyboardStep = 0.01f,
                    DisplayAsPercentage = true,
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (state.SelectedStyle.Value != InterfaceStylePreset.Custom && state.AppliedPreset != state.SelectedStyle.Value)
                state.ApplyStylePreset(config, state.SelectedStyle.Value);

            updateLegacyOptionsVisibility();
            state.SelectedStyle.BindValueChanged(e =>
            {
                if (e.NewValue != InterfaceStylePreset.Custom)
                    state.ApplyStylePreset(config, e.NewValue);

                updateLegacyOptionsVisibility();
            });
        }

        private void updateLegacyOptionsVisibility()
        {
            legacyOptionsFlow.Alpha = state.SelectedStyle.Value == InterfaceStylePreset.Custom ? 1 : 0;
        }

        private FillFlowContainer createLegacyOptionsFlow()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Alpha = 0,
            };

            flow.Add(new OsuSpriteText
            {
                Text = FirstRunSetupOverlayStrings.LegacyOptionsTitle,
                Font = OsuFont.UI.With(size: 16, weight: FontWeight.SemiBold),
                Colour = OverlayColourProvider.Light1,
            });

            flow.Add(createLegacyCheckbox(OsuSetting.LegacyMainMenu, UserInterfaceStrings.LegacyMainMenu, UserInterfaceStrings.LegacyMainMenuDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyFooterUseSkin, UserInterfaceStrings.LegacySongSelect, UserInterfaceStrings.LegacySongSelectDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacySongSelectFooter, UserInterfaceStrings.LegacySongSelectFooter, UserInterfaceStrings.LegacySongSelectFooterDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyModSelect, UserInterfaceStrings.LegacyModSelect, UserInterfaceStrings.LegacyModSelectDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyFont, UserInterfaceStrings.UseInterFont, UserInterfaceStrings.UseInterFontDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyGameplayScreens, UserInterfaceStrings.LegacyGameplayScreens, UserInterfaceStrings.LegacyGameplayScreensDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyOptions, UserInterfaceStrings.LegacyOptions, UserInterfaceStrings.LegacyOptionsDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyFpsCounter, UserInterfaceStrings.LegacyFpsCounter, UserInterfaceStrings.LegacyFpsCounterDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyNotifications, UserInterfaceStrings.LegacyNotifications, UserInterfaceStrings.LegacyNotificationsDescription));
            flow.Add(createLegacyCheckbox(OsuSetting.LegacyDialogs, UserInterfaceStrings.LegacyDialogs, UserInterfaceStrings.LegacyDialogsDescription));
            flow.Add(new FormEnumDropdown<LegacySongSelectAspectRatio>
            {
                Caption = UserInterfaceStrings.LegacySongSelectAspectRatio,
                HintText = UserInterfaceStrings.LegacySongSelectAspectRatioDescription,
                Current = config.GetBindable<LegacySongSelectAspectRatio>(OsuSetting.LegacySongSelectAspectRatio),
            });

            return flow;
        }

        private FormCheckBox createLegacyCheckbox(OsuSetting setting, LocalisableString caption, LocalisableString hint)
            => new FormCheckBox
            {
                Caption = caption,
                HintText = hint,
                Current = config.GetBindable<bool>(setting),
            };
    }
}
