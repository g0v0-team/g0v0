// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneFormAccordion : OsuManualInputManagerTestScene
    {
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private FormAccordion accordion = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create accordion", () =>
            {
                Child = new Container
                {
                    Size = new Vector2(400, 500),
                    Child = accordion = new FormAccordion
                    {
                        Title = "Accordion title",
                        Description = "Accordion description",
                        Icon = FontAwesome.Solid.Cog,
                        Content =
                        {
                            new Box
                            {
                                Size = new Vector2(100, 80),
                            },
                        },
                    },
                };
            });
        }

        [Test]
        public void TestExpandAndCollapse()
        {
            AddAssert("collapsed by default", () => !accordion.Expanded);
            AddWaitStep("wait for load", 2);
            AddAssert("collapsed content hidden", () => accordion.Content.Alpha == 0);

            float collapsedHeight = 0;

            AddStep("record collapsed height", () => collapsedHeight = accordion.DrawHeight);

            AddStep("click header", () =>
            {
                InputManager.MoveMouseTo(accordion.ScreenSpaceDrawQuad.TopLeft + new Vector2(accordion.DrawWidth / 2, 20));
                InputManager.Click(MouseButton.Left);
            });

            AddAssert("content fading in", () => accordion.Content.Alpha > 0 && accordion.Content.Alpha < 1);
            AddUntilStep("expanded", () => accordion.Expanded);
            AddUntilStep("content fully visible", () => accordion.Content.Alpha == 1);
            AddUntilStep("height grew", () => accordion.DrawHeight > collapsedHeight + 50);

            AddStep("click header again", () =>
            {
                InputManager.MoveMouseTo(accordion.ScreenSpaceDrawQuad.TopLeft + new Vector2(accordion.DrawWidth / 2, 20));
                InputManager.Click(MouseButton.Left);
            });

            AddAssert("content fading out", () => accordion.Content.Alpha > 0 && accordion.Content.Alpha < 1);
            AddUntilStep("collapsed", () => !accordion.Expanded);
            AddUntilStep("content hidden", () => accordion.Content.Alpha == 0);
            AddUntilStep("height shrank", () => accordion.DrawHeight <= collapsedHeight + 1);
        }

        [Test]
        public void TestExpandedOnLoad()
        {
            AddStep("create expanded accordion", () =>
            {
                Child = new Container
                {
                    Size = new Vector2(400, 500),
                    Child = accordion = new FormAccordion
                    {
                        Title = "Accordion title",
                        Expanded = true,
                        Content =
                        {
                            new Box
                            {
                                Size = new Vector2(100, 80),
                            },
                        },
                    },
                };
            });

            AddUntilStep("loaded", () => accordion.IsLoaded);
            AddAssert("content visible immediately", () => accordion.Content.Alpha == 1);
        }
    }
}
