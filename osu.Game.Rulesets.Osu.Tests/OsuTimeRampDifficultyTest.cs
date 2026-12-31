// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Tests.Beatmaps;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuTimeRampDifficultyTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Osu.Tests";

        [TestCase(false)]
        [TestCase(true)]
        public void TestConstantRampMatchesRateAdjust(bool relax)
        {
            var beatmap = GetBeatmap("diffcalc-test");
            Mod[] extra = relax ? new Mod[] { new OsuModRelax() } : Array.Empty<Mod>();

            double ramp = calculate(beatmap, extra.Append(new TestRamp(1.5, 1.5)).ToArray());
            double rate = calculate(beatmap, extra.Append(new OsuModDoubleTime()).ToArray());

            Assert.That(ramp, Is.EqualTo(rate).Within(CHECK_PRECISION));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestRampLiesBetweenItsRates(bool relax)
        {
            var beatmap = GetBeatmap("diffcalc-test");
            Mod[] extra = relax ? new Mod[] { new OsuModRelax() } : Array.Empty<Mod>();

            double slow = calculate(beatmap, extra.Append(new TestRamp(1, 1)).ToArray());
            double fast = calculate(beatmap, extra.Append(new TestRamp(1.5, 1.5)).ToArray());
            double up = calculate(beatmap, extra.Append(new ModWindUp { InitialRate = { Value = 1 }, FinalRate = { Value = 1.5 } }).ToArray());
            double down = calculate(beatmap, extra.Append(new ModWindDown { InitialRate = { Value = 1.5 }, FinalRate = { Value = 1 } }).ToArray());

            Assert.That(up, Is.InRange(slow, fast));
            Assert.That(down, Is.InRange(slow, fast));
            Assert.That(up, Is.LessThan(fast - 0.1));
            Assert.That(down, Is.LessThan(fast - 0.1));
        }

        [Test]
        public void TestWindDownDisplayUsesElapsedTime()
        {
            var ramp = new ModWindDown { InitialRate = { Value = 2 }, FinalRate = { Value = 0.5 } };
            Mod[] mods = [ramp];
            var ruleset = new OsuRuleset();
            var info = new BeatmapInfo { Difficulty = new BeatmapDifficulty { ApproachRate = 9, OverallDifficulty = 8 } };
            var display = ruleset.GetAdjustedDisplayDifficulty(info, mods);

            Assert.That(18199 / ModUtils.CalculateRateWithMods(mods), Is.EqualTo(21714).Within(5));
            Assert.That(display.ApproachRate, Is.LessThan(9));
            Assert.That(display.OverallDifficulty, Is.LessThan(8));

            ramp.FinalRate.Value = 1.5;
            Assert.That(ModUtils.CalculateRateWithMods(mods), Is.EqualTo(ramp.EffectiveRate).Within(1e-9));
            Assert.That(ruleset.GetAdjustedDisplayDifficulty(info, mods).OverallDifficulty, Is.GreaterThan(8));
        }

        [Test]
        public void TestPlayTimeIntegratesRate()
        {
            var beatmap = GetBeatmap("diffcalc-test").GetPlayableBeatmap(new OsuRuleset().RulesetInfo);
            var ramp = new ModWindDown { InitialRate = { Value = 2 }, FinalRate = { Value = 0.5 } };
            ramp.ApplyToBeatmap(beatmap);

            double first = beatmap.HitObjects.First().StartTime;
            double last = beatmap.GetLastObjectTime();

            // Midpoint sum of 1 / rate, with the rate unrounded.
            double expected = first / 2;
            const int steps = 100000;
            double step = (last - first) / steps;

            for (int i = 0; i < steps; i++)
            {
                double amount = Math.Clamp((i + 0.5) * step / (ModTimeRamp.FINAL_RATE_PROGRESS * (last - first)), 0, 1);
                expected += step / (2 + (0.5 - 2) * amount);
            }

            Assert.That(ramp.ToPlayTime(first), Is.EqualTo(first / 2).Within(1e-9));
            Assert.That(ramp.ToPlayTime(last), Is.EqualTo(expected).Within(1e-3));
            Assert.That(ramp.EffectiveRate, Is.EqualTo((last - first) / (ramp.ToPlayTime(last) - ramp.ToPlayTime(first))).Within(1e-9));
            Assert.That(ModUtils.CalculateEffectiveRateWithMods(new Mod[] { ramp }), Is.EqualTo(ramp.EffectiveRate));
        }

        private double calculate(IWorkingBeatmap beatmap, Mod[] mods)
            => (mods.Any(m => m is OsuModRelax) ? new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap) : new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap))
               .Calculate(mods).StarRating;

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        // A ramp whose rates may be equal, which Wind Up and Wind Down don't allow.
        private class TestRamp : ModTimeRamp
        {
            public override string Name => "Test ramp";
            public override string Acronym => "ZR";
            public override LocalisableString Description => string.Empty;
            public override BindableNumber<double> InitialRate { get; } = new BindableDouble { MinValue = 0.5, MaxValue = 2, Precision = 0.01 };
            public override BindableNumber<double> FinalRate { get; } = new BindableDouble { MinValue = 0.5, MaxValue = 2, Precision = 0.01 };
            public override BindableBool AdjustPitch { get; } = new BindableBool();

            public TestRamp()
            {
            }

            public TestRamp(double initial, double final)
            {
                InitialRate.Value = initial;
                FinalRate.Value = final;
            }
        }
    }
}
