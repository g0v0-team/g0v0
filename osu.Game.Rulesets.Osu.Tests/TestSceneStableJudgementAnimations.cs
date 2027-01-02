// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osu.Game.Tests.Visual;

namespace osu.Game.Rulesets.Osu.Tests
{
    [HeadlessTest]
    public partial class TestSceneStableJudgementAnimations : OsuTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private IRenderer renderer { get; set; } = null!;

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        [Test]
        public void TestJudgement([Values(false, true)] bool stable, [Values(false, true)] bool oldLayout, [Values(HitResult.Miss, HitResult.Great)] HitResult result)
        {
            var clock = new ManualClock { CurrentTime = 1060 };
            TestJudgementDrawable judgement = null!;
            OsuRulesetConfigManager settings = null!;
            AddStep("show legacy judgement", () =>
            {
                settings = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
                settings.SetValue(OsuRulesetSetting.StableStyleAnimations, stable);
                judgement = new TestJudgementDrawable();
                judgement.Apply(new JudgementResult(new HitObject { StartTime = 1000 }, new Judgement()) { Type = result }, null);
                Child = new SkinProvidingContainer(new TestSkin(skins.GetSkin(DefaultLegacySkin.CreateInfo()), oldLayout, renderer.WhitePixel))
                {
                    Clock = new FramedClock(clock),
                    Child = judgement
                };
            });
            AddUntilStep("judgement visible", () => judgement.IsLoaded && judgement.Piece.Alpha > 0);

            if (result == HitResult.Miss)
                AddAssert("miss zoom at 60 ms", () => judgement.Piece.Scale.X, () => Is.EqualTo(stable ? 1.5 : 1.384).Within(0.001));
            else
            {
                AddAssert("particle fade at 60 ms", () => judgement.Piece.Alpha, () => Is.EqualTo(stable ? 0.75 : 0.5).Within(0.001));
                AddStep("sample lighting at 600 ms", () => clock.CurrentTime = 1600);
                AddAssert("lighting scale", () => judgement.Lighting.Scale.X, () => Is.EqualTo(stable && oldLayout ? 1.85 : 1.2).Within(0.001));
                AddAssert("lighting alpha", () => judgement.Lighting.Alpha, () => Is.EqualTo(stable && oldLayout ? 4d / 7 : 0.8).Within(0.001));
            }

            AddStep("restore defaults", () => settings.SetValue(OsuRulesetSetting.StableStyleAnimations, false));
        }

        private partial class TestJudgementDrawable : DrawableOsuJudgement
        {
            public Drawable Piece => JudgementBody!.Drawable;
        }

        private class TestSkin : SkinTransformer
        {
            private readonly bool oldLayout;
            private readonly Texture particle;

            public TestSkin(ISkin skin, bool oldLayout, Texture particle)
                : base(skin)
            {
                this.oldLayout = oldLayout;
                this.particle = particle;
            }

            public override Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
            {
                if (lookup is SkinComponentLookup<HitResult> hit)
                    return hit.Component == HitResult.Miss
                        ? new LegacyJudgementPieceOld(hit.Component, () => new Box())
                        : new LegacyJudgementPieceNew(hit.Component, () => new Box(), particle);

                return base.GetDrawableComponent(lookup);
            }

            public override IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
            {
                if (lookup is SkinConfiguration.LegacySetting.Version)
                    return (IBindable<TValue>)new Bindable<decimal>(oldLayout ? 1 : 2);

                return base.GetConfig<TLookup, TValue>(lookup);
            }
        }
    }
}
