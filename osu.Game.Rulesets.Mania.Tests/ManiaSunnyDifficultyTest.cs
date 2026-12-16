// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Mania.Tests
{
    [TestFixture]
    public class ManiaSunnyDifficultyTest
    {
        [Test]
        public void TestMovingBeatmapInTimeChangesNothing()
        {
            double baseline = starRating(pattern(0));

            foreach (double offset in new[] { -3000, 37.0, 250, 401, 999, 5000 })
                Assert.That(starRating(pattern(offset)), Is.EqualTo(baseline).Within(1e-9), $"offset {offset}");
        }

        [Test]
        public void TestFirstNoteCounts()
        {
            var notes = pattern(1000);
            var withoutFirst = notes.Skip(1).ToList();

            var attributes = calculate(notes);
            Assert.That(attributes.TotalNotes, Is.EqualTo(notes.Count));
            Assert.That(attributes.StarRating, Is.Not.EqualTo(calculate(withoutFirst).StarRating));
        }

        [Test]
        public void TestDegenerateBeatmapsAreFinite()
        {
            var cases = new List<List<ManiaHitObject>>
            {
                new List<ManiaHitObject> { new Note { StartTime = 500, Column = 0 } },
                Enumerable.Range(0, 4).Select(c => (ManiaHitObject)new Note { StartTime = 500, Column = c }).ToList(),
                new List<ManiaHitObject> { new HoldNote { StartTime = 500, Duration = 2000, Column = 1 } },
            };

            foreach (var notes in cases)
            {
                var attributes = calculate(notes);
                Assert.That(double.IsFinite(attributes.StarRating), Is.True);
                Assert.That(double.IsFinite(attributes.AccScalar), Is.True);
                Assert.That(double.IsFinite(attributes.Variety), Is.True);
            }
        }

        [Test]
        public void TestLowerOverallDifficultyRatesLower()
        {
            var notes = pattern(1000);
            Assert.That(calculate(notes, od: 0).StarRating, Is.LessThan(calculate(notes, od: 8).StarRating));
        }

        [Test]
        public void TestExtendedOverallDifficultyRatedAtNormalLimit()
        {
            var notes = pattern(1000);

            var extended = new ManiaModDifficultyAdjust { ExtendedLimits = { Value = true } };
            extended.OverallDifficulty.Value = 13;
            var normal = new ManiaModDifficultyAdjust();
            normal.OverallDifficulty.Value = 10;

            Assert.That(calculate(notes, mods: extended).StarRating, Is.EqualTo(calculate(notes, mods: normal).StarRating));
        }

        [Test]
        public void TestWindUpIsRatedBetweenItsRates()
        {
            var notes = pattern(1000);

            double start = calculate(notes, mods: new ManiaModDoubleTime { SpeedChange = { Value = 1.0 } }).StarRating;
            double end = calculate(notes, mods: new ManiaModDoubleTime { SpeedChange = { Value = 1.5 } }).StarRating;
            double ramp = calculate(notes, mods: new ModWindUp { InitialRate = { Value = 1.0 }, FinalRate = { Value = 1.5 } }).StarRating;

            Assert.That(ramp, Is.GreaterThan(start * 1.05));
            Assert.That(ramp, Is.LessThan(end));
        }

        [TestCase(1.5)]
        [TestCase(0.75)]
        public void TestRateMatchesTheSameNotesPlayedAtThatSpeed(double rate)
        {
            // Hit windows stay the same in real time at any rate, so playing a map faster is the same as playing faster notes.
            var notes = pattern(1000);
            var stretched = notes.Select(n => n is HoldNote hold
                ? (ManiaHitObject)new HoldNote { StartTime = hold.StartTime * rate, Duration = hold.Duration * rate, Column = hold.Column }
                : new Note { StartTime = n.StartTime * rate, Column = n.Column }).ToList();

            Mod mod = rate > 1
                ? new ManiaModDoubleTime { SpeedChange = { Value = rate } }
                : new ManiaModHalfTime { SpeedChange = { Value = rate } };

            Assert.That(calculate(stretched, mods: mod).StarRating, Is.EqualTo(calculate(notes).StarRating).Within(0.5).Percent);
        }

        [Test]
        public void TestNoReleaseRatesHoldNotesLower()
        {
            var notes = pattern(1000);
            Assert.That(calculate(notes, mods: new ManiaModNoRelease()).StarRating, Is.LessThan(calculate(notes).StarRating));

            var taps = notes.Select(n => (ManiaHitObject)new Note { StartTime = n.StartTime, Column = n.Column }).ToList();
            Assert.That(calculate(taps, mods: new ManiaModNoRelease()).StarRating, Is.EqualTo(calculate(taps).StarRating));
        }

        /// <summary>
        /// About a minute of a varied four key pattern, with some hold notes, starting at <paramref name="start"/>.
        /// </summary>
        private static List<ManiaHitObject> pattern(double start)
        {
            var random = new Random(3);
            var notes = new List<ManiaHitObject>();
            double time = start;

            for (int i = 0; i < 400; i++)
            {
                int column = random.Next(0, 4);

                if (i % 17 == 0)
                    notes.Add(new HoldNote { StartTime = time, Duration = 300, Column = column });
                else
                    notes.Add(new Note { StartTime = time, Column = column });

                if (i % 5 == 0)
                    notes.Add(new Note { StartTime = time, Column = (column + 2) % 4 });

                time += random.Next(0, 3) == 0 ? 75 : 150;
            }

            return notes;
        }

        private static double starRating(List<ManiaHitObject> notes) => calculate(notes).StarRating;

        private static ManiaDifficultyAttributes calculate(List<ManiaHitObject> notes, double od = 8, params Mod[] mods)
        {
            var beatmap = new ManiaBeatmap(new StageDefinition(4))
            {
                HitObjects = notes.Select(clone).ToList(),
                BeatmapInfo =
                {
                    Ruleset = new ManiaRuleset().RulesetInfo,
                    Difficulty = new BeatmapDifficulty { OverallDifficulty = (float)od },
                },
            };

            var working = new TestWorkingBeatmap(beatmap);
            return (ManiaDifficultyAttributes)new ManiaDifficultyCalculator(new ManiaRuleset().RulesetInfo, working).Calculate(mods);
        }

        private static ManiaHitObject clone(ManiaHitObject hitObject) => hitObject switch
        {
            HoldNote hold => new HoldNote { StartTime = hold.StartTime, Duration = hold.Duration, Column = hold.Column },
            _ => new Note { StartTime = hitObject.StartTime, Column = hitObject.Column },
        };
    }
}
