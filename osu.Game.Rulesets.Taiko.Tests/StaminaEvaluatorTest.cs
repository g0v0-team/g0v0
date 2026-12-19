// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Taiko.Difficulty.Evaluators;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing;
using osu.Game.Rulesets.Taiko.Difficulty.Preprocessing.Colour;
using osu.Game.Rulesets.Taiko.Objects;

namespace osu.Game.Rulesets.Taiko.Tests
{
    [TestFixture]
    public class StaminaEvaluatorTest
    {
        [TestCase(3)]
        [TestCase(9)]
        public void TestColourChangeTransition(int streak)
        {
            // At 100 ms per hit the two-finger bonus is 20/200 + 10/200.
            // The eight-finger bonus is 20/800 + 10/200 if enough hits exist.
            const double near = 0.65;
            double far = streak >= 9 ? 0.575 : 0.5;
            double midpoint = (near + far) / 2;

            Assert.That(evaluate(streak, 250), Is.EqualTo(near).Within(1e-6));
            Assert.That(evaluate(streak, 350), Is.EqualTo(far).Within(1e-6));
            Assert.That(evaluate(streak, 300), Is.EqualTo(midpoint).Within(1e-6));
            Assert.That(evaluate(streak, 299), Is.InRange(midpoint, midpoint + 0.003));
            Assert.That(evaluate(streak, 301), Is.InRange(midpoint - 0.003, midpoint));
        }

        private static double evaluate(int streak, double gap)
        {
            var objects = new List<DifficultyHitObject>();
            var centres = new List<TaikoDifficultyHitObject>();
            var rims = new List<TaikoDifficultyHitObject>();
            var notes = new List<TaikoDifficultyHitObject>();
            var controls = new ControlPointInfo();
            var difficulty = new BeatmapDifficulty();
            var last = new Hit();

            for (int i = 0; i <= streak; i++)
            {
                var hit = new Hit
                {
                    Type = i == streak ? HitType.Rim : HitType.Centre,
                    StartTime = i == streak ? streak * 100 + gap : (i + 1) * 100,
                };
                hit.ApplyDefaults(controls, difficulty);
                objects.Add(new TaikoDifficultyHitObject(hit, last, 1, objects, centres, rims, notes, i, controls, 1));
                last = hit;
            }

            TaikoColourDifficultyPreprocessor.ProcessAndAssign(objects);
            return StaminaEvaluator.EvaluateDifficultyOf(objects[^2]);
        }
    }
}
