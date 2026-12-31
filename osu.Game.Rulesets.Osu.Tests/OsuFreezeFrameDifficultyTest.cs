// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Tests.Beatmaps;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class OsuFreezeFrameDifficultyTest : DifficultyCalculatorTest
    {
        protected override string ResourceAssembly => "osu.Game.Rulesets.Osu.Tests";

        [TestCase(false)]
        [TestCase(true)]
        public void TestFreezeFrameOnlyChangesReading(bool relax)
        {
            var beatmap = GetBeatmap("diffcalc-test");
            Mod[] mods = relax ? new Mod[] { new OsuModRelax(), new OsuModFlashlight() } : new Mod[] { new OsuModFlashlight() };

            var plain = calculate(beatmap, mods);
            var frozen = calculate(beatmap, mods.Append(new OsuModFreezeFrame()).ToArray());

            Assert.That(frozen.AimDifficulty, Is.EqualTo(plain.AimDifficulty));
            Assert.That(frozen.SpeedDifficulty, Is.EqualTo(plain.SpeedDifficulty));
            Assert.That(frozen.FlashlightDifficulty, Is.EqualTo(plain.FlashlightDifficulty));
            Assert.That(frozen.ReadingDifficulty, Is.Not.EqualTo(plain.ReadingDifficulty));
        }

        [Test]
        public void TestApproachKeepsTheBeatmapApproachRate()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var plain = new ObjectCapture(beatmap);
            var frozen = new ObjectCapture(beatmap);
            plain.Calculate(Array.Empty<Mod>());
            frozen.Calculate(new Mod[] { new OsuModFreezeFrame() });

            Assert.That(frozen.Objects.Select(o => o.ApproachPreempt), Is.EqualTo(plain.Objects.Select(o => o.Preempt)));
            Assert.That(frozen.Objects.Any(o => o.FreezeFrameExtension > 0));
            Assert.That(frozen.Objects.Zip(plain.Objects).All(p => p.First.Preempt >= p.Second.Preempt));
        }

        [Test]
        public void TestThinningPreservesFreezeFrameApproach()
        {
            var beatmap = GetBeatmap("diffcalc-test");
            var plain = calculate(beatmap, [new OsuModFlashlight()]);
            var frozen = calculate(beatmap, [new OsuModFlashlight(), new OsuModFreezeFrame()]);
            var a = plain.ThinnedDifficulty!;
            var b = frozen.ThinnedDifficulty!;
            Assert.That(b.Length, Is.EqualTo(a.Length));
            for (int i = 0; i < a.Length; i++)
            {
                Assert.That(b[i].AimDifficulty, Is.EqualTo(a[i].AimDifficulty).Within(1e-10));
                Assert.That(b[i].SpeedDifficulty, Is.EqualTo(a[i].SpeedDifficulty).Within(1e-10));
                Assert.That(b[i].FlashlightDifficulty, Is.EqualTo(a[i].FlashlightDifficulty).Within(1e-10));
            }
        }

        private static OsuDifficultyAttributes calculate(IWorkingBeatmap beatmap, Mod[] mods)
            => (OsuDifficultyAttributes)(mods.Any(m => m is OsuModRelax)
                ? new OsuModSpecificDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap)
                : new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap)).Calculate(mods);

        protected override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap) => new OsuDifficultyCalculator(new OsuRuleset().RulesetInfo, beatmap);

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        private class ObjectCapture : OsuDifficultyCalculator
        {
            public Difficulty.Preprocessing.OsuDifficultyHitObject[] Objects = Array.Empty<Difficulty.Preprocessing.OsuDifficultyHitObject>();

            public ObjectCapture(IWorkingBeatmap beatmap)
                : base(new OsuRuleset().RulesetInfo, beatmap)
            {
            }

            protected override System.Collections.Generic.IEnumerable<Rulesets.Difficulty.Preprocessing.DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
            {
                var objects = base.CreateDifficultyHitObjects(beatmap, mods).ToList();
                Objects = objects.Cast<Difficulty.Preprocessing.OsuDifficultyHitObject>().ToArray();
                return objects;
            }
        }
    }
}
