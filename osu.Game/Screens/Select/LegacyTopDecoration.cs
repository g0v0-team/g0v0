// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.
// Ported from ShikkesoraSIM/torii-osu, commit 8d7f1f25b737263dd140bbe59b0d51b999a7fc24.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Rulesets;
using osu.Game.Skinning;
using osu.Game.Skinning.Select;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// Some skins use the mode icon as a full-size header anchored to the footer's mode button.
    /// </summary>
    public partial class LegacyTopDecoration : CompositeDrawable
    {
        // the mode button's x from the footer (LegacyFooter.ButtonsX), and the mode icon's offset from it.
        private const float icon_offset_x = 57.6f / 2 * 1.6f;

        [Resolved]
        private ISkinSource skin { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        private Sprite icon = null!;

        internal bool HasArtwork => icon.Texture != null;

        [BackgroundDependencyLoader]
        private void load()
        {
            RelativeSizeAxes = Axes.Both;
            InternalChild = icon = new Sprite
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.Centre,
                Y = -35 * 1.6f,
            };
        }

        protected override void Update()
        {
            base.Update();
            float buttonCentre = LegacyFooter.ButtonsX(DrawWidth) + icon_offset_x;
            // A full-width header's filters follow the right edge on narrower displays.
            icon.X = icon.DrawWidth >= DrawWidth && icon.DrawHeight >= DrawHeight
                ? Math.Min(buttonCentre, DrawWidth - icon.DrawWidth / 2)
                : buttonCentre;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            skin.SourceChanged += updateTextures;
            ruleset.BindValueChanged(_ => updateTextures(), true);
        }

        private void updateTextures()
        {
            var texture = skin.GetStableTexture($@"mode-{ruleset.Value.ShortName}-small");
            icon.Texture = texture != null && LegacyFooterButton.IsDecoration(texture) ? texture : null;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skin.IsNotNull())
                skin.SourceChanged -= updateTextures;

            base.Dispose(isDisposing);
        }
    }
}
