// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Configuration;
using osu.Game.Localisation.SkinComponents;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Skinning;
using osuTK;

namespace osu.Game.Screens.RankingV2.Legacy
{
    /// <summary>
    /// Mod icons on the ranking screen: the skin's selection-mod-* textures, the first centred on this component's right edge
    /// and each next one 20 units further left, drawn over the previous ones. They pop in half a second apart and stay.
    /// </summary>
    /// <seealso href="https://github.com/peppy/osu-the legacy client-reference/blob/6b3838c41c4b8005cadf7db0b503ae967776d9f9/the game/GameModes/Ranking/#L518-L557"/>
    public partial class LegacyRankingModDisplay : CompositeDrawable, ISerialisableDrawable, IAnimatableSkinnable
    {
        private const float step = 20 * LegacySkin.STABLE_MAGIC_SCALE_FACTOR;

        public bool CanBeScaled(Axes axes) => axes == Axes.Both;

        [Resolved]
        private IBindable<IScoreInfo> score { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> scoreMods { get; set; } = null!;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private SkinManager? skins { get; set; }

        [Resolved]
        private DefaultLegacySkin? defaultClassicSkin { get; set; }

        private readonly IBindable<IReadOnlyList<Mod>> mods = new Bindable<IReadOnlyList<Mod>>(Array.Empty<Mod>());

        private readonly List<Sprite> icons = new List<Sprite>();

        protected override void LoadComplete()
        {
            base.LoadComplete();

            mods.BindTo(scoreMods);
            mods.BindValueChanged(_ => Scheduler.AddOnce(updateIcons), true);
            skin.SourceChanged += onSkinChanged;
        }

        private void onSkinChanged() => Scheduler.AddOnce(updateIcons);

        private void updateIcons()
        {
            ClearInternal();
            icons.Clear();

            // The legacy client steps through its Mods flags in order, skipping double time under nightcore and sudden death under perfect.
            var textures = LegacyModDisplay.OrderedForDisplay(mods.Value, score.Value?.Ruleset.CreateInstance())
                                           .Select(getTexture)
                                           .OfType<Texture>()
                                           .ToList();

            float iconWidth = textures.Count == 0 ? 0 : textures.Max(t => t.DisplayWidth);
            float iconHeight = textures.Count == 0 ? 0 : textures.Max(t => t.DisplayHeight);

            // the first icon is centred on the right edge; the icons reach half an icon past it.
            Size = new Vector2(textures.Count == 0 ? 0 : (textures.Count - 1) * step + iconWidth / 2, iconHeight);

            for (int i = 0; i < textures.Count; i++)
            {
                var icon = new Sprite
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.Centre,
                    X = -i * step,
                    Texture = textures[i],
                    // later icons go over the earlier ones.
                    Depth = -i,
                };

                icons.Add(icon);
                AddInternal(icon);
            }
        }

        private Texture? getTexture(Mod mod)
        {
            string name = $@"selection-mod-{LegacyModDisplay.StableName(mod)}";
            return skin.GetStableTexture(name) ?? (skins?.DefaultClassicSkin ?? defaultClassicSkin)?.GetStableTexture(name);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (skin.IsNotNull())
                skin.SourceChanged -= onSkinChanged;
        }

        #region ISerialisableDrawable

        public bool UsesFixedAnchor { get; set; }

        #endregion

        #region IAnimatableSkinnable

        [SettingSource(typeof(SkinnableComponentStrings), nameof(SkinnableComponentStrings.AnimationSequence))]
        public BindableInt GroupNumber { get; } = new BindableInt
        {
            MinValue = 0,
            MaxValue = 10,
        };

        int IAnimatableSkinnable.GroupNumber => GroupNumber.Value;

        public double StartAnimating(double startTime)
        {
            FinishAnimating();

            for (int i = 0; i < icons.Count; i++)
            {
                var icon = icons[i];

                icon.ScaleTo(2).FadeOut();

                // https://github.com/peppy/osu-the legacy client-reference/blob/6b3838c41c4b8005cadf7db0b503ae967776d9f9/the game/GameModes/Ranking/#L532-L539
                using (BeginAbsoluteSequence(startTime + i * 500))
                    icon.ScaleTo(1, 400, Easing.Out).FadeIn(400, Easing.Out);
            }

            // The legacy client starts them with the screen, alongside everything else.
            return startTime;
        }

        public void FinishAnimating()
        {
            foreach (var icon in icons)
                icon.FinishTransforms();
        }

        #endregion
    }
}
