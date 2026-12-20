// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Framework.Extensions;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Tests.Resources;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneGlassMainMenu : OsuGameTestScene
    {
        protected override TestOsuGame CreateTestGame() => new GlassTestOsuGame(LocalStorage, API);

        [Test]
        public void TestGlassMenuReplacesClassicMenu()
        {
            AddUntilStep("glass menu loaded", () => Game.ChildrenOfType<GlassMainMenu>().SingleOrDefault()?.IsLoaded, () => Is.True);
            AddAssert("glass menu fills game", () => Game.ChildrenOfType<GlassMainMenu>().Single().DrawWidth, () => Is.GreaterThan(0));
            AddAssert("classic menu hidden", () => Game.ChildrenOfType<ButtonSystem>().All(b => b.Alpha == 0));
            AddAssert("classic ticker hidden", () => Game.ChildrenOfType<SongTicker>().All(t => t.Alpha == 0));
            AddStep("import a playable beatmap", () => Game.BeatmapManager.Import(TestResources.GetTestBeatmapForImport()).WaitSafely());

            AddStep("open hub", () => Game.ChildrenOfType<GlassMainMenu>().Single().ToggleHub());
            AddAssert("hub is open", () => Game.ChildrenOfType<GlassMainMenu>().Single().HubOpen);

            AddStep("start solo", () =>
            {
                InputManager.Key(Key.Down);
                InputManager.Key(Key.Enter);
            });
            AddUntilStep("solo song select entered", () => Game.ScreenStack.CurrentScreen, () => Is.TypeOf<GlassSongSelect>());
            AddUntilStep("imported beatmap is visible in the glass list", () => Game.ChildrenOfType<GlassMarquee>().Any(m => m.IsPresent && m.Text.ToString() == Game.Beatmap.Value.Metadata.Title));
            AddStep("open sorting menu", () =>
            {
                var dropdown = Game.ChildrenOfType<GlassDropdown<SortMode>>().Single(d => d.Name == "Beatmap sorting");
                InputManager.MoveMouseTo(dropdown.ChildrenOfType<DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("sorting menu is open", () => Game.ChildrenOfType<GlassDropdown<SortMode>>().Single().ChildrenOfType<OsuDropdown<SortMode>.OsuDropdownMenu>().Single().State == MenuState.Open);
            AddStep("close sorting menu", () => Game.ChildrenOfType<GlassDropdown<SortMode>>().Single().Back());
            AddStep("filter out the imported map", () => Game.ChildrenOfType<GlassSearchTextBox>().Single(t => t.Name == "Beatmap search").Text = "no-such-beatmap-v3-test");
            AddUntilStep("no matches are announced", () => Game.ChildrenOfType<GlassMarquee>().Any(m => m.IsPresent && m.Text.Equals(SongSelectStrings.NoMatchingBeatmaps)));
            AddStep("clear search", () => Game.ChildrenOfType<GlassSearchTextBox>().Single(t => t.Name == "Beatmap search").Text = string.Empty);
            AddUntilStep("play is available", () => Game.ChildrenOfType<GlassButton>().Any(b => b.IsPresent && b.Enabled.Value && b.Text.Equals(UserInterfaceStrings.GlassMenuStart)));
            AddStep("back to hub", () => InputManager.Key(Key.Escape));
            AddUntilStep("hub restored", () => Game.ChildrenOfType<GlassMainMenu>().Single().HubOpen);
            AddStep("close hub with Escape", () => InputManager.Key(Key.Escape));
            AddAssert("hub closed", () => !Game.ChildrenOfType<GlassMainMenu>().Single().HubOpen);
        }

        [Test]
        public void TestGlassLoaderAndResults()
        {
            HeldPlayerLoader loader = null!;
            AddStep("import a playable beatmap", () => Game.BeatmapManager.Import(TestResources.GetTestBeatmapForImport()).WaitSafely());
            AddStep("open loader", () =>
            {
                var beatmap = Game.BeatmapManager.QueryBeatmapSet(s => !s.Protected)!.Value.Beatmaps.First();
                Game.Beatmap.Value = Game.BeatmapManager.GetWorkingBeatmap(beatmap);
                Game.ScreenStack.Push(loader = new HeldPlayerLoader());
            });
            AddUntilStep("glass loader is visible", () => loader.HasEntered && loader.ChildrenOfType<GlassMarquee>().Any(m => m.IsPresent));
            AddStep("open results", () =>
            {
                var score = TestResources.CreateTestScoreInfo(Game.Beatmap.Value.BeatmapInfo);
                Game.ScreenStack.Push(new SoloResultsScreen(score));
            });
            AddUntilStep("glass results rendered", () => Game.ChildrenOfType<GlassResultsDisplay>().SingleOrDefault()?.IsLoaded, () => Is.True);
        }

        private partial class HeldPlayerLoader() : PlayerLoader(() => new TestPlayer())
        {
            protected override bool ReadyForGameplay => false;

            public bool HasEntered { get; private set; }

            public override void OnEntering(ScreenTransitionEvent e)
            {
                base.OnEntering(e);
                HasEntered = true;
            }
        }

        private partial class GlassTestOsuGame : TestOsuGame
        {
            public GlassTestOsuGame(Storage storage, IAPIProvider api)
                : base(storage, api)
            {
            }

            public override void SetHost(GameHost host)
            {
                base.SetHost(host);
                LocalConfig.SetValue(OsuSetting.InterfaceStyle, InterfaceStyle.Glass);
            }
        }
    }
}
