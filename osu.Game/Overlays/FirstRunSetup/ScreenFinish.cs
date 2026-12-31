// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Rulesets;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    [LocalisableDescription(typeof(CommonStrings), nameof(CommonStrings.Finish))]
    public partial class ScreenFinish : WizardScreen
    {
        [Resolved(canBeNull: true)]
        private RulesetStore? rulesets { get; set; }

        public override WizardScreenLayout Layout => WizardScreenLayout.Large;

        public override bool ShowNextButton => false;

        protected override Drawable CreateLayout() => CreateLargeLayout();

        [BackgroundDependencyLoader]
        private void load(FirstRunSetupState state, OsuConfigManager config)
        {
            bool requiresRestart = state.RequiresRestart(config, rulesets);

            Content.Spacing = new Vector2(0, 14);
            Content.Children = new Drawable[]
            {
                new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = FirstRunSetupOverlayStrings.FinishHeadingSmall,
                    Font = OsuFont.UI.With(size: 18, weight: FontWeight.Medium),
                    Colour = OverlayColourProvider.Light2,
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = FirstRunSetupOverlayStrings.FinishHeadingLarge,
                    Font = OsuFont.GetFont(size: 46, weight: FontWeight.Bold),
                    Colour = OverlayColourProvider.Highlight1,
                },
                new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: CONTENT_FONT_SIZE))
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    TextAnchor = Anchor.TopCentre,
                    Text = FirstRunSetupOverlayStrings.RestartRequiredNote,
                    Colour = OverlayColourProvider.Content1,
                    Alpha = requiresRestart ? 1 : 0,
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        new RoundedButton
                        {
                            Size = new Vector2(200, 46),
                            Text = FirstRunSetupOverlayStrings.RestartNow,
                            Action = RequestRestart,
                            Alpha = requiresRestart ? 1 : 0,
                        },
                        new RoundedButton
                        {
                            Size = new Vector2(200, 46),
                            Text = FirstRunSetupOverlayStrings.RestartLater,
                            BackgroundColour = OverlayColourProvider.Background4,
                            Action = RequestFinish,
                            Alpha = requiresRestart ? 1 : 0,
                        },
                        new RoundedButton
                        {
                            Size = new Vector2(200, 46),
                            Text = FirstRunSetupOverlayStrings.FinishButton,
                            Action = RequestFinish,
                            Alpha = requiresRestart ? 0 : 1,
                        },
                    },
                },
            };
        }
    }
}
