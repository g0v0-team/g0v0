// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Screens.Play;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Gameplay
{
    public partial class TestSceneGlassGameplayMenuOverlay : OsuGameTestScene
    {
        protected override TestOsuGame CreateTestGame() => new GlassTestOsuGame(LocalStorage, API);

        [Test]
        public void TestGlassPauseOverlay()
        {
            PauseOverlay overlay = null!;

            AddStep("create pause overlay", () =>
            {
                overlay = new PauseOverlay
                {
                    OnResume = () => { },
                    OnRetry = () => { },
                    OnQuit = () => { },
                };

                Game.Add(overlay);
                overlay.Show();
            });

            AddUntilStep("glass buttons created", () => overlay.ChildrenOfType<GlassDialogButton>().Count(), () => Is.EqualTo(3));
            AddAssert("resume button is primary", () => overlay.ChildrenOfType<GlassDialogButton>().First().Primary);
            AddAssert("buttons fit panel column", () => overlay.ChildrenOfType<GlassDialogButton>().All(b => b.DrawWidth <= 300.5f));
            AddStep("press down", () => InputManager.Key(Key.Down));
            AddAssert("keyboard selection works", () => overlay.Buttons.First().State == SelectionState.Selected);
            AddStep("hide overlay", () => overlay.Hide());
        }

        [Test]
        public void TestGlassFailOverlay()
        {
            FailOverlay overlay = null!;

            AddStep("show fail overlay", () =>
            {
                Game.Add(overlay = new FailOverlay { OnRetry = () => { }, OnQuit = () => { } });
                overlay.Show();
            });
            AddUntilStep("glass retry is primary", () => overlay.ChildrenOfType<GlassDialogButton>().Any(b => b.RetryPrimary));
            AddAssert("save replay is present", () => overlay.ChildrenOfType<SaveFailedScoreButton>().Any());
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
