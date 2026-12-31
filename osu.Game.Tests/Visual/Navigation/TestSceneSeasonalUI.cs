// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Screens;
using osu.Game.Screens.Select;
using osu.Game.Seasonal;
using osu.Game.Tests.Beatmaps.IO;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneSeasonalUI : OsuGameTestScene
    {
        public override void SetUpSteps()
        {
            // suppressed as this test needs to set up `SeasonalUIConfig.Enabled` static
            // before launching game instances
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestMenuSeasonal(bool enabled)
        {
            AddStep("set seasonal UI", () => SeasonalUIConfig.Enabled = enabled);

            CreateNewGame();
            ConfirmAtMainMenu();

            SoloSongSelect? songSelect = null;

            PushAndConfirm(() => songSelect = new SoloSongSelect());

            AddUntilStep("wait for no track", () => Game.MusicController.CurrentTrack.IsDummyDevice);

            // g0v0 does not bundle a theme beatmap. Provide a playable beatmap fixture to verify music resumption.
            AddStep("import a playable track", () => BeatmapImportHelper.LoadOszIntoOsu(Game).WaitSafely());
            AddUntilStep("wait for selected beatmap", () => !Game.Beatmap.IsDefault);
            AddStep("return to menu", () => songSelect.Exit());

            AddUntilStep("wait for track", () => !Game.MusicController.CurrentTrack.IsDummyDevice && Game.MusicController.IsPlaying);

            AddStep("disable seasonal", () => SeasonalUIConfig.Enabled = false);
        }
    }
}
