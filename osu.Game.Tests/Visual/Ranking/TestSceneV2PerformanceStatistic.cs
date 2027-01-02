// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Cursor;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko.Difficulty;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Expanded.Statistics;
using osu.Game.Screens.Ranking.Statistics;
using osu.Game.Tests.Resources;
using osuTK.Input;
using PerformanceBar = osu.Game.Screens.Ranking.Statistics.PerformanceBreakdownChart.PerformanceBar;

namespace osu.Game.Tests.Visual.Ranking
{
    public partial class TestSceneV2PerformanceStatistic : OsuManualInputManagerTestScene
    {
        [Cached(typeof(BeatmapDifficultyCache))]
        private readonly TestDifficultyCache difficultyCache = new TestDifficultyCache();

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TestFullComboEstimateAndMaximum(bool perfect, bool hidden)
        {
            PerformanceStatistic statistic = null!;
            Container estimateArea = null!;
            ScoreInfo score = null!;
            double fullComboExpected = 0;
            double perfectExpected = 0;
            AddStep("load score and local difficulty", () =>
            {
                score = TestResources.CreateTestScoreInfo();
                score.Mods = hidden ? new Mod[] { new OsuModHidden() } : Array.Empty<Mod>();
                score.Statistics = new Dictionary<HitResult, int>
                {
                    [HitResult.Great] = perfect ? 100 : 85,
                    [HitResult.Ok] = perfect ? 0 : 10,
                    [HitResult.Miss] = perfect ? 0 : 5,
                };
                score.MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = 100 };
                score.Accuracy = perfect ? 1 : 26500.0 / 30000;
                score.MaxCombo = perfect ? 100 : 30;
                score.PP = 12;
                score.Rank = perfect ? (hidden ? ScoreRank.XH : ScoreRank.X) : ScoreRank.B;
                var attributes = new OsuDifficultyAttributes { MaxCombo = 100, HitCircleCount = 100 };
                var calculator = ModSpecificCalculation.CreatePerformanceCalculator(new OsuRuleset())!;
                fullComboExpected = calculator.Calculate(FullComboScoreInfo.Create(score)!, attributes).Total;
                perfectExpected = calculator.Calculate(PerfectScoreInfo.Create(score)!, attributes).Total;
                // A cache maximum that differs from the score's own calculator, which the display should not prefer.
                difficultyCache.Difficulty = new StarDifficulty(attributes, new PerformanceAttributes { Total = 123 });
                Child = new Container
                {
                    Width = 165,
                    Y = 50,
                    AutoSizeAxes = Axes.Y,
                    Child = statistic = new PerformanceStatistic(score) { UseV2Style = true },
                };
            });
            AddUntilStep("maximum is this play's perfect PP", () => statistic.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == $"/{Math.Round(perfectExpected, MidpointRounding.AwayFromZero)}"));
            AddStep("show values", () => statistic.Appear());
            AddUntilStep("server PP preserved", () => statistic.ChildrenOfType<StatisticCounter>().Single().DisplayedCount, () => Is.EqualTo(12));
            AddAssert("no SS estimate", () => statistic.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString().StartsWith("if SS", StringComparison.Ordinal)), () => Is.False);
            AddStep("grab estimate area", () => estimateArea = statistic.ChildrenOfType<Container>().Single(t => t.Name == "If FC performance"));
            AddAssert("original miss count unchanged", () => score.Statistics[HitResult.Miss], () => Is.EqualTo(perfect ? 0 : 5));

            if (perfect)
            {
                AddAssert("no FC estimate for a full combo", () => estimateArea.ChildrenOfType<SpriteText>().Single().Text.ToString(), () => Is.Empty);
            }
            else
            {
                AddAssert("FC estimate shown", () => estimateArea.ChildrenOfType<SpriteText>().Single().Text.ToString(), () => Is.EqualTo($"if FC {Math.Round(fullComboExpected, MidpointRounding.AwayFromZero)}pp"));
                AddAssert("FC sits above PP", () => estimateArea.ScreenSpaceDrawQuad.AABBFloat.Bottom <= statistic.ScreenSpaceDrawQuad.AABBFloat.Top);
                AddAssert("FC tooltip explains gain", () => ((IHasTooltip)estimateArea).TooltipText.ToString(), () => Is.EqualTo("PP you can gain if you achieve FC."));
            }
        }

        [TestCase(112.34, "+12.34pp")]
        [TestCase(87.66, "-12.34pp")]
        [TestCase(100, "+0.00pp")]
        public void TestPersonalBestPP(double pp, string expected)
        {
            PerformanceStatistic statistic = null!;
            AddStep("load score and previous best", () =>
            {
                difficultyCache.Difficulty = null;
                var score = TestResources.CreateTestScoreInfo();
                score.PP = pp;
                var previous = score.DeepClone();
                previous.PP = 100;
                Child = statistic = new PerformanceStatistic(score)
                {
                    UseV2Style = true,
                    ComparisonScore = { Value = previous },
                };
            });
            AddUntilStep("loaded", () => statistic.IsLoaded);
            AddStep("show values", () => statistic.Appear());
            AddUntilStep("PP delta is relative to beatmap PB", () => statistic.ChildrenOfType<osu.Game.Screens.Ranking.V2StatisticChange>().Single()
                                                                              .ChildrenOfType<SpriteText>().Single().Text.ToString(), () => Is.EqualTo(expected));
        }

        [Test]
        public void TestPerformanceBreakdown()
        {
            PerformanceBreakdownChart chart = null!;
            string expectedAim = null!;
            AddStep("load performance breakdown", () =>
            {
                var score = TestResources.CreateTestScoreInfo();
                score.Mods = Array.Empty<Mod>();
                score.Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 990, [HitResult.Ok] = 10 };
                score.MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = 1000 };
                score.Accuracy = 298.0 / 300;
                score.MaxCombo = 1000;
                var attributes = new OsuDifficultyAttributes
                {
                    MaxCombo = 1000,
                    HitCircleCount = 1000,
                    AimDifficulty = 6.5,
                    SpeedDifficulty = 4,
                    SpeedNoteCount = 500,
                    SliderFactor = 1
                };
                var calculator = ModSpecificCalculation.CreatePerformanceCalculator(new OsuRuleset())!;
                var actual = (OsuPerformanceAttributes)calculator.Calculate(score, attributes);
                var perfect = (OsuPerformanceAttributes)calculator.Calculate(PerfectScoreInfo.Create(score)!, attributes);
                difficultyCache.Difficulty = new StarDifficulty(attributes, perfect);
                expectedAim = $"{Math.Round(actual.Aim, MidpointRounding.AwayFromZero)}";

                chart = showBreakdown(score);
            });
            AddUntilStep("chart loaded", () => chart.ChildrenOfType<PerformanceBar.Segment>().Any());
            AddAssert("zero effective misses compare to SS", () => chart.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString().Contains(" SS [")));
            AddAssert("aim pp shown", () => chart.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == "Aim").Label.Text.ToString(), () => Is.EqualTo(expectedAim));
            AddAssert("zero maximum omitted", () => chart.ChildrenOfType<PerformanceBar.Segment>().All(s => s.Name != "Flashlight Bonus"));
        }

        [Test]
        public void TestBreakdownAfterMiss()
        {
            PerformanceBreakdownChart chart = null!;
            string expectedFC = null!;
            double effectiveMissCount = 0;
            double expectedWidth = 0;
            string expectedAim = null!;
            AddStep("load score with misses", () =>
            {
                var score = TestResources.CreateTestScoreInfo();
                score.Mods = Array.Empty<Mod>();
                score.Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 970, [HitResult.Ok] = 27, [HitResult.Miss] = 3 };
                score.MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = 1000 };
                score.Accuracy = 0.979;
                score.MaxCombo = 430;
                score.PP = 289;
                var difficulty = new OsuDifficultyAttributes
                {
                    MaxCombo = 1000,
                    HitCircleCount = 1000,
                    AimDifficulty = 3.8,
                    AimDifficultStrainCount = 90,
                    SpeedDifficulty = 3.2,
                    SpeedDifficultStrainCount = 70,
                    SpeedNoteCount = 500,
                    SliderFactor = 1
                };
                var calculator = ModSpecificCalculation.CreatePerformanceCalculator(new OsuRuleset())!;
                var actual = (OsuPerformanceAttributes)calculator.Calculate(score, difficulty);
                var fullCombo = (OsuPerformanceAttributes)calculator.Calculate(FullComboScoreInfo.Create(score)!, difficulty);
                effectiveMissCount = actual.EffectiveMissCount;
                expectedAim = $"Aim  {Math.Round(actual.Aim, MidpointRounding.AwayFromZero)}pp / {Math.Round(fullCombo.Aim, MidpointRounding.AwayFromZero)} FC";
                double fc = fullCombo.Total;
                expectedWidth = 516 * 289 / fc;
                expectedFC = $"/ {Math.Round(fc, MidpointRounding.AwayFromZero)} FC [{289 / fc:0%}]";
                difficultyCache.Difficulty = new StarDifficulty(difficulty, new OsuPerformanceAttributes { Total = 123 });
                chart = showBreakdown(score);
            });
            AddUntilStep("chart loaded", () => chart.ChildrenOfType<PerformanceBar.Segment>().Any());
            AddAssert("exactly at threshold", () => effectiveMissCount, () => Is.EqualTo(3));
            AddAssert("aim tooltip uses FC denominator", () => chart.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == "Aim").Description.ToString(),
                () => Is.EqualTo(expectedAim));
            AddAssert("fill matches saved pp", () => chart.ChildrenOfType<PerformanceBar.Segment>().Sum(s => s.Width), () => Is.EqualTo(expectedWidth).Within(0.1));
            AddAssert("saved and FC pp", () => chart.ChildrenOfType<SpriteText>().Select(t => t.Text.ToString()), () => Is.SupersetOf(new[] { "289", expectedFC }));
            AddAssert("no separate if FC line", () => chart.ChildrenOfType<SpriteText>().All(t => !t.Text.ToString().Contains("if FC")));
        }

        [TestCase(367, true, "SS")]
        [TestCase(366, true, "FC")]
        [TestCase(366, false, "SS")]
        public void TestBreakdownSliderBreak(int combo, bool complete, string expectedTarget)
        {
            PerformanceBreakdownChart chart = null!;
            double effectiveMissCount = 0;
            AddStep("load zero miss score with reduced combo", () =>
            {
                var score = TestResources.CreateTestScoreInfo();
                score.Mods = Array.Empty<Mod>();
                score.Statistics = new Dictionary<HitResult, int>
                {
                    [HitResult.Great] = 990,
                    [HitResult.Ok] = 10,
                    [HitResult.LargeTickHit] = 96,
                    [HitResult.LargeTickMiss] = 4,
                    [HitResult.SliderTailHit] = 100
                };
                score.MaximumStatistics = new Dictionary<HitResult, int>
                {
                    [HitResult.Great] = complete ? 1000 : 1100,
                    [HitResult.LargeTickHit] = 100,
                    [HitResult.SliderTailHit] = 100
                };
                score.Accuracy = 0.993;
                score.MaxCombo = combo;
                var attributes = new OsuDifficultyAttributes
                {
                    MaxCombo = 1100,
                    HitCircleCount = 900,
                    SliderCount = 100,
                    AimDifficulty = 4,
                    AimDifficultStrainCount = 90,
                    SliderFactor = 1
                };
                var calculator = ModSpecificCalculation.CreatePerformanceCalculator(new OsuRuleset())!;
                effectiveMissCount = ((OsuPerformanceAttributes)calculator.Calculate(score, attributes)).EffectiveMissCount;
                difficultyCache.Difficulty = new StarDifficulty(attributes, new OsuPerformanceAttributes { Total = 467, Aim = 222 });
                chart = showBreakdown(score);
            });
            // Both values round to 3, but the calculator returns 2.997... and 3.005... respectively.
            AddAssert("fractional effective misses", () => effectiveMissCount, () => Is.EqualTo(1100.0 / combo).Within(0.00001));
            AddUntilStep("chart loaded", () => chart.ChildrenOfType<PerformanceBar.Segment>().Any());
            AddAssert("correct comparison target", () => chart.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString().Contains($" {expectedTarget} [")));
        }

        [Test]
        public void TestSegmentedBar()
        {
            PerformanceBar bar = null!;
            AddStep("show four components", () => bar = showSegmentedBar(384, false));
            AddUntilStep("segments laid out", () => bar.ChildrenOfType<PerformanceBar.Segment>().Count(s => s.Width > 0) == 4);
            AddAssert("actual total sets fill length", () => bar.ChildrenOfType<PerformanceBar.Segment>().Sum(s => s.Width), () => Is.EqualTo(340 * 289.0 / 467).Within(0.1));
            AddAssert("small labels fit", () => bar.ChildrenOfType<PerformanceBar.Segment>().All(s => s.Width >= s.MinimumWidth));
            AddAssert("SS and ratio shown", () => bar.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == "/ 467 SS [62%]"));
            AddStep("expand chart", () => Child.Width = 650);
            AddUntilStep("wide layout applied", () => bar.DrawWidth, () => Is.EqualTo(606));
            AddAssert("track fills available width", () => bar.ChildrenOfType<PerformanceBar.Track>().Single().DrawWidth, () => Is.EqualTo(bar.DrawWidth));
            AddAssert("headline stays above bar", () => bar.ChildrenOfType<SpriteText>().Single(t => t.Text.ToString() == "289").ScreenSpaceDrawQuad.AABBFloat.Bottom
                                                       <= bar.ChildrenOfType<PerformanceBar.Track>().Single().ScreenSpaceDrawQuad.AABBFloat.Top);
            AddAssert("no FC estimate", () => bar.ChildrenOfType<SpriteText>().All(t => !t.Text.ToString().Contains("if FC")));
            AddAssert("wide fill preserves ratio", () => bar.ChildrenOfType<PerformanceBar.Segment>().Sum(s => s.Width), () => Is.EqualTo(606 * 289.0 / 467).Within(0.1));
            AddAssert("small accuracy uses only its label minimum", () =>
            {
                var accuracy = bar.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == "Accuracy");
                return Math.Abs(accuracy.Width - accuracy.MinimumWidth) < 0.1;
            });
            AddStep("hover aim", () => InputManager.MoveMouseTo(bar.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == "Aim")));
            AddUntilStep("aim tooltip visible", () => tooltipText(), () => Is.EqualTo("Aim149pp/222SS"));
            AddStep("hover unfilled track", () =>
            {
                var track = bar.ChildrenOfType<PerformanceBar.Track>().Single();
                InputManager.MoveMouseTo(track.ToScreenSpace(new osuTK.Vector2(track.DrawWidth - 15, track.DrawHeight / 2)));
            });
            AddUntilStep("tooltip lists all components", () => tooltipText(), () => Is.EqualTo("Aim149pp/222SSSpeed82pp/126SSAccuracy4pp/85SSReading48pp/60SS"));
            AddStep("shrink chart", () =>
            {
                InputManager.MoveMouseTo(osuTK.Vector2.Zero);
                Child.Width = 210;
            });
            AddUntilStep("narrow labels use tooltip", () => bar.ChildrenOfType<PerformanceBar.Segment>().All(s => !s.Label.IsPresent && s.TooltipText.ToString().Contains("Aim  149pp")));
            AddAssert("narrow fill preserves ratio", () => bar.ChildrenOfType<PerformanceBar.Segment>().Sum(s => s.Width), () => Is.EqualTo(166 * 289.0 / 467).Within(0.1));
            AddAssert("title clears the score", () => this.ChildrenOfType<SpriteText>().Single(t => t.Text.ToString() == "Performance Breakdown").ScreenSpaceDrawQuad.AABBFloat.Bottom
                                                     <= bar.ChildrenOfType<SpriteText>().Single(t => t.Parent is FillFlowContainer && t.Text.ToString() == "289").ScreenSpaceDrawQuad.AABBFloat.Top);

            string tooltipText() => string.Concat(this.ChildrenOfType<OsuTooltipContainer.OsuTooltip>()
                                                      .Where(t => t.State.Value == Visibility.Visible)
                                                      .SelectMany(t => t.ChildrenOfType<SpriteText>())
                                                      .Select(t => t.Text.ToString().Trim()));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestComponentTargets(bool comparingToFC)
        {
            PerformanceBar bar = null!;
            AddStep("show same score with selected target", () =>
            {
                var performance = new OsuPerformanceAttributes { Total = 150, Aim = 100, Speed = 50 };
                var target = comparingToFC
                    ? new OsuPerformanceAttributes { Total = 200, Aim = 125, Speed = 125 }
                    : new OsuPerformanceAttributes { Total = 300, Aim = 200, Speed = 100 };
                bar = showBar(650, performance, target, comparingToFC);
            });
            AddUntilStep("components ready", () => bar.ChildrenOfType<PerformanceBar.Segment>().Count(s => s.Width > 0) == 2);
            AddAssert("target sets fill length", () => segment("Aim").Width + segment("Speed").Width, () => Is.EqualTo(606 * (comparingToFC ? 0.75 : 0.5)).Within(0.1));
            AddAssert("component shares use achieved PP", () => segment("Aim").Width / segment("Speed").Width, () => Is.EqualTo(2).Within(0.001));
            AddAssert("tooltip uses matching target", () => segment("Aim").TooltipText.ToString(), () => Is.EqualTo(comparingToFC ? "Aim  100pp / 125 FC" : "Aim  100pp / 200 SS"));

            PerformanceBar.Segment segment(string name) => bar.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == name);
        }

        [Test]
        public void TestLabelledBreakdown()
        {
            PerformanceBar bar = null!;
            AddStep("show bar", () => bar = showSegmentedBar(465, false));
            AddUntilStep("ready", () => segments().All(s => s.Width > 0) && segments().Length == 4);
            AddStep("switch style", toggle);
            AddStep("hide cursor", () => InputManager.MoveMouseTo(osuTK.Vector2.Zero));
            AddUntilStep("labels fit", () => segments().All(s => s.Caption.IsPresent && s.Caption.Width > 0 && s.Width >= s.MinimumWidth - 0.01f));
            AddStep("restore original", toggle);
            AddUntilStep("original fill restored", () => segments().Sum(s => s.Width), () => Is.EqualTo(421 * 289.0 / 467).Within(0.1));
            AddAssert("original numbers visible", () => segments().All(s => s.Label.IsPresent && !s.Caption.IsPresent));

            PerformanceBar.Segment[] segments() => bar.ChildrenOfType<PerformanceBar.Segment>().ToArray();

            void toggle()
            {
                InputManager.MoveMouseTo(bar.ChildrenOfType<SpriteText>().Single(t => t.Text.ToString() == "289"));
                InputManager.Click(MouseButton.Left);
            }
        }

        [Test]
        public void TestToggleFullWidth()
        {
            PerformanceBar bar = null!;
            AddStep("show performance bar", () => bar = showSegmentedBar(650, true));
            AddUntilStep("starts proportional", () => filledWidth(), () => Is.EqualTo(606 * 289.0 / 467).Within(0.1));
            AddStep("expand from empty track", () =>
            {
                var track = bar.ChildrenOfType<PerformanceBar.Track>().Single();
                InputManager.MoveMouseTo(track.ToScreenSpace(new osuTK.Vector2(track.DrawWidth - 15, track.DrawHeight / 2)));
                doubleClick();
            });
            AddUntilStep("components fill track", () => filledWidth(), () => Is.EqualTo(606).Within(0.1));
            AddStep("move off expanded bar", () => InputManager.MoveMouseTo(osuTK.Vector2.Zero));
            AddAssert("headline unchanged", () => bar.ChildrenOfType<SpriteText>().Select(t => t.Text.ToString()), () => Is.SupersetOf(new[] { "289", "/ 467 SS [62%]" }));
            AddStep("narrow expanded bar", () => Child.Width = 384);
            AddUntilStep("stays expanded", () => filledWidth(), () => Is.EqualTo(340).Within(0.1));
            AddStep("restore from segment", () =>
            {
                InputManager.MoveMouseTo(bar.ChildrenOfType<PerformanceBar.Segment>().Single(s => s.Name == "Aim"));
                doubleClick();
            });
            AddUntilStep("restores actual ratio", () => filledWidth(), () => Is.EqualTo(340 * 289.0 / 467).Within(0.1));

            float filledWidth() => bar.ChildrenOfType<PerformanceBar.Segment>().Sum(s => s.Width);

            void doubleClick()
            {
                InputManager.Click(MouseButton.Left);
                InputManager.Click(MouseButton.Left);
            }
        }

        [Test]
        public void TestComponentColours()
        {
            var colours = new OsuColour();
            Dictionary<string, ColourInfo> original = null!;

            AddStep("show without flashlight", () => showSegmentedBar(650, false));
            AddUntilStep("four components", () => segments().Count() == 4);
            AddStep("remember colours", () => original = segments().ToDictionary(s => s.Name, s => s.Background.Colour));
            AddAssert("accuracy uses red", () => original["Accuracy"], () => Is.EqualTo(ColourInfo.GradientHorizontal(colours.Red0, colours.Red1)));
            AddStep("show with flashlight", () => showSegmentedBar(650, true));
            AddUntilStep("five components", () => segments().Count() == 5);
            AddAssert("all gradients distinct", () => segments().Select(s => s.Background.Colour).Distinct().Count(), () => Is.EqualTo(5));
            AddAssert("flashlight uses grey", () => segments().Single(s => s.Name == "Flashlight Bonus").Background.Colour,
                () => Is.EqualTo(ColourInfo.GradientHorizontal(Colour4.FromHex("#DFDFDF"), Colour4.FromHex("#AAAAAA"))));
            AddAssert("existing colours unchanged", () => original.All(pair => segments().Single(s => s.Name == pair.Key).Background.Colour.Equals(pair.Value)));

            AddStep("show taiko", () => showBar(650,
                new TaikoPerformanceAttributes { Total = 289, Difficulty = 210, Accuracy = 73 },
                new TaikoPerformanceAttributes { Total = 467, Difficulty = 310, Accuracy = 132 }));
            AddUntilStep("two components", () => segments().Count() == 2);
            AddAssert("difficulty matches speed", () => segments().Single(s => s.Name == "Difficulty").Background.Colour, () => Is.EqualTo(original["Speed"]));
            AddAssert("accuracy stays red", () => segments().Single(s => s.Name == "Accuracy").Background.Colour, () => Is.EqualTo(original["Accuracy"]));

            IEnumerable<PerformanceBar.Segment> segments() => Child.ChildrenOfType<PerformanceBar.Segment>();
        }

        private PerformanceBar showSegmentedBar(float width, bool flashlight)
        {
            var performance = new OsuPerformanceAttributes { Total = 289, Aim = 149, Speed = 82, Accuracy = 4, Flashlight = flashlight ? 21 : 0, Reading = 48 };
            var perfect = new OsuPerformanceAttributes { Total = 467, Aim = 222, Speed = 126, Accuracy = 85, Flashlight = flashlight ? 36 : 0, Reading = 60 };
            return showBar(width, performance, perfect);
        }

        private PerformanceBar showBar(float width, PerformanceAttributes performance, PerformanceAttributes target, bool comparingToFC = false)
        {
            var bar = new PerformanceBar(performance, target, null, comparingToFC);
            Child = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Width = width,
                AutoSizeAxes = Axes.Y,
                Child = new StatisticItemContainer(new StatisticItem("Performance Breakdown", () => bar))
            };
            return bar;
        }

        [Test]
        public void TestManiaBreakdown()
        {
            PerformanceBreakdownChart chart = null!;
            AddStep("load mania breakdown", () =>
            {
                var score = TestResources.CreateTestScoreInfo(new ManiaRuleset().RulesetInfo);
                score.Mods = Array.Empty<Mod>();
                score.Statistics = new Dictionary<HitResult, int> { [HitResult.Miss] = 1000 };
                score.Accuracy = 0;
                score.MaxCombo = 0;
                difficultyCache.Difficulty = new StarDifficulty(
                    new ManiaDifficultyAttributes { StarRating = 6, TotalNotes = 1000, Variety = 3.25, AccScalar = 1 },
                    new ManiaPerformanceAttributes { Difficulty = 300, VarietyMultiplier = 1, AccMultiplier = 1, LengthMultiplier = 1.043, Total = 312.9 });
                chart = showBreakdown(score);
            });
            AddUntilStep("chart loaded", () => chart.ChildrenOfType<PerformanceBar.Segment>().Any());
            AddAssert("no effective miss metric compares to SS", () => chart.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString().Contains(" SS [")));
            AddAssert("only difficulty and accuracy in tooltip", () => chart.ChildrenOfType<PerformanceBar.Track>().Single().TooltipText.ToString(),
                () => Is.EqualTo("Difficulty  0pp / 300 SS\nAccuracy Multiplier  1×"));
        }

        private PerformanceBreakdownChart showBreakdown(ScoreInfo score)
        {
            var chart = new PerformanceBreakdownChart(score)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y
            };
            Child = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Width = 560,
                AutoSizeAxes = Axes.Y,
                Child = new StatisticItemContainer(new StatisticItem("Performance Breakdown", () => chart))
            };
            return chart;
        }

        [Test]
        public void TestUnavailableDifficulty()
        {
            PerformanceStatistic statistic = null!;
            AddStep("load without local attributes", () =>
            {
                difficultyCache.Difficulty = null;
                var score = TestResources.CreateTestScoreInfo();
                score.PP = 42;
                Child = statistic = new PerformanceStatistic(score) { UseV2Style = true };
            });
            AddUntilStep("loaded", () => statistic.IsLoaded);
            AddStep("show values", () => statistic.Appear());
            AddUntilStep("server PP displayed", () => statistic.ChildrenOfType<StatisticCounter>().Single().DisplayedCount, () => Is.EqualTo(42));
            AddAssert("no fabricated FC estimate", () => statistic.ChildrenOfType<Container>().Single(t => t.Name == "If FC performance").ChildrenOfType<SpriteText>().Single().Text.ToString(), () => Is.Empty);
        }

        private partial class TestDifficultyCache : BeatmapDifficultyCache
        {
            public StarDifficulty? Difficulty { get; set; }

            public override Task<StarDifficulty?> GetDifficultyAsync(IBeatmapInfo beatmapInfo, IRulesetInfo? rulesetInfo = null, IEnumerable<Mod>? mods = null,
                                                                     CancellationToken cancellationToken = default, int computationDelay = 0)
                => Task.FromResult(Difficulty);
        }
    }
}
