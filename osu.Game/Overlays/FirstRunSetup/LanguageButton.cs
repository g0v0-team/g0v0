// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    public partial class LanguageButton : OsuClickableContainer
    {
        public readonly Language Language;

        private Box backgroundBox = null!;
        private OsuSpriteText text = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private bool selected;

        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value)
                    return;

                selected = value;

                if (IsLoaded)
                    updateState();
            }
        }

        public LanguageButton(Language language)
        {
            Language = language;

            Size = new Vector2(160, 48);
            Masking = true;
            CornerRadius = 10;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddRange(new Drawable[]
            {
                backgroundBox = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Alpha = 0,
                    Colour = colourProvider.Background5,
                },
                text = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Colour = colourProvider.Light1,
                    Text = Language.GetDescription(),
                }
            });
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            updateState();
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (!selected)
                updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            if (!selected)
                updateState();
            base.OnHoverLost(e);
        }

        private void updateState()
        {
            if (selected)
            {
                const double selected_duration = 400;

                backgroundBox.FadeTo(1, selected_duration, Easing.OutQuint);
                backgroundBox.FadeColour(colourProvider.Background2, selected_duration, Easing.OutQuint);
                text.FadeColour(colourProvider.Content1, selected_duration, Easing.OutQuint);
            }
            else
            {
                const double duration = 300;

                backgroundBox.FadeTo(IsHovered ? 1 : 0, duration, Easing.OutQuint);
                backgroundBox.FadeColour(colourProvider.Background5, duration, Easing.OutQuint);
                text.FadeColour(colourProvider.Light1, duration, Easing.OutQuint);
            }
        }
    }
}
