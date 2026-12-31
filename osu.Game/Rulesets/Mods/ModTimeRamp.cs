// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.UI;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Mods
{
    public abstract class ModTimeRamp : Mod, IUpdatableByPlayfield, IApplicableToBeatmap, IApplicableToRate
    {
        /// <summary>
        /// The point in the beatmap at which the final ramping rate should be reached.
        /// </summary>
        public const double FINAL_RATE_PROGRESS = 0.75f;

        [SettingSource(typeof(CommonModsStrings), nameof(CommonModsStrings.InitialRateLabel), nameof(CommonModsStrings.InitialRateDescription), SettingControlType = typeof(MultiplierSettingsSlider))]
        public abstract BindableNumber<double> InitialRate { get; }

        [SettingSource(typeof(CommonModsStrings), nameof(CommonModsStrings.FinalRateLabel), nameof(CommonModsStrings.FinalRateDescription), SettingControlType = typeof(MultiplierSettingsSlider))]
        public abstract BindableNumber<double> FinalRate { get; }

        [SettingSource(typeof(CommonModsStrings), nameof(CommonModsStrings.AdjustPitchLabel), nameof(CommonModsStrings.AdjustPitchDescription))]
        public abstract BindableBool AdjustPitch { get; }

        public sealed override bool ValidForFreestyleAsRequiredMod => true;
        public sealed override bool ValidForMultiplayerAsFreeMod => false;

        public override Type[] IncompatibleMods => new[] { typeof(ModRateAdjust), typeof(ModAdaptiveSpeed) };

        public override IEnumerable<(LocalisableString setting, LocalisableString value)> SettingDescription
        {
            get
            {
                if (!InitialRate.IsDefault || !FinalRate.IsDefault)
                    yield return (CommonModsStrings.SpeedChangeLabel, $"{InitialRate.Value:N2}x => {FinalRate.Value:N2}x");

                if (!AdjustPitch.IsDefault)
                    yield return (CommonModsStrings.AdjustPitchLabel, LocalisationUtils.BooleanStateLabel(AdjustPitch.Value));
            }
        }

        private double finalRateTime;
        private double beginRampTime;

        public BindableNumber<double> SpeedChange { get; } = new BindableDouble(1)
        {
            Precision = 0.01,
        };

        private readonly RateAdjustModHelper rateAdjustHelper;

        protected ModTimeRamp()
        {
            rateAdjustHelper = new RateAdjustModHelper(SpeedChange);
            rateAdjustHelper.HandleAudioAdjustments(AdjustPitch);

            // for preview purpose at song select. eventually we'll want to be able to update every frame.
            FinalRate.BindValueChanged(_ => applyRateAdjustment(double.PositiveInfinity), true);
        }

        public void ApplyToTrack(IAdjustableAudioComponent track)
        {
            rateAdjustHelper.ApplyToTrack(track);
            FinalRate.TriggerChange();
        }

        public void ApplyToSample(IAdjustableAudioComponent sample)
        {
            sample.AddAdjustment(AdjustableProperty.Frequency, SpeedChange);
        }

        public virtual void ApplyToBeatmap(IBeatmap beatmap)
        {
            SpeedChange.SetDefault();
            InitialiseTiming(beatmap);
        }

        internal void InitialiseTiming(IBeatmap beatmap)
        {
            double firstObjectStart = beatmap.HitObjects.FirstOrDefault()?.StartTime ?? 0;
            double lastObjectEnd = beatmap.HitObjects.Any() ? beatmap.GetLastObjectTime() : 0;

            beginRampTime = firstObjectStart;
            finalRateTime = firstObjectStart + FINAL_RATE_PROGRESS * (lastObjectEnd - firstObjectStart);
        }

        public double ApplyToRate(double time, double rate = 1)
        {
            double amount = (time - beginRampTime) / Math.Max(1, finalRateTime - beginRampTime);
            double ramp = InitialRate.Value + (FinalRate.Value - InitialRate.Value) * Math.Clamp(amount, 0, 1);

            // round the end result to match the bindable SpeedChange's precision, in case this is called externally.
            return rate * Math.Round(ramp, 2);
        }

        /// <summary>
        /// The elapsed real time at which the beatmap reaches <paramref name="time"/>, integrating 1 / rate
        /// from time 0. Valid after <see cref="ApplyToBeatmap"/>. The per-frame rounding of the rate is ignored.
        /// </summary>
        public double ToPlayTime(double time)
        {
            double r0 = InitialRate.Value;
            double r1 = FinalRate.Value;

            if (time <= beginRampTime || finalRateTime <= beginRampTime)
                return time / r0;

            double ramp = Math.Min(time, finalRateTime);
            double rampTime = r1 == r0
                ? (ramp - beginRampTime) / r0
                : (finalRateTime - beginRampTime) / (r1 - r0) * Math.Log((r0 + (r1 - r0) * (ramp - beginRampTime) / (finalRateTime - beginRampTime)) / r0);

            return beginRampTime / r0 + rampTime + Math.Max(0, time - finalRateTime) / r1;
        }

        /// <summary>
        /// The single rate that takes as long to play the beatmap from its first object to its last as this ramp does.
        /// </summary>
        public double EffectiveRate
        {
            get
            {
                double r0 = InitialRate.Value;
                double r1 = FinalRate.Value;
                double ramp = r1 == r0 ? 1 / r0 : Math.Log(r1 / r0) / (r1 - r0);
                return 1 / (FINAL_RATE_PROGRESS * ramp + (1 - FINAL_RATE_PROGRESS) / r1);
            }
        }

        public virtual void Update(Playfield playfield)
        {
            applyRateAdjustment(playfield.Clock.CurrentTime);
        }

        /// <summary>
        /// Adjust the rate along the specified ramp.
        /// </summary>
        private void applyRateAdjustment(double time) => SpeedChange.Value = ApplyToRate(time);
    }
}
