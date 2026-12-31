// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.Chat;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    [LocalisableDescription(typeof(FirstRunSetupOverlayStrings), nameof(FirstRunSetupOverlayStrings.FeaturesTitle))]
    public partial class ScreenFeatures : WizardScreen
    {
        private const string documentation_url = @"https://docs.g0v0.top/g0v0/";

        [Resolved(canBeNull: true)]
        private OsuGame? game { get; set; }

        [Resolved]
        private GameHost host { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
            };

            content.Add(new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: CONTENT_FONT_SIZE))
            {
                Text = FirstRunSetupOverlayStrings.FeaturesDescription,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            });

            content.Add(new RoundedButton
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(300, 44),
                Text = FirstRunSetupOverlayStrings.OpenDocumentationButton,
                Action = openDocumentation,
            });

            content.Add(createFeatureAccordion(FontAwesome.Solid.Bars, FirstRunSetupOverlayStrings.FeatureToolbarTitle, FirstRunSetupOverlayStrings.FeatureToolbarDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Eye, FirstRunSetupOverlayStrings.FeaturePureModeTitle, FirstRunSetupOverlayStrings.FeaturePureModeDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Video, FirstRunSetupOverlayStrings.FeatureRecordingTitle, FirstRunSetupOverlayStrings.FeatureRecordingDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Camera, FirstRunSetupOverlayStrings.FeatureScreenshotsTitle, FirstRunSetupOverlayStrings.FeatureScreenshotsDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Music, FirstRunSetupOverlayStrings.FeatureThemeMusicTitle, FirstRunSetupOverlayStrings.FeatureThemeMusicDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Image, FirstRunSetupOverlayStrings.FeatureBackgroundEditorTitle, FirstRunSetupOverlayStrings.FeatureBackgroundEditorDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.Images, FirstRunSetupOverlayStrings.FeatureImagePreviewTitle, FirstRunSetupOverlayStrings.FeatureImagePreviewDescription));
            content.Add(createFeatureAccordion(FontAwesome.Solid.History, FirstRunSetupOverlayStrings.FeatureLegacyStyleTitle, FirstRunSetupOverlayStrings.FeatureLegacyStyleDescription));

            Content.Children = new Drawable[] { content };
        }

        private void openDocumentation()
        {
            if (game != null)
                game.OpenUrlExternally(documentation_url, LinkWarnMode.NeverWarn);
            else
                host.OpenUrlExternally(documentation_url);
        }

        private FormAccordion createFeatureAccordion(IconUsage icon, LocalisableString title, LocalisableString description)
        {
            var accordion = new FormAccordion
            {
                Icon = icon,
                Title = title,
            };

            accordion.Content.Add(new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: 14))
            {
                Text = description,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Colour = OverlayColourProvider.Light1,
            });

            return accordion;
        }
    }
}
