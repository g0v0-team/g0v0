// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Scoring;
using osu.Game.Rulesets.Osu.Statistics;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class PerformanceTimelineTest
    {
        [TestCase(false)]
        [TestCase(true)]
        public void TestAgainstFullCalculation(bool scoreV2)
        {
            var ruleset = new OsuRuleset();
            Mod[] mods = scoreV2 ? [new OsuModScoreV2()] : [new OsuModHardRock()];
            var raw = new Beatmap();
            for (int i = 0; i < 40; i++)
                raw.HitObjects.Add(new HitCircle { StartTime = i * 150, Position = new Vector2(100 + 220 * (i % 2), 140) });

            raw.HitObjects.Add(new Slider
            {
                StartTime = 6000,
                Position = new Vector2(80, 180),
                Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(180, 0) })
            });

            var beatmap = new FlatWorkingBeatmap(raw).GetPlayableBeatmap(ruleset.RulesetInfo, mods);
            var working = new GameplayWorkingBeatmap(beatmap);
            var difficulty = ModSpecificCalculation.CreateDifficultyCalculator(ruleset, working).CalculateTimed(mods);
            var calculator = ModSpecificCalculation.CreatePerformanceCalculator(ruleset)!;
            using var processor = new OsuScoreProcessor();
            processor.Mods.Value = mods;
            processor.ApplyBeatmap(beatmap);
            var score = new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo) { Mods = mods };

            foreach (var parent in beatmap.HitObjects)
            {
                foreach (var obj in parent.NestedHitObjects.Append(parent))
                {
                    var result = obj switch
                    {
                        HitCircle { StartTime: 1500 } => HitResult.Miss,
                        HitCircle { StartTime: 3000 } => HitResult.Ok,
                        SliderTick => HitResult.LargeTickMiss,
                        SliderTailCircle when scoreV2 => HitResult.SmallTickMiss,
                        _ => obj.Judgement.MaxResult
                    };
                    processor.ApplyResult(new JudgementResult(obj, obj.Judgement) { Type = result });
                }
            }

            processor.PopulateScore(score);
            var points = PerformanceTimeline.Calculate(score, beatmap, difficulty, CancellationToken.None);
            Assert.That(points[9].PP, Is.GreaterThan(0));
            Assert.That(points[10].Time, Is.EqualTo(1500));
            Assert.That(points[10].Combo, Is.Zero);
            Assert.That(points[10].PP, Is.LessThan(points[9].PP));
            Assert.That(points[20].Combo, Is.EqualTo(10));
            Assert.That(points.Count(p => p.IsSliderBreak), Is.EqualTo(1));
            Assert.That(points.Single(p => p.IsSliderBreak).Combo, Is.Zero);
            Assert.That(points[^1].Combo, Is.EqualTo(score.Combo));
            Assert.That(points[^1].PP, Is.EqualTo(calculator.Calculate(score, working).Total).Within(1e-6));
        }

        [Test]
        public void TestTimelineNeedsMapAndTimedEvents()
        {
            var ruleset = new OsuRuleset();
            var beatmap = new Beatmap();
            var score = new ScoreInfo(beatmap.BeatmapInfo, ruleset.RulesetInfo);
            var first = new HitCircle();
            var second = new HitCircle { StartTime = 150 };
            beatmap.HitObjects.AddRange([first, second]);
            Assert.That(ruleset.CreateStatisticsForScore(score, beatmap)[0].FullWidth, Is.True);
            score.HitEvents.Add(new HitEvent(3, 1, HitResult.Great, first, null, null));
            score.HitEvents.Add(new HitEvent(8, 1, HitResult.Great, first, null, null));
            Assert.That(ruleset.CreateStatisticsForScore(score, beatmap)[0].FullWidth, Is.True);
            score.HitEvents.Add(new HitEvent(-10, 1, HitResult.Great, second, first, null));
            Assert.That(ruleset.CreateStatisticsForScore(score, new Beatmap())[0].FullWidth, Is.True);

            var items = ruleset.CreateStatisticsForScore(score, beatmap);
            Assert.That(items[0].FullWidth || items[1].FullWidth, Is.False);
            Assert.That(items[0].Name.ToString(), Is.EqualTo("Performance Timeline"));
            Assert.That(items[1].Name.ToString(), Is.EqualTo("Performance Breakdown"));
            Assert.That(items[0].RequiresHitEvents, Is.True);
            Assert.That(PerformanceTimeline.Calculate(score, beatmap, [], CancellationToken.None), Is.Empty);
        }
    }
}
