// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    [LocalisableDescription(typeof(FirstRunSetupOverlayStrings), nameof(FirstRunSetupOverlayStrings.WelcomeTitle))]
    public partial class ScreenWelcome : WizardScreen
    {
        /// <summary>
        /// Languages which g0v0! has good support for.
        /// </summary>
        private static readonly Language[] well_supported_languages =
        {
            Language.en,
            Language.zh,
            Language.zh_hant,
        };

        private Bindable<Language> language = null!;

        private OsuSpriteText greeting = null!;
        private Container languageArea = null!;
        private FillFlowContainer languageButtons = null!;
        private RoundedButton viewAllLanguagesButton = null!;

        private ScheduledDelegate? updateSelectedDelegate;

        public override WizardScreenLayout Layout => WizardScreenLayout.Large;

        protected override Drawable CreateLayout() => CreateLargeLayout();

        [BackgroundDependencyLoader]
        private void load(OsuGameBase game)
        {
            language = game.CurrentLanguage.GetBoundCopy();

            Content.AutoSizeEasing = Easing.OutQuint;
            Content.AutoSizeDuration = 300;

            Content.Children = new Drawable[]
            {
                greeting = new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = FirstRunSetupOverlayStrings.WelcomeGreeting,
                    Font = OsuFont.GetFont(size: 38, weight: FontWeight.Bold),
                    Colour = OverlayColourProvider.Highlight1,
                    AlwaysPresent = true,
                },
                languageArea = new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    AlwaysPresent = true,
                    Child = new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        ColumnDimensions = new[]
                        {
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                        },
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                Empty(),
                                new Container
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Child = languageButtons = new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(8, 0),
                                        ChildrenEnumerable = well_supported_languages.Select(l => new LanguageButton(l)
                                        {
                                            Action = () => language.Value = l,
                                        }),
                                    },
                                },
                                Empty(),
                            },
                        },
                    },
                },
                viewAllLanguagesButton = new RoundedButton
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Size = new Vector2(240, 40),
                    AlwaysPresent = true,
                    Text = FirstRunSetupOverlayStrings.ViewAllLanguages,
                    Action = () => RequestSubScreen(new ScreenLanguageSelection()),
                },
            };

            language.BindValueChanged(v =>
            {
                // Changing language may cause a short period of blocking the UI thread while the new glyphs are loaded.
                // Scheduling ensures the button animation plays smoothly after any blocking operation completes.
                updateSelectedDelegate?.Cancel();
                updateSelectedDelegate = Scheduler.AddDelayed(() => updateSelectedStates(v.NewValue), 50);
            }, true);
        }

        private void updateSelectedStates(Language selected)
        {
            foreach (var c in languageButtons.Children.OfType<LanguageButton>())
                c.Selected = c.Language == selected;
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);

            greeting.Alpha = 0;
            greeting.Y = 24;
            languageArea.Alpha = 0;
            languageArea.Y = 30;
            viewAllLanguagesButton.Alpha = 0;
            viewAllLanguagesButton.Y = 30;

            greeting.Delay(250).FadeIn(400, Easing.OutQuint)
                    .MoveToY(0, 450, Easing.OutQuint);

            languageArea.Delay(700).FadeIn(450, Easing.OutQuint)
                        .MoveToY(0, 450, Easing.OutQuint);

            viewAllLanguagesButton.Delay(800).FadeIn(450, Easing.OutQuint)
                                  .MoveToY(0, 450, Easing.OutQuint);
        }

        public override LocalisableString? NextStepText => FirstRunSetupOverlayStrings.GetStarted;
    }
}
