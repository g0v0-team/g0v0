// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneFormRadioGroup : OsuManualInputManagerTestScene
    {
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private readonly BindableInt current = new BindableInt(1);
        private FormRadioGroup<int> group = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create radio group", () =>
            {
                Child = new Container
                {
                    Size = new Vector2(500, 500),
                    Child = group = new FormRadioGroup<int>
                    {
                        Title = "Group title",
                        Description = "Group description",
                        Current = current,
                        Items = new[]
                        {
                            new FormRadioOption<int>
                            {
                                Title = "Option 1",
                                Description = "First option",
                                Value = 1,
                            },
                            new FormRadioOption<int>
                            {
                                Title = "Option 2",
                                Description = "Second option",
                                Value = 2,
                            },
                            new FormRadioOption<int>
                            {
                                Title = "Option 3",
                                Value = 3,
                            },
                        },
                    },
                };
            });
        }

        [Test]
        public void TestSelection()
        {
            AddWaitStep("wait for load", 3);

            AddAssert("first option selected", () => this.ChildrenOfType<FormRadioOption<int>>().First().Selected);
            AddAssert("first option check visible", () => this.ChildrenOfType<FormRadioOption<int>>().First().ChildrenOfType<SpriteIcon>().Single().Alpha > 0.99f);
            AddAssert("second option not selected", () => !this.ChildrenOfType<FormRadioOption<int>>().ElementAt(1).Selected);

            AddStep("click second option", () => this.ChildrenOfType<FormRadioOption<int>>().ElementAt(1).TriggerClick());

            AddUntilStep("current updated", () => current.Value == 2);
            AddUntilStep("second option selected", () => this.ChildrenOfType<FormRadioOption<int>>().ElementAt(1).Selected);
            AddUntilStep("second option check visible", () => this.ChildrenOfType<FormRadioOption<int>>().ElementAt(1).ChildrenOfType<SpriteIcon>().Single().Alpha > 0.99f);
            AddUntilStep("first option check hidden", () => this.ChildrenOfType<FormRadioOption<int>>().First().ChildrenOfType<SpriteIcon>().Single().Alpha < 0.01f);
            AddAssert("second option uses focused style", () => this.ChildrenOfType<FormRadioOption<int>>().ElementAt(1).ChildrenOfType<FormControlBackground>().Single().VisualStyle == VisualStyle.Focused);
        }
    }
}
