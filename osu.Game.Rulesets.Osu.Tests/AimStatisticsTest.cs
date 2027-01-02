// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Statistics;
using osu.Game.Rulesets.Scoring;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [TestFixture]
    public class AimStatisticsTest
    {
        [Test]
        public void TestSignedOffsetsAndDistance()
        {
            var circle = new HitCircle { Position = new Vector2(120, 180), StackHeight = 2, Scale = 0.625f };
            var head = new SliderHeadCircle { Position = new Vector2(300, 120) };
            var result = AimStatistics.Calculate(
            [
                new HitEvent(10, 1, HitResult.Great, circle, null, circle.StackedPosition + new Vector2(-3, 4)),
                new HitEvent(-20, 1.5, HitResult.Ok, head, circle, head.StackedPosition + new Vector2(6, -8)),
            ]);

            // Offsets span 9 and 12 units, while the distances from the centres are 5 and 10.
            Assert.That(result, Is.EqualTo(new AimStatistics(1.5, -2, 45, 60, 25)));
            Assert.That(result?.Bias, Is.EqualTo(2.5));
        }

        [Test]
        public void TestOppositeOffsetsHaveConstantDistance()
        {
            var circle = new HitCircle();
            Assert.That(AimStatistics.Calculate(
            [
                new HitEvent(0, 1, HitResult.Great, circle, null, new Vector2(3, 4)),
                new HitEvent(0, 1, HitResult.Great, circle, circle, new Vector2(-3, -4)),
            ]), Is.EqualTo(new AimStatistics(0, 0, 30, 40, 0)));
        }

        [Test]
        public void TestConstantOffsetHasBiasWithoutSpread()
        {
            var circle = new HitCircle();
            var hit = new HitEvent(0, 1, HitResult.Great, circle, null, new Vector2(-3, 4));
            var result = AimStatistics.Calculate([hit, hit]);

            Assert.That(result, Is.EqualTo(new AimStatistics(-3, 4, 0, 0, 0)));
            Assert.That(result?.Bias, Is.EqualTo(5));
        }

        [Test]
        public void TestMissingOrInvalidSamples()
        {
            var circle = new HitCircle();
            HitEvent[] ignored =
            [
                new HitEvent(0, 1, HitResult.Miss, circle, null, new Vector2(50)),
                new HitEvent(0, 1, HitResult.Great, circle, null, null),
                new HitEvent(0, 1, HitResult.Great, circle, null, new Vector2(float.NaN)),
                new HitEvent(0, 1, HitResult.SliderTailHit, new SliderTailCircle(new Slider()), circle, new Vector2(12)),
                new HitEvent(0, 1, HitResult.Great, new Spinner(), circle, new Vector2(16))
            ];
            Assert.That(AimStatistics.Calculate(ignored), Is.Null);
            Assert.That(AimStatistics.Calculate([.. ignored, new HitEvent(0, 1, HitResult.Meh, circle, null, new Vector2(1))]),
                Is.EqualTo(new AimStatistics(1, 1, 0, 0, 0)));
        }
    }
}
