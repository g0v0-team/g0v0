// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Mods;
using osu.Game.Overlays.Settings.Templates;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osuTK;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Overlays
{
    public partial class WizardOverlay : ShearedOverlayContainer
    {
        /// <summary>
        /// The fraction of the main area's height taken up by the logo on a normal screen.
        /// </summary>
        public const float NORMAL_LOGO_HEIGHT_RATIO = 0.105f;

        /// <summary>
        /// The fraction of the main area's height taken up by the logo on a large screen.
        /// </summary>
        public const float LARGE_LOGO_HEIGHT_RATIO = 0.55f;

        /// <summary>
        /// The fraction of the main area's height left above the logo on a large screen.
        /// </summary>
        public const float LARGE_LOGO_TOP_RATIO = 0.06f;

        private ScreenStack? stack;

        public ShearedButton? NextButton => DisplayedFooterContent?.NextButton;

        /// <summary>
        /// The close button shown at the left of the footer. Available while the overlay is visible.
        /// </summary>
        public ShearedButton? CloseButton { get; private set; }

        protected int? CurrentStepIndex { get; private set; }

        /// <summary>
        /// The currently displayed screen, if any.
        /// </summary>
        public WizardScreen? CurrentScreen => (WizardScreen?)stack?.CurrentScreen;

        private readonly List<Type> steps = new List<Type>();

        private WizardScreen? activeSubScreen;

        private Container content = null!;
        private Container screenContent = null!;
        private OsuLogo logo = null!;

        private LoadingSpinner loading = null!;
        private ScheduledDelegate? loadingShowDelegate;

        public bool Completed { get; private set; }

        protected bool IsExiting { get; private set; }

        [Resolved(canBeNull: true)]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        protected WizardOverlay(OverlayColourScheme scheme)
            : base(scheme)
        {
        }

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));

            // The wizard is styled independently of the settings UI, so its controls always use the lazer template.
            dependencies.CacheAs<ISettingsTemplate>(LazerSettingsTemplate.DEFAULT);
            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            // The wizard draws its own layout; the standard sheared header is not used.
            Header.Alpha = 0;
            MainAreaContent.Padding = new MarginPadding();

            MainAreaContent.AddRange(new Drawable[]
            {
                content = new PopoverContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = screenContent = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = logo = new OsuLogo
                    {
                        RelativePositionAxes = Axes.Both,
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.Centre,
                        Position = new Vector2(0.5f, 0.5f),
                        Alpha = 0,
                        InputEnabled = false,
                        Action = () => false,
                    },
                },
                loading = new LoadingSpinner
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Alpha = 0,
                },
            });

            logo.OnLoadComplete += _ => updateLogoForCurrentScreen(false);
        }

        [Resolved]
        private ScreenFooter footer { get; set; } = null!;

        public new WizardFooterContent? DisplayedFooterContent => base.DisplayedFooterContent as WizardFooterContent;

        public override VisibilityContainer CreateFooterContent()
        {
            var footerContent = new WizardFooterContent
            {
                ShowNextStep = ShowNextStep,
            };

            footerContent.OnLoadComplete += _ => updateButtons();
            return footerContent;
        }

        public override Drawable? CreateFooterLeadingContent()
        {
            CloseButton = new WizardCloseButton
            {
                Action = confirmExit,
            };

            return CloseButton;
        }

        public override bool OnBackButton()
        {
            if (IsExiting || CurrentStepIndex == null)
                return true;

            Debug.Assert(stack != null);

            if (activeSubScreen != null)
            {
                stack.CurrentScreen.Exit();
                activeSubScreen = null;
                updateLogoForCurrentScreen(true);
                updateButtons();
                return true;
            }

            if (CurrentStepIndex == 0)
            {
                confirmExit();
                return true;
            }

            stack.CurrentScreen.Exit();
            CurrentStepIndex--;
            updateLogoForCurrentScreen(true);
            updateButtons();
            return true;
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (!e.Repeat)
            {
                switch (e.Action)
                {
                    case GlobalAction.Select:
                        if (DisplayedFooterContent?.NextButton.Enabled.Value == true)
                            DisplayedFooterContent.NextButton.TriggerClick();
                        return true;

                    case GlobalAction.Back:
                        footer.BackButton.TriggerClick();
                        return false;
                }
            }

            return base.OnPressed(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            // Clicking outside the content no longer dismisses the wizard.
            return true;
        }

        protected override void PopIn()
        {
            base.PopIn();

            IsExiting = false;
            screenContent.ClearTransforms();
            screenContent.Position = Vector2.Zero;
            screenContent.Show();
            loading.Hide();

            content.ScaleTo(0.99f)
                   .ScaleTo(1, 400, Easing.OutQuint);

            if (CurrentStepIndex == null)
            {
                showFirstStep();
                playLogoIntro();
            }
            else
            {
                updateLogoForCurrentScreen(false);
                updateButtons();
            }
        }

        protected override void PopOut()
        {
            base.PopOut();

            content.ScaleTo(0.99f, 400, Easing.OutQuint);

            if (CurrentStepIndex == null)
            {
                stack?.FadeOut(100)
                     .Expire();
            }
        }

        protected void AddStep<T>()
            where T : WizardScreen
        {
            steps.Add(typeof(T));
        }

        private void showFirstStep()
        {
            Debug.Assert(CurrentStepIndex == null);

            activeSubScreen = null;

            screenContent.Child = stack = new ScreenStack
            {
                RelativeSizeAxes = Axes.Both,
            };

            CurrentStepIndex = -1;
            ShowNextStep();
        }

        private void pushSubScreen(WizardScreen screen)
        {
            if (IsExiting || stack == null || activeSubScreen != null)
                return;

            activeSubScreen = screen;
            screen.ProceedStateChanged += updateButtons;
            stack.Push(screen);
            updateLogoForCurrentScreen(true);
            updateButtons();
        }

        protected virtual void ShowNextStep()
        {
            if (IsExiting)
                return;

            Debug.Assert(CurrentStepIndex != null);
            Debug.Assert(stack != null);

            if (activeSubScreen != null)
            {
                stack.CurrentScreen.Exit();
                activeSubScreen = null;
            }

            CurrentStepIndex++;

            if (CurrentStepIndex < steps.Count)
            {
                var nextScreen = (Screen)Activator.CreateInstance(steps[CurrentStepIndex.Value])!;

                if (nextScreen is WizardScreen wizardScreen)
                {
                    wizardScreen.ProceedStateChanged += updateButtons;
                    wizardScreen.FinishRequested += completeWizard;
                    wizardScreen.RestartRequested += confirmRestart;
                    wizardScreen.SubScreenRequested += pushSubScreen;
                }

                loadingShowDelegate = Scheduler.AddDelayed(() => loading.FadeIn(100), 200);
                nextScreen.OnLoadComplete += _ =>
                {
                    loadingShowDelegate?.Cancel();
                    loading.Hide();
                    updateButtons();
                };

                stack.Push(nextScreen);
                updateLogoForCurrentScreen(true, firstPush: CurrentStepIndex == 0);
            }
            else
            {
                CurrentStepIndex = null;
                activeSubScreen = null;
                Completed = true;
                Hide();
            }

            updateButtons();
        }

        private void updateButtons() => DisplayedFooterContent?.UpdateButtons(CurrentStepIndex, CurrentScreen, steps);

        private void playLogoIntro()
        {
            if (logo.Size.Y <= 0)
            {
                logo.OnLoadComplete += _ => playLogoIntro();
                return;
            }

            var target = getLogoTransform(CurrentScreen?.Layout ?? WizardScreenLayout.Large);

            logo.ClearTransforms();
            logo.InputEnabled = false;
            logo.Position = new Vector2(0.5f, -0.15f);
            logo.Scale = Vector2.One * target.Scale;
            logo.Alpha = 0;

            logo.FadeIn(450, Easing.OutQuint);
            logo.MoveTo(target.Position, 750, Easing.OutCubic);
        }

        private void updateLogoForCurrentScreen(bool animated, bool firstPush = false)
        {
            if (logo.Size.Y <= 0)
                return;

            if (IsExiting)
                return;

            var target = getLogoTransform(CurrentScreen?.Layout ?? WizardScreenLayout.Normal);

            logo.ClearTransforms();

            if (firstPush)
            {
                logo.Alpha = 0;
            }

            if (animated)
            {
                logo.MoveTo(target.Position, 500, Easing.OutQuint);
                logo.ScaleTo(target.Scale, 500, Easing.OutQuint);
            }
            else
            {
                logo.Position = target.Position;
                logo.Scale = Vector2.One * target.Scale;

                if (CurrentStepIndex != null)
                    logo.Alpha = 1;
            }
        }

        private (Vector2 Position, float Scale) getLogoTransform(WizardScreenLayout layout)
        {
            float width = MainAreaContent.DrawWidth;
            float height = MainAreaContent.DrawHeight;

            if (width <= 0 || height <= 0 || logo.Size.Y <= 0)
                return (new Vector2(0.5f, 0.5f), 1);

            if (layout == WizardScreenLayout.Large)
            {
                float pixelSize = MathF.Min(height * LARGE_LOGO_HEIGHT_RATIO, width * 0.6f);
                float scale = pixelSize / logo.Size.Y;
                float y = (height * LARGE_LOGO_TOP_RATIO + pixelSize * 0.5f) / height;

                return (new Vector2(0.5f, y), scale);
            }
            else
            {
                float pixelSize = height * NORMAL_LOGO_HEIGHT_RATIO;

                return (new Vector2(0.5f, WizardScreen.LOGO_AREA_RATIO / 2f), pixelSize / logo.Size.Y);
            }
        }

        private void confirmExit()
        {
            if (IsExiting || CurrentStepIndex == null)
                return;

            if (dialogOverlay == null)
            {
                dismissWizard(false);
                return;
            }

            dialogOverlay.Push(new WizardExitDialog(FirstRunSetupOverlayStrings.ExitWizardTitle, FirstRunSetupOverlayStrings.ExitWizardDescription, FirstRunSetupOverlayStrings.ExitWizardConfirm,
                () => dismissWizard(false)));
        }

        private void confirmRestart()
        {
            if (IsExiting)
                return;

            if (dialogOverlay == null)
            {
                restartGame();
                return;
            }

            dialogOverlay.Push(new WizardExitDialog(FirstRunSetupOverlayStrings.RestartConfirmTitle, FirstRunSetupOverlayStrings.RestartConfirmBody, FirstRunSetupOverlayStrings.RestartNow,
                restartGame));
        }

        private void restartGame()
        {
            if (IsExiting)
                return;

            IsExiting = true;
            game?.RestartAppWhenExited();
            game?.AttemptExit();
        }

        private void completeWizard() => dismissWizard(true);

        private void dismissWizard(bool completed)
        {
            if (IsExiting)
                return;

            IsExiting = true;
            Completed = completed;

            WizardDismissed(completed);

            CurrentStepIndex = null;
            activeSubScreen = null;

            // Other elements fade downwards while the logo returns to its usual place.
            screenContent.MoveToY(100, 450, Easing.OutQuint)
                         .FadeOut(350, Easing.OutQuint);

            DisplayedFooterContent?.MoveToY(100, 450, Easing.OutQuint).FadeOut(350, Easing.OutQuint);

            logo.ClearTransforms();
            logo.MoveTo(new Vector2(0.5f, 0.5f), 600, Easing.OutQuint)
                .ScaleTo(1, 600, Easing.OutQuint)
                .OnComplete(_ =>
                {
                    logo.InputEnabled = true;
                    Hide();
                });
        }

        /// <summary>
        /// Invoked when the wizard is dismissed, either after completion or after confirming an early exit.
        /// </summary>
        protected virtual void WizardDismissed(bool completed)
        {
        }

        public partial class WizardFooterContent : VisibilityContainer
        {
            public ShearedButton NextButton { get; private set; } = null!;

            public Action? ShowNextStep;

            [BackgroundDependencyLoader]
            private void load(OverlayColourProvider colourProvider)
            {
                RelativeSizeAxes = Axes.Both;

                Padding = new MarginPadding { Right = OsuGame.SCREEN_EDGE_MARGIN };

                InternalChild = NextButton = new ShearedButton
                {
                    RelativeSizeAxes = Axes.X,
                    Text = FirstRunSetupOverlayStrings.GetStarted,
                    DarkerColour = colourProvider.Colour3,
                    LighterColour = colourProvider.Colour2,
                    Action = () => ShowNextStep?.Invoke(),
                };
            }

            public void UpdateButtons(int? currentStep, WizardScreen? currentScreen, IReadOnlyList<Type> steps)
            {
                bool showNext = currentStep != null && (currentScreen?.ShowNextButton ?? true);

                NextButton.Enabled.Value = showNext && (currentScreen?.CanProceed ?? true);
                NextButton.Alpha = showNext ? 1 : 0;

                if (!showNext)
                    return;

                int step = currentStep!.Value;
                bool isLastStep = step == steps.Count - 1;

                if (currentScreen?.NextStepText != null)
                    NextButton.Text = currentScreen.NextStepText.Value;
                else
                {
                    NextButton.Text = isLastStep
                        ? CommonStrings.Finish
                        : LocalisableString.Interpolate($@"{CommonStrings.Next} ({steps[step + 1].GetLocalisableDescription()})");
                }
            }

            protected override void PopIn()
            {
                this.FadeIn();
            }

            protected override void PopOut()
            {
                this.Delay(400).FadeOut();
            }
        }

        private partial class WizardCloseButton : ShearedButton
        {
            public WizardCloseButton()
            {
                Width = 50;
                ButtonContent.Child = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(16),
                    Icon = FontAwesome.Solid.Times,
                    Colour = Colour4.FromHex(@"d0d0d0"),
                };
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                DarkerColour = Colour4.FromHex(@"4a4a4a");
                LighterColour = Colour4.FromHex(@"686868");
            }
        }

        private partial class WizardExitDialog : PopupDialog
        {
            public WizardExitDialog(LocalisableString title, LocalisableString body, LocalisableString confirmText, Action onConfirm)
            {
                HeaderText = title;
                BodyText = body;
                Icon = FontAwesome.Solid.ExclamationTriangle;

                Buttons = new PopupDialogButton[]
                {
                    new PopupDialogOkButton
                    {
                        Text = confirmText,
                        Action = onConfirm,
                    },
                    new PopupDialogCancelButton
                    {
                        Text = WebCommonStrings.ButtonsCancel,
                    },
                };
            }
        }
    }
}
