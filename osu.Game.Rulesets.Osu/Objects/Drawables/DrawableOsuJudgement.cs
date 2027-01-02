// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Game.Configuration;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Scoring;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Osu.Objects.Drawables
{
    public partial class DrawableOsuJudgement : DrawableJudgement
    {
        internal Color4 AccentColour { get; private set; }

        internal SkinnableLighting Lighting { get; private set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved(CanBeNull = true)]
        private OsuRulesetConfigManager? osuConfig { get; set; }

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        private bool stableAnimations => osuConfig?.Get<bool>(OsuRulesetSetting.StableStyleAnimations) == true;

        private Vector2? screenSpacePosition;

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(Lighting = new SkinnableLighting
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Blending = BlendingParameters.Additive,
                Depth = float.MaxValue,
                Alpha = 0
            });
        }

        public override void Apply(JudgementResult result, DrawableHitObject? judgedObject)
        {
            base.Apply(result, judgedObject);

            if (judgedObject is not DrawableOsuHitObject osuObject)
                return;

            AccentColour = osuObject.AccentColour.Value;

            switch (osuObject)
            {
                case DrawableSlider slider:
                    screenSpacePosition = slider.TailCircle.ToScreenSpace(slider.TailCircle.OriginPosition);
                    break;

                default:
                    screenSpacePosition = osuObject.ToScreenSpace(osuObject.OriginPosition);
                    break;
            }

            Scale = new Vector2(osuObject.HitObject.Scale);
        }

        protected override void PrepareForUse()
        {
            base.PrepareForUse();

            Lighting.ResetAnimation();
            Lighting.SetColourFrom(this, Result);

            if (screenSpacePosition != null)
                Position = Parent!.ToLocalSpace(screenSpacePosition.Value);
        }

        protected override void ApplyMissAnimations()
        {
            if (JudgementBody?.Drawable is LegacyJudgementPieceOld piece)
                piece.UseStableMissScale = stableAnimations;

            base.ApplyMissAnimations();
        }

        protected override void ApplyHitAnimations()
        {
            bool stable = stableAnimations;
            if (JudgementBody?.Drawable is LegacyJudgementPieceNew piece)
                piece.UseStableParticleFade = stable;

            bool hitLightingEnabled = config.Get<bool>(OsuSetting.HitLighting);

            Lighting.Alpha = 0;

            if (hitLightingEnabled)
            {
                if (stable && skin.GetConfig<SkinConfiguration.LegacySetting, decimal>(SkinConfiguration.LegacySetting.Version)?.Value <= 1m)
                {
                    Lighting.ScaleTo(0.8f).ScaleTo(1.85f, 600, Easing.Out).Then().ScaleTo(2.2f, 800);
                    Lighting.FadeOutFromOne(1400);
                }
                else
                {
                    Lighting.ScaleTo(0.8f).ScaleTo(1.2f, 600, Easing.Out);
                    Lighting.FadeIn(200).Then().Delay(200).FadeOut(1000);
                }

                // extend the lifetime to cover lighting fade
                LifetimeEnd = Lighting.LatestTransformEndTime;
            }

            base.ApplyHitAnimations();
        }

        protected override Drawable CreateDefaultJudgement(HitResult result) =>
            // Tick hits don't show a judgement by default
            result.IsHit() && result.IsTick() ? Empty() : new OsuJudgementPiece(result);

        private partial class OsuJudgementPiece : DefaultJudgementPiece
        {
            public OsuJudgementPiece(HitResult result)
                : base(result)
            {
            }

            public override void PlayAnimation()
            {
                if (Result != HitResult.Miss)
                {
                    JudgementText
                        .ScaleTo(new Vector2(0.8f, 1))
                        .ScaleTo(new Vector2(1.2f, 1), 1800, Easing.OutQuint);
                }

                base.PlayAnimation();
            }
        }
    }
}
