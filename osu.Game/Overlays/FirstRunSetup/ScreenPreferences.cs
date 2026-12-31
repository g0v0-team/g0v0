// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    [LocalisableDescription(typeof(FirstRunSetupOverlayStrings), nameof(FirstRunSetupOverlayStrings.PreferencesTitle))]
    public partial class ScreenPreferences : WizardScreen
    {
        private const string official_client_download_url = @"https://osu.ppy.sh/home/download";

        [Resolved]
        private FirstRunSetupState state { get; set; } = null!;

        private FormAccordion q1Accordion = null!;
        private FormAccordion q2Accordion = null!;
        private FormAccordion q3Accordion = null!;

        private Container officialServerNote = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            var q1Group = new FormRadioGroup<RhythmGameExperience?>
            {
                Title = FirstRunSetupOverlayStrings.QuestionPlayedBefore,
                ShowHeader = false,
                Current = state.PlayedRhythmGames,
                Items = new[]
                {
                    new FormRadioOption<RhythmGameExperience?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerYes,
                        Value = RhythmGameExperience.Yes,
                    },
                    new FormRadioOption<RhythmGameExperience?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerNo,
                        Value = RhythmGameExperience.No,
                    },
                },
            };

            var q2Group = new FormRadioGroup<ClientPreference?>
            {
                Title = FirstRunSetupOverlayStrings.QuestionPreferredVersion,
                ShowHeader = false,
                Current = state.PreferredClient,
                Items = new[]
                {
                    new FormRadioOption<ClientPreference?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerPreferLazer,
                        Value = ClientPreference.Lazer,
                    },
                    new FormRadioOption<ClientPreference?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerPreferStable,
                        Value = ClientPreference.Stable,
                    },
                    new FormRadioOption<ClientPreference?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerEitherVersion,
                        Value = ClientPreference.Either,
                    },
                },
            };

            var q3Group = new FormRadioGroup<PlannedUsage?>
            {
                Title = FirstRunSetupOverlayStrings.QuestionPlannedUsage,
                ShowHeader = false,
                Current = state.PlannedUsage,
                Items = new[]
                {
                    new FormRadioOption<PlannedUsage?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerMainClient,
                        Value = PlannedUsage.MainClient,
                    },
                    new FormRadioOption<PlannedUsage?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerAlongside,
                        Value = PlannedUsage.Alongside,
                    },
                    new FormRadioOption<PlannedUsage?>
                    {
                        Title = FirstRunSetupOverlayStrings.AnswerTryOut,
                        Value = PlannedUsage.TryOut,
                    },
                },
            };

            q1Accordion = new FormAccordion
            {
                Title = FirstRunSetupOverlayStrings.QuestionPlayedBefore,
                Expanded = true,
            };
            q1Accordion.Content.Add(q1Group);

            bool q1Answered = state.PlayedRhythmGames.Value != null;
            bool q2Answered = q1Answered && state.PreferredClient.Value != null;

            q2Accordion = new FormAccordion
            {
                Title = FirstRunSetupOverlayStrings.QuestionPreferredVersion,
                Expanded = q1Answered,
                Alpha = q1Answered ? 1 : 0,
            };
            q2Accordion.Content.Add(q2Group);

            q3Accordion = new FormAccordion
            {
                Title = FirstRunSetupOverlayStrings.QuestionPlannedUsage,
                Expanded = q2Answered,
                Alpha = q2Answered ? 1 : 0,
            };
            q3Accordion.Content.Add(q3Group);

            var noteLink = new LinkFlowContainer(t => t.Font = OsuFont.Default.With(size: 13))
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Colour = OverlayColourProvider.Light1,
            };
            noteLink.AddLink(FirstRunSetupOverlayStrings.DownloadOfficialClient, official_client_download_url, s => s.Font = OsuFont.Default.With(size: 13));

            officialServerNote = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Alpha = state.PlannedUsage.Value == PlannedUsage.MainClient ? 1 : 0,
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new SettingsNote
                        {
                            RelativeSizeAxes = Axes.X,
                            Current =
                            {
                                Value = new SettingsNote.Data(FirstRunSetupOverlayStrings.OfficialServerWarning, SettingsNote.Type.Warning),
                            },
                        },
                        noteLink,
                    },
                },
            };

            q3Accordion.Content.Add(officialServerNote);

            Content.Children = new Drawable[]
            {
                new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: CONTENT_FONT_SIZE))
                {
                    Text = FirstRunSetupOverlayStrings.PreferencesDescription,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                },
                q1Accordion,
                q2Accordion,
                q3Accordion,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            state.PlayedRhythmGames.BindValueChanged(_ =>
            {
                updateRevealedQuestions();
                NotifyProceedStateChanged();
            });
            state.PreferredClient.BindValueChanged(e =>
            {
                if (e.NewValue != null)
                    state.SuggestedStyle.Value = e.NewValue == ClientPreference.Stable ? InterfaceStylePreset.Stable : InterfaceStylePreset.Lazer;

                updateRevealedQuestions();
                NotifyProceedStateChanged();
            });
            state.PlannedUsage.BindValueChanged(_ =>
            {
                updateOfficialServerNote();
                NotifyProceedStateChanged();
            });
        }

        public override bool CanProceed => IsLoaded && state.HasAnswers;

        private void updateRevealedQuestions()
        {
            bool showQ2 = state.PlayedRhythmGames.Value != null;
            bool showQ3 = showQ2 && state.PreferredClient.Value != null;

            reveal(q2Accordion, showQ2);
            reveal(q3Accordion, showQ3);
        }

        private static void reveal(FormAccordion accordion, bool show)
        {
            if (!show || accordion.Alpha > 0)
                return;

            accordion.Expanded = true;
            accordion.FadeIn(300, Easing.OutQuint);
        }

        private void updateOfficialServerNote()
        {
            bool show = state.PlannedUsage.Value == PlannedUsage.MainClient;

            if (show)
                officialServerNote.FadeIn(200, Easing.OutQuint);
            else
                officialServerNote.FadeOut(200, Easing.OutQuint);
        }
    }
}
