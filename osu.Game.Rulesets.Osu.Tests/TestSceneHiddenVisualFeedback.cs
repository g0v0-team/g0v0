// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Framework.Timing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Osu.Configuration;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Objects.Drawables.Connections;
using osu.Game.Rulesets.Osu.Skinning;
using osu.Game.Rulesets.Osu.Skinning.Argon;
using osu.Game.Rulesets.Osu.Skinning.Default;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Rulesets.Osu.UI;
using osu.Game.Rulesets.UI;
using osu.Game.Skinning;
using osu.Game.Tests.Visual;
using osuTK;

namespace osu.Game.Rulesets.Osu.Tests
{
    [HeadlessTest]
    public partial class TestSceneHiddenVisualFeedback : OsuTestScene
    {
        private ManualClock clock = null!;
        private OsuRulesetConfigManager config = null!;
        private FeedbackPlayfield playfield = null!;
        private TestSkinProvider provider = null!;
        private TestHidden hidden = null!;
        private OsuHitObject model = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        protected override Ruleset CreateRuleset() => new OsuRuleset();

        private DrawableOsuHitObject drawable => playfield.HitObjectContainer.AliveObjects.OfType<DrawableOsuHitObject>().Single();
        private DrawableHitCircle circle => drawable is DrawableSlider slider ? slider.HeadCircle : (DrawableHitCircle)drawable;

        [Test]
        public void TestDefaultsAndProductionTiming()
        {
            create("slider", 0);
            AddAssert("legacy slider preferences default off", () => new[]
            {
                OsuRulesetSetting.StableStyleAnimations,
                OsuRulesetSetting.LegacyHiddenSliderEndCircles,
                OsuRulesetSetting.LegacySliderTickFading,
                OsuRulesetSetting.LegacySliderTickVisibility,
            }.All(setting => !config.Get<bool>(setting)));
            AddStep("seek halfway into Hidden head fade-in", () => clock.CurrentTime = 1040);
            AddAssert("head fade-in is beatmap-adjusted", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(0.5f).Within(0.01));
            AddAssert("slider keeps ordinary fade-in duration", () => model.TimeFadeIn, () => Is.EqualTo(400));
            AddStep("seek halfway into Hidden head fade-out", () => clock.CurrentTime = 1460);
            AddAssert("head fade-out", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(0.5f).Within(0.01));
            AddAssert("slider body remains visible", () => effectiveAlpha(((DrawableSlider)drawable).Body) > 0);
        }

        [Test]
        public void TestHiddenEndCircleTiming([Values(false, true)] bool snakingOut)
        {
            create("slider", 0, approachRate: 9, length: 35);
            Drawable tail() => ((DrawableSlider)drawable).TailCircle.CirclePiece!;

            setOption(OsuRulesetSetting.SnakingInSliders, true);
            setOption(OsuRulesetSetting.SnakingOutSliders, snakingOut);
            AddStep("300 ms before head", () => clock.CurrentTime = 1700);
            AddAssert("normal tail fade", () => effectiveAlpha(tail()), () => Is.EqualTo(0.196).Within(0.001));
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true);
            AddAssert("stable tail fade", () => effectiveAlpha(tail()), () => Is.EqualTo(2f / 3).Within(0.001));
            AddAssert("body unchanged", () => effectiveAlpha(((DrawableSlider)drawable).Body), () => Is.EqualTo(0.75).Within(0.001));
            AddStep("before snaking completes", () => clock.CurrentTime = 1599);
            AddAssert("tail not yet visible", () => effectiveAlpha(tail()), () => Is.Zero);
            AddStep("360 ms before head", () => clock.CurrentTime = 1640);
            AddAssert("tail at full opacity", () => effectiveAlpha(tail()), () => Is.EqualTo(1));
            AddStep("180 ms before head", () => clock.CurrentTime = 1820);
            AddAssert("tail fully faded", () => effectiveAlpha(tail()), () => Is.Zero);
            AddStep("seek back", () => clock.CurrentTime = 1700);
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, false);
            AddAssert("original fade restored", () => effectiveAlpha(tail()), () => Is.EqualTo(0.196).Within(0.001));
            setOption(OsuRulesetSetting.SnakingOutSliders, true);
        }

        [Test]
        public void TestHiddenEndCircleSnakingIn()
        {
            create("slider", 0, approachRate: 9, length: 14);
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true);
            AddStep("380 ms before head", () => clock.CurrentTime = 1620);
            Drawable tail() => ((DrawableSlider)drawable).TailCircle.CirclePiece!;
            AddAssert("halfway through 40 ms fade", () => effectiveAlpha(tail()), () => Is.EqualTo(0.5).Within(0.001));
            setOption(OsuRulesetSetting.SnakingInSliders, false);
            AddAssert("220 ms into 240 ms fade", () => effectiveAlpha(tail()), () => Is.EqualTo(11f / 12).Within(0.001));
            setOption(OsuRulesetSetting.SnakingInSliders, true);
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, false);
        }

        [Test]
        public void TestHiddenLongSliderEndCircle()
        {
            create("slider", 0, approachRate: 9, length: 140);
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true);
            AddStep("before long slider head", () => clock.CurrentTime = 1700);
            AddAssert("long tail follows head fade too", () => effectiveAlpha(((DrawableSlider)drawable).TailCircle.CirclePiece!), () => Is.EqualTo(2f / 3).Within(0.001));
            AddAssert("head unaffected", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(2f / 3).Within(0.001));
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, false);
        }

        [Test]
        public void TestEndCircleWithoutHiddenFade([Values(false, true)] bool approachOnly)
        {
            create("slider", 0, approachOnly: approachOnly, approachRate: 9, length: 35);
            float alpha = 0;
            Drawable tail() => ((DrawableSlider)drawable).TailCircle.CirclePiece!;

            if (!approachOnly)
            {
                AddStep("disable Hidden visual overrides", () =>
                {
                    playfield.UseHidden = false;
                    ((DrawableSlider)drawable).TailCircle.RefreshStateTransforms();
                });
            }

            AddStep("seek to visible tail", () => clock.CurrentTime = 1700);
            AddStep("sample tail", () => alpha = effectiveAlpha(tail()));
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true);
            AddAssert("no change without Hidden fade", () => effectiveAlpha(tail()), () => Is.EqualTo(alpha).Within(0.001).And.GreaterThan(0));
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, false);
        }

        [Test]
        public void TestStableShake([Values(false, true)] bool head)
        {
            create(head ? "slider" : "circle", 0, approachOnly: true);
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddStep("shake", () => circle.Shake());
            AddStep("20 ms after shake", () => clock.CurrentTime = 1820);
            AddAssert("only circles move", () => circle.CirclePiece.Parent!.X, () => Is.EqualTo(head ? 0 : 8).Within(0.001));
            AddStep("end of shake", () => clock.CurrentTime = 1920);
            AddAssert("back at centre", () => circle.CirclePiece.Parent!.X, () => Is.Zero);
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
        }

        [Test]
        public void TestStableFirstApproachCircle()
        {
            create("circle", 0, first: true, approachRate: 9);
            AddStep("200 ms into approach", () => clock.CurrentTime = 1600);
            AddAssert("normal approach timing", () => effectiveAlpha(circle.ApproachCircle), () => Is.EqualTo(0.375).Within(0.001));
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddAssert("approach uses full preempt", () => effectiveAlpha(circle.ApproachCircle), () => Is.EqualTo(0.3).Within(0.001));
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
            AddAssert("normal timing restored", () => effectiveAlpha(circle.ApproachCircle), () => Is.EqualTo(0.375).Within(0.001));
        }

        [Test]
        public void TestStableRepeatFeedback([Values(false, true)] bool hit)
        {
            create("slider", 0, approachOnly: true, approachRate: 9, length: 140, repeats: 1);
            DrawableSliderRepeat repeat() => drawable.NestedHitObjects.OfType<DrawableSliderRepeat>().Single();
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddStep("before repeat", () => clock.CurrentTime = repeat().HitObject.StartTime - 1);
            if (hit)
                AddStep("collect repeat", () => repeat().HitForcefully());
            else
                AddStep("miss repeat", () => repeat().MissForcefully());
            AddStep("pass repeat", () => clock.CurrentTime = repeat().HitObject.StartTime + 1);
            AddAssert("repeat judged", () => repeat().Judged && repeat().IsHit == hit);
            AddStep("120 ms after result", () => clock.CurrentTime = repeat().HitStateUpdateTime + 120);
            if (hit)
                AddAssert("linear fade on hit", () => repeat().Alpha, () => Is.EqualTo(0.5).Within(0.001));
            else
                AddAssert("missed repeat expired", () => repeat().LifetimeEnd <= repeat().HitStateUpdateTime && !repeat().IsAlive);
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
        }

        [Test]
        public void TestStableStyleSpinner([Values(0, 1)] int skin)
        {
            create("spinner", skin, approachRate: 9);
            DrawableSpinner spinner() => (DrawableSpinner)drawable;
            AddStep("200 ms before start", () => clock.CurrentTime = 1800);
            AddAssert("normal Hidden spinner fade", () => effectiveAlpha(spinner().Body.Drawable), () => Is.EqualTo(1f / 6).Within(0.001));
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddAssert("fixed 400 ms fade", () => effectiveAlpha(spinner().Body.Drawable), () => Is.EqualTo(0.5).Within(0.001));
            AddAssert("model unchanged", () => model.TimeFadeIn, () => Is.EqualTo(240));
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
            AddAssert("ordinary timing restored", () => effectiveAlpha(spinner().Body.Drawable), () => Is.EqualTo(1f / 6).Within(0.001));
        }

        [Test]
        public void TestStableStyleArrow([Values(false, true)] bool approachOnly)
        {
            create("slider", 0, approachOnly: approachOnly, approachRate: 9, length: 140, repeats: 1);
            DrawableSliderRepeat repeat() => drawable.NestedHitObjects.OfType<DrawableSliderRepeat>().Single();
            AddStep("before head", () => clock.CurrentTime = 1750);
            AddAssert("normal arrow visible", () => effectiveAlpha(repeat().Arrow), () => Is.EqualTo(1));
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddAssert("long repeat arrow fully visible", () => effectiveAlpha(repeat().Arrow), () => Is.EqualTo(1));
            AddStep("halfway through arrow fade", () => clock.CurrentTime = 1675);
            AddAssert("150 ms fade starts after snaking in", () => effectiveAlpha(repeat().Arrow), () => Is.EqualTo(0.5).Within(0.001));
            AddAssert("end circle independent of arrow", () => effectiveAlpha(repeat().CirclePiece),
                () => Is.EqualTo(approachOnly ? 75f / 400 : 145f / 180).Within(0.001));
            AddStep("head time", () => clock.CurrentTime = 2000);
            AddAssert("circle follows Hidden", () => effectiveAlpha(repeat().CirclePiece), () => Is.EqualTo(approachOnly ? 1 : 0));
            AddStep("rewind", () => clock.CurrentTime = 1750);
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
            AddAssert("normal arrow restored", () => effectiveAlpha(repeat().Arrow), () => Is.EqualTo(1));
        }

        [Test]
        public void TestStableStylePathAndEndCircle()
        {
            create("slider", 0, approachRate: 9, length: 35);
            DrawableSlider slider() => (DrawableSlider)drawable;
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddStep("before head", () => clock.CurrentTime = 1700);
            AddAssert("stable end circle", () => effectiveAlpha(slider().TailCircle.CirclePiece!), () => Is.EqualTo(2f / 3).Within(0.001));
            AddStep("head time", () => clock.CurrentTime = 2000);
            AddStep("hit head", () => circle.HitArea.Hit());
            AddStep("halfway", () => clock.CurrentTime = 2125);
            AddAssert("complete path", () => slider().SliderBody!.SnakedStart, () => Is.Zero);
            AddAssert("snaking preference preserved", () => config.Get<bool>(OsuRulesetSetting.SnakingOutSliders));
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
            AddAssert("snaking restored", () => slider().SliderBody!.SnakedStart, () => Is.EqualTo(0.5).Within(0.001));
        }

        [Test]
        public void TestStableStyleFollowPoints()
        {
            FollowPointRenderer renderer = null!;
            HitCircle first = null!;
            AddStep("create 320 unit jump", () =>
            {
                config = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
                first = new HitCircle { StartTime = 2000, Position = new Vector2(50, 100) };
                var second = new HitCircle { StartTime = 2200, Position = new Vector2(370, 100) };
                var difficulty = new BeatmapDifficulty { ApproachRate = 9 };
                first.ApplyDefaults(new ControlPointInfo(), difficulty);
                second.ApplyDefaults(new ControlPointInfo(), difficulty);
                renderer = new FollowPointRenderer
                {
                    Clock = new FramedClock(clock = new ManualClock { CurrentTime = 1430 }),
                    RelativeSizeAxes = Axes.Both
                };
                Child = provider = new TestSkinProvider(skins.GetSkin(TrianglesSkin.CreateInfo())) { Child = renderer };
                renderer.AddFollowPoints(first);
                renderer.AddFollowPoints(second);
            });
            FollowPoint point() => renderer.ChildrenOfType<FollowPoint>().OrderBy(p => p.X).First();
            AddUntilStep("connection ready", () => renderer.ChildrenOfType<FollowPoint>().Any());
            AddAssert("moving point", () => point().X, () => Is.EqualTo(90).Within(0.01));
            setOption(OsuRulesetSetting.StableStyleAnimations, true);
            AddAssert("stationary point", () => point().X, () => Is.EqualTo(98).Within(0.01));
            AddAssert("no zoom", () => point().Scale.X, () => Is.EqualTo(first.Scale).Within(0.001));
            AddAssert("same fade", () => point().Alpha, () => Is.EqualTo(0.5).Within(0.001));
            AddStep("switch to built-in classic skin", () => provider.ChangeSkin(makeSkin(0)));
            AddUntilStep("classic point moves", () => point().X, () => Is.EqualTo(90).Within(0.01));
            setOption(OsuRulesetSetting.StableStyleAnimations, false);
        }

        [Test]
        public void TestHiddenFirstRepeatEndCircle()
        {
            create("slider", 0, approachRate: 9, length: 35, repeats: 2);
            DrawableSliderRepeat first() => drawable.NestedHitObjects.OfType<DrawableSliderRepeat>().First();
            float arrowAlpha = 0;
            AddStep("seek to visible arrow", () => clock.CurrentTime = 1700);
            AddStep("sample arrow", () => arrowAlpha = effectiveAlpha(first().Arrow));
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, true);
            AddAssert("first repeat fades as an end circle", () => effectiveAlpha(first().CirclePiece), () => Is.EqualTo(2f / 3).Within(0.001));
            AddAssert("arrow unaffected", () => effectiveAlpha(first().Arrow), () => Is.EqualTo(arrowAlpha).Within(0.001).And.GreaterThan(0));
            AddStep("inside first span", () => clock.CurrentTime = 2150);
            AddAssert("later end circles absent", () => drawable.NestedHitObjects.OfType<DrawableSliderRepeat>().All(r => effectiveAlpha(r.CirclePiece) == 0));
            AddAssert("second arrow visible", () => effectiveAlpha(drawable.NestedHitObjects.OfType<DrawableSliderRepeat>().Last().Arrow) > 0);
            setOption(OsuRulesetSetting.LegacyHiddenSliderEndCircles, false);
        }

        [Test]
        public void TestHitAnimationSpeed([Values(0, 1, 2, 3)] int skin, [Values(false, true)] bool head)
        {
            create(head ? "slider" : "circle", skin, approachOnly: true, approachRate: 9);
            int results = 0;
            float alpha = 0;
            AddStep("hit time at double speed", () =>
            {
                config.SetValue(OsuRulesetSetting.HitAnimationSpeed, 2.0);
                circle.OnNewResult += (_, _) => results++;
                clock.CurrentTime = 2000;
            });
            AddStep("hit", () => circle.HitArea.Hit());
            AddStep("advance 60 ms", () => clock.CurrentTime = 2060);
            AddStep("sample animation", () => alpha = effectiveAlpha(feedbackTarget()));
            AddAssert("animation in progress", () => alpha, () => Is.GreaterThan(0).And.LessThan(1));
            if (skin < 2)
                AddAssert("legacy fade halfway", () => alpha, () => Is.EqualTo(0.5f).Within(0.01));

            foreach (double speed in new[] { 1.0, 0.5 })
            {
                AddStep($"set speed to {speed}x", () =>
                {
                    config.SetValue(OsuRulesetSetting.HitAnimationSpeed, speed);
                    clock.CurrentTime = 2000 + 120 / speed;
                });
                AddAssert("same progress", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(alpha).Within(0.01));
            }

            AddAssert("judgement time retained", () => circle.HitStateUpdateTime, () => Is.EqualTo(2000));
            AddAssert("one judgement", () => results, () => Is.EqualTo(1));
            if (!head && skin >= 2)
            {
                AddStep("past normal lifetime", () => clock.CurrentTime = 2900);
                AddAssert("slow fade still visible", () => effectiveAlpha(feedbackTarget()) > 0);
            }

            AddStep("restore speed", () => config.SetValue(OsuRulesetSetting.HitAnimationSpeed, 1.0));
        }

        [Test]
        public void TestHiddenFadeIndependentOfHitSpeed([Values(0.5, 2.0)] double speed)
        {
            create("circle", 0, approachRate: 9);
            AddStep("change speed during Hidden fade", () =>
            {
                config.SetValue(OsuRulesetSetting.HitAnimationSpeed, speed);
                clock.CurrentTime = 1730;
            });
            AddAssert("Hidden fade halfway", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(0.5f).Within(0.01));
            AddStep("hit time", () => clock.CurrentTime = 2000);
            AddStep("hit", () => circle.HitArea.Hit());
            AddStep("sample feedback", () => clock.CurrentTime = 2060);
            AddAssert("hidden circle stays invisible", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
            AddStep("restore speed", () => config.SetValue(OsuRulesetSetting.HitAnimationSpeed, 1.0));
        }

        [Test]
        public void TestSuccessfulHit([Values(0, 1, 2, 3)] int skin, [Values(false, true)] bool head, [Values(-190, -150, 0, 140)] int offset)
        {
            create(head ? "slider" : "circle", skin, approachRate: 11);
            AddStep("seek to hit time", () => clock.CurrentTime = 2000 + offset);
            int resultCount = 0;
            AddStep("observe judgements", () => circle.OnNewResult += (_, _) => resultCount++);
            AddStep("successful user hit", () => circle.HitArea.Hit());
            AddAssert("successful judgement", () => circle.IsHit);
            AddStep("sample hit animation", () => clock.CurrentTime = 2000 + offset + 60);
            AddAssert("default Hidden alpha follows pre-hit fade", () => circle.Alpha, () => Is.EqualTo(offset == -190 ? 4f / 9 : 0).Within(0.01));
            if (offset != -190)
                AddAssert("hit does not reveal the faded circle", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
            AddAssert("approach circle not revealed", () => effectiveAlpha(circle.ApproachCircle), () => Is.Zero);
            AddAssert("actual judgement time retained", () => circle.HitStateUpdateTime, () => Is.EqualTo(2000 + offset));
            setOption(OsuRulesetSetting.HitAnimations, false);
            AddUntilStep("disabled hit animations suppress feedback", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
            AddStep("advance with animations disabled", () => clock.CurrentTime += 100);
            AddAssert("refresh did not replay judgement", () => resultCount, () => Is.EqualTo(1));
            AddAssert("no delayed reappearance", () => !playfield.HitObjectContainer.AliveObjects.Any() || effectiveAlpha(feedbackTarget()) == 0);
        }

        [Test]
        public void TestFirstObjectAndApproachOnly([Values(false, true)] bool first, [Values(false, true)] bool approachOnly, [Values(false, true)] bool head)
        {
            create(head ? "slider" : "circle", 0, first, approachOnly);
            AddStep("seek after Hidden fade", () => clock.CurrentTime = 1700);
            AddAssert("beatmap stage applied to head or circle", () => circle.HitObject.TimeFadeIn, () => Is.EqualTo(480));
            AddAssert("existing approach policy", () => effectiveAlpha(circle.ApproachCircle) > 0, () => Is.EqualTo(first));
            AddAssert("existing pre-hit policy", () => effectiveAlpha(feedbackTarget()) > 0, () => Is.EqualTo(approachOnly));
            AddStep("hit", () => { clock.CurrentTime = 2000; });
            AddStep("click", () => circle.HitArea.Hit());
            AddStep("sample", () => clock.CurrentTime = 2060);
            AddAssert("hit hides even first approach", () => effectiveAlpha(circle.ApproachCircle), () => Is.Zero);
            AddAssert("hit animation follows approach-only mode", () => effectiveAlpha(feedbackTarget()), () => Is.EqualTo(approachOnly ? 0.75f : 0).Within(0.01));
        }

        [Test]
        public void TestMiss([Values(false, true)] bool first, [Values(false, true)] bool head)
        {
            create(head ? "slider" : "circle", 0, first);
            AddStep("miss", () => clock.CurrentTime = 2250);
            AddUntilStep("miss judged", () => circle.Judged && !circle.IsHit);
            AddAssert("miss not revealed", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
        }

        [Test]
        public void TestCirclePoolSeekRetryAndSkinSwitch()
        {
            DrawableHitCircle previous = null!;
            create("circle", 0);
            AddStep("hit time", () => clock.CurrentTime = 2000);
            AddStep("hit", () => circle.HitArea.Hit());
            AddStep("sample", () => clock.CurrentTime = 2060);

            foreach (int skin in new[] { 1, 2, 3, 0 })
            {
                AddStep($"skin {skin}", () => provider.ChangeSkin(makeSkin(skin)));
                AddWaitStep("skin changes settle", 4);
                AddAssert("skin replacement does not reveal the circle", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
                AddAssert("no approach flash", () => effectiveAlpha(circle.ApproachCircle), () => Is.Zero);
            }

            AddStep("rewind before hit", () => clock.CurrentTime = 1700);
            AddUntilStep("judgement reverted", () => !circle.Judged);
            AddAssert("pre-hit Hidden remains hidden", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
            AddStep("leave lifetime", () =>
            {
                previous = circle;
                clock.CurrentTime = -20000;
            });
            AddUntilStep("returned to pool", () => previous.Entry == null);
            AddStep("re-enter", () => clock.CurrentTime = 1700);
            AddUntilStep("same pooled circle", () => playfield.HitObjectContainer.AliveObjects.Contains(previous));
            AddStep("retry remove", () => playfield.Remove(model));
            AddUntilStep("freed for retry", () => previous.Entry == null);
            AddStep("retry add", () => playfield.Add(model));
            AddUntilStep("retry ready", () => playfield.HitObjectContainer.AliveObjects.Any());
            AddStep("retry hit time", () => clock.CurrentTime = 2000);
            AddStep("retry hit", () => circle.HitArea.Hit());
            AddStep("retry sample", () => clock.CurrentTime = 2060);
            AddAssert("retry hit stays hidden", () => effectiveAlpha(feedbackTarget()), () => Is.Zero);
        }

        [Test]
        public void TestSpinnerCallbackLifetime([Values(false, true)] bool approachOnly)
        {
            DrawableSpinner spinner = null!;
            create("spinner", 0, approachOnly: approachOnly);
            AddStep("capture spinner", () => spinner = (DrawableSpinner)drawable);
            AddAssert("spinner beatmap timing applied", () => spinner.HitObject.TimeFadeIn, () => Is.EqualTo(480));
            AddStep("refresh repeatedly", () =>
            {
                for (int i = 0; i < 30; i++)
                    spinner.RefreshStateTransforms();
            });
            AddAssert("one drawable-owned skin callback", () => callbacks(spinner).Length, () => Is.EqualTo(1));
            AddAssert("callback has no mod closure", () => callbacks(spinner).Single().Target, () => Is.SameAs(spinner));

            foreach (int skin in new[] { 0, 1, 2, 3, 0 })
            {
                AddStep($"switch spinner skin {skin}", () => provider.ChangeSkin(makeSkin(skin)));
                AddWaitStep("skin refresh", 4);
                AddAssert("callback count legacy", () => callbacks(spinner).Length, () => Is.EqualTo(1));
                if (skin < 2)
                    AddAssert("legacy approach actually exists", () => (spinner.Body.Drawable as IHasApproachCircle)?.ApproachCircle != null);
                if (skin == 0)
                    AddAssert("old background retained", () => spinner.Body.ChildrenOfType<Sprite>().Any(d => d.Texture != null && effectiveAlpha(d) > 0));
                AddAssert("replacement approach hidden", () => (spinner.Body.Drawable as IHasApproachCircle)?.ApproachCircle is not Drawable ac || effectiveAlpha(ac) == 0);
                AddAssert("spinner body not suppressed", () => effectiveAlpha(spinner.Body) > 0);
            }

            AddStep("spinner judgement time", () => clock.CurrentTime = 2900);
            AddStep("judge spinner", () => spinner.MissForcefully());
            AddUntilStep("spinner judged", () => spinner.Judged);
            AddStep("rewind judgement", () => clock.CurrentTime = 1800);
            AddUntilStep("spinner reverted", () => !spinner.Judged);
            AddAssert("one callback after judgement and rewind", () => callbacks(spinner).Length, () => Is.EqualTo(1));
            AddStep("return spinner", () => clock.CurrentTime = -20000);
            AddUntilStep("spinner free", () => spinner.Entry == null);
            AddStep("reuse without Hidden policy", () =>
            {
                playfield.UseHidden = false;
                clock.CurrentTime = 1800;
            });
            AddUntilStep("same spinner reused", () => playfield.HitObjectContainer.AliveObjects.Contains(spinner));
            AddStep("replace with old skin", () => provider.ChangeSkin(makeSkin(0)));
            AddWaitStep("skin settles", 4);
            AddAssert("old mod policy not retained", () => effectiveAlpha(((IHasApproachCircle)spinner.Body.Drawable).ApproachCircle!) > 0);
            AddAssert("still exactly one callback", () => callbacks(spinner).Length, () => Is.EqualTo(1));
        }

        private static Delegate[] callbacks(DrawableSpinner spinner)
        {
            var field = typeof(SkinReloadableDrawable).GetField("OnSkinChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;
            return ((Delegate?)field.GetValue(spinner.Body))?.GetInvocationList() ?? Array.Empty<Delegate>();
        }

        private Drawable feedbackTarget() => circle.CirclePiece.Drawable is TestLegacyCircle legacy ? legacy.BaseCircle : circle.CirclePiece.Drawable;

        private static float effectiveAlpha(Drawable drawable)
        {
            float alpha = 1;
            for (Drawable? d = drawable; d != null; d = d.Parent)
                alpha *= d.Alpha;
            return alpha;
        }

        private void setOption(OsuRulesetSetting setting, bool value)
        {
            AddStep($"{setting}={value}", () => config.SetValue(setting, value));
            AddWaitStep("refresh transforms", 3);
        }

        private ISkin makeSkin(int variant) => new TestSkin(new OsuLegacySkinTransformer(skins.GetSkin(DefaultLegacySkin.CreateInfo())), variant);

        private void create(string kind, int skin, bool first = false, bool approachOnly = false, float approachRate = 5, float length = 200, int repeats = 0)
        {
            AddStep("create production-stage Hidden fixture", () =>
            {
                config = (OsuRulesetConfigManager)RulesetConfigs.GetConfigFor(new OsuRuleset())!;
                config.SetValue(OsuRulesetSetting.HitAnimations, true);
                config.SetValue(OsuRulesetSetting.KeepOverlapCirclesVisible, false);
                model = kind switch
                {
                    "slider" => new Slider { RepeatCount = repeats, Path = new SliderPath(PathType.LINEAR, new[] { Vector2.Zero, new Vector2(length, 0) }) },
                    "spinner" => new Spinner { EndTime = 3000 },
                    _ => new HitCircle(),
                };
                model.StartTime = 2000;
                model.Position = new Vector2(256, 192);
                model.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { ApproachRate = approachRate, OverallDifficulty = 0 });
                hidden = new TestHidden();
                hidden.SetFirstVisibility(first);
                hidden.OnlyFadeApproachCircles.Value = approachOnly;
                hidden.ApplyToBeatmap(new Beatmap<OsuHitObject> { HitObjects = { model } });
                playfield = new FeedbackPlayfield(hidden) { Clock = new FramedClock(clock = new ManualClock { CurrentTime = 1800 }) };
                playfield.Add(model);
                Child = new OsuInputManager(new OsuRuleset().RulesetInfo)
                {
                    Child = provider = new TestSkinProvider(makeSkin(skin)) { Child = playfield }
                };
            });
            AddUntilStep("drawable loaded", () => playfield.HitObjectContainer.AliveObjects.Any());
            AddWaitStep("skin loaded", 3);
        }

        private class TestHidden : OsuModHidden
        {
            public void SetFirstVisibility(bool value) => IncreaseFirstObjectVisibility.Value = value;

            public bool Enabled = true;

            protected override void ApplyNormalVisibilityState(DrawableHitObject d, ArmedState state)
            {
                if (Enabled)
                    base.ApplyNormalVisibilityState(d, state);
            }

            protected override void ApplyIncreasedVisibilityState(DrawableHitObject d, ArmedState state)
            {
                if (Enabled)
                    base.ApplyIncreasedVisibilityState(d, state);
            }
        }

        private partial class FeedbackPlayfield : Playfield
        {
            private readonly TestHidden hidden;

            public bool UseHidden
            {
                set => hidden.Enabled = value;
            }

            public FeedbackPlayfield(TestHidden hidden)
            {
                this.hidden = hidden;
                RegisterPool<HitCircle, DrawableHitCircle>(1);
                RegisterPool<Slider, DrawableSlider>(1);
                RegisterPool<SliderHeadCircle, DrawableSliderHead>(1);
                RegisterPool<SliderTailCircle, DrawableSliderTail>(1);
                RegisterPool<SliderTick, DrawableSliderTick>(8);
                RegisterPool<SliderRepeat, DrawableSliderRepeat>(2);
                RegisterPool<Spinner, DrawableSpinner>(1);
                RegisterPool<SpinnerTick, DrawableSpinnerTick>(8);
                RegisterPool<SpinnerBonusTick, DrawableSpinnerBonusTick>(8);
            }

            protected override void OnNewDrawableHitObject(DrawableHitObject d)
            {
                base.OnNewDrawableHitObject(d);
                ((DrawableOsuHitObject)d).CheckHittable = (_, _, _) => ClickAction.Hit;
                if (d is DrawableHitCircle and not DrawableSliderHead or DrawableSlider or DrawableSpinner)
                    hidden.ApplyToDrawableHitObject(d);
            }
        }

        private partial class TestSkinProvider : SkinProvidingContainer
        {
            public TestSkinProvider(ISkin skin)
                : base(skin)
            {
            }

            public void ChangeSkin(ISkin skin)
            {
                SetSources(new[] { skin });
                TriggerSourceChanged();
            }
        }

        private class TestSkin : SkinTransformer
        {
            private readonly int variant;

            public TestSkin(ISkin skin, int variant)
                : base(skin)
            {
                this.variant = variant;
            }

            public override Drawable? GetDrawableComponent(ISkinComponentLookup lookup)
            {
                if (lookup is OsuSkinComponentLookup osu)
                {
                    if (osu.Component is OsuSkinComponents.HitCircle or OsuSkinComponents.SliderHeadHitCircle)
                        return variant < 2 ? new TestLegacyCircle() : variant == 2 ? new MainCirclePiece() : new ArgonMainCirclePiece(true);
                    if (osu.Component == OsuSkinComponents.SpinnerBody)
                        return variant == 0 ? new LegacyOldStyleSpinner() : variant == 1 ? new LegacyNewStyleSpinner() : variant == 2 ? new DefaultSpinner() : new ArgonSpinner();
                }

                return base.GetDrawableComponent(lookup);
            }

            public override IBindable<TValue>? GetConfig<TLookup, TValue>(TLookup lookup)
            {
                if (lookup is SkinConfiguration.LegacySetting.Version)
                    return (IBindable<TValue>)new Bindable<decimal>(variant == 0 ? 1 : 2);

                return base.GetConfig<TLookup, TValue>(lookup);
            }
        }

        private partial class TestLegacyCircle : LegacyMainCirclePiece
        {
            public Drawable BaseCircle => CircleSprite;
        }
    }
}
