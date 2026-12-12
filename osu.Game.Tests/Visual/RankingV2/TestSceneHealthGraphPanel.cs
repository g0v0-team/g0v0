// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Lines;
using osu.Framework.Testing;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.RankingV2.Extended;

namespace osu.Game.Tests.Visual.RankingV2
{
    public partial class TestSceneHealthGraphPanel : OsuTestScene
    {
        [TestCase(1)]
        [TestCase(2)]
        public void TestZeroTimeSpan(int sampleCount)
        {
            setGraph(Enumerable.Range(0, sampleCount).Select(i => new HealthValue(1000, 1 - i * 0.5)).ToArray());
            AddAssert("samples are plotted at the left edge", () => path.Vertices.Count == sampleCount && path.Vertices.All(v => v.X == 0));
        }

        [Test]
        public void TestInvalidSamplesAreIgnored()
        {
            setGraph(new HealthValue(1000, 1), new HealthValue(double.NaN, 0), new HealthValue(1500, double.PositiveInfinity), new HealthValue(2000, 0.5));
            AddAssert("only valid samples are plotted", () => path.Vertices.Count == 2 && path.Vertices[0].X == 0 && path.Vertices[1].X > 0);
            AddAssert("path origin is finite", () => float.IsFinite(path.OriginPosition.X) && float.IsFinite(path.OriginPosition.Y));
        }

        [Test]
        public void TestNoValidSamples()
        {
            setGraph(new HealthValue(1000, double.NaN));
            AddAssert("no path is created", () => !this.ChildrenOfType<SmoothPath>().Any());
        }

        private SmoothPath path => this.ChildrenOfType<SmoothPath>().Single();

        private void setGraph(params HealthValue[] samples)
        {
            AddStep("show health graph", () => Child = new HealthGraphPanel(new ScoreInfo { HealthGraph = samples.ToList() })
            {
                RelativeSizeAxes = Axes.X,
            });
        }
    }
}
