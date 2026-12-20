// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Bindables;
using osu.Game.Configuration;
using InterfaceStyleOption = osu.Game.Configuration.InterfaceStyle;

namespace osu.Game.Overlays.InterfaceStyle
{
    /// <summary>
    /// Provides the interface style selected for the current run.
    /// The style is read once at startup; changing the setting takes effect after a restart.
    /// </summary>
    public class InterfaceStyleManager
    {
        /// <summary>
        /// The style selected for this run.
        /// </summary>
        public InterfaceStyleOption Style { get; }

        /// <summary>
        /// Whether the light glass interface is active for screens which support it.
        /// </summary>
        public bool IsGlass => Style == InterfaceStyleOption.Glass;

        /// <summary>
        /// The accent colour selected for the glass interface.
        /// </summary>
        public IBindable<GlassAccent> Accent => accent;

        private readonly Bindable<GlassAccent> accent = new Bindable<GlassAccent>();
        private readonly Bindable<int> configuredAccent;

        public InterfaceStyleManager(OsuConfigManager config)
        {
            Style = config.Get<InterfaceStyleOption>(OsuSetting.InterfaceStyle);

            configuredAccent = config.GetBindable<int>(OsuSetting.InterfaceStyleAccent);
            configuredAccent.BindValueChanged(e => accent.Value = e.NewValue >= 0 && e.NewValue <= (int)GlassAccent.Purple
                ? (GlassAccent)e.NewValue
                : GlassAccent.Green, true);
        }

        public void CycleAccent() => configuredAccent.Value = ((int)accent.Value + 1) % ((int)GlassAccent.Purple + 1);
    }
}
