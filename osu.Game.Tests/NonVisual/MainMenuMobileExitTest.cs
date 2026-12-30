// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class MainMenuMobileExitTest
    {
        [Test]
        public void TestLegacyExitAndAttemptExitSuspendWithoutExitingMainMenu()
        {
            using (var host = new NonExitingHeadlessGameHost())
            {
                var game = new OsuGameTestScene.TestOsuGame(host.Storage, new DummyAPIAccess());
                Task hostTask = Task.Factory.StartNew(() => host.Run(game), TaskCreationOptions.LongRunning);

                try
                {
                    waitFor(() => game.IsLoaded && game.ScreenStack?.CurrentScreen is MainMenu, @"MainMenu did not load in time.", hostTask);

                    MainMenu menu = null!;
                    LegacyButtonSystem legacyButtons = null!;

                    runOnUpdateThread(host, () =>
                    {
                        game.LocalConfig.SetValue(OsuSetting.LegacyMainMenu, true);
                        menu = (MainMenu)game.ScreenStack.CurrentScreen;
                        legacyButtons = game.ChildrenOfType<LegacyButtonSystem>().Single();
                    });

                    waitFor(() => legacyButtons.IsLoaded && legacyButtons.IsPresent, @"LegacyButtonSystem did not become present.", hostTask);

                    runOnUpdateThread(host, () =>
                    {
                        legacyButtons.SetIdle(false, instant: true);
                        legacyButtons.ChildrenOfType<LegacyMenuButton>().Single(b => b.Kind == "exit").TriggerClick();
                    });

                    Assert.That(host.SuspendCount, Is.EqualTo(1));
                    Assert.That(game.ScreenStack.CurrentScreen, Is.SameAs(menu));
                    Assert.That(game.ChildrenOfType<DialogOverlay>().SingleOrDefault()?.CurrentDialog, Is.Null);

                    runOnUpdateThread(host, () => game.AttemptExit());
                    waitFor(() => host.SuspendCount == 2, @"AttemptExit did not suspend to background.", hostTask);
                    Assert.That(game.ScreenStack.CurrentScreen, Is.SameAs(menu));

                    // Hosts that can neither exit nor suspend (e.g. iOS) must still keep MainMenu alive.
                    host.CanSuspend = false;
                    runOnUpdateThread(host, () => menu.Exit());
                    Assert.That(host.SuspendCount, Is.EqualTo(2));
                    Assert.That(game.ScreenStack.CurrentScreen, Is.SameAs(menu));
                }
                finally
                {
                    host.AllowExit = true;
                    host.Exit();
                    hostTask.GetAwaiter().GetResult();
                }
            }
        }

        private static void runOnUpdateThread(NonExitingHeadlessGameHost host, Action action)
        {
            using (var done = new ManualResetEventSlim())
            {
                Exception? caught = null;

                host.UpdateThread.Scheduler.Add(() =>
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        caught = ex;
                    }
                    finally
                    {
                        done.Set();
                    }
                });

                Assert.That(done.Wait(TimeSpan.FromSeconds(30)), Is.True, @"Timed out waiting for update thread action.");

                if (caught != null)
                    throw caught;
            }
        }

        private static void waitFor(Func<bool> predicate, string message, Task hostTask, int timeoutMs = 60000)
        {
            long deadline = Environment.TickCount64 + timeoutMs;

            while (Environment.TickCount64 < deadline)
            {
                if (hostTask.IsFaulted)
                    hostTask.GetAwaiter().GetResult();

                if (predicate())
                    return;

                Thread.Sleep(50);
            }

            Assert.Fail(message);
        }

        private class NonExitingHeadlessGameHost : CleanRunHeadlessGameHost
        {
            public bool AllowExit { get; set; }

            public bool CanSuspend { get; set; } = true;

            public int SuspendCount { get; private set; }

            public override bool CanExit => AllowExit;

            public override bool CanSuspendToBackground => CanSuspend;

            public override bool SuspendToBackground()
            {
                SuspendCount++;
                return true;
            }
        }
    }
}
