// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    internal partial class GlassDropdown<T> : OsuDropdown<T>
    {
        protected override DropdownHeader CreateHeader() => new GlassDropdownHeader();

        protected override DropdownMenu CreateMenu() => new GlassDropdownMenu();

        private partial class GlassDropdownHeader : DropdownHeader
        {
            private readonly GlassMarquee text;

            protected override LocalisableString Label
            {
                get => text.Text;
                set => text.Text = value;
            }

            public GlassDropdownHeader()
            {
                AutoSizeAxes = Axes.None;
                Height = 32;
                CornerRadius = GlassMetrics.RADIUS_CONTROL;
                BackgroundColour = GlassTheme.SURFACE_SOLID;
                BackgroundColourHover = GlassTheme.CYAN_LIGHT;
                Foreground.Children =
                [
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 8, Right = 20 },
                        Child = text = new GlassMarquee
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            TextSize = 13,
                        },
                    },
                    new SpriteIcon
                    {
                        Icon = FontAwesome.Solid.ChevronDown,
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        Size = new Vector2(10),
                        X = -6,
                        Colour = GlassTheme.INK_SECONDARY,
                    },
                ];
            }

            protected override DropdownSearchBar CreateSearchBar() => new GlassDropdownSearchBar();

            private partial class GlassDropdownSearchBar : DropdownSearchBar
            {
                protected override void PopIn() => this.FadeIn(150, Easing.OutQuint);

                protected override void PopOut() => this.FadeOut(150, Easing.OutQuint);

                protected override TextBox CreateTextBox() => new GlassSearchTextBox
                {
                    PlaceholderText = osu.Game.Resources.Localisation.Web.HomeStrings.SearchPlaceholder,
                    FontSize = 13,
                };
            }
        }

        private partial class GlassDropdownMenu : OsuDropdownMenu
        {
            protected override void LoadComplete()
            {
                base.LoadComplete();
                BackgroundColour = GlassTheme.SURFACE_SOLID;
            }

            protected override DrawableDropdownMenuItem CreateDrawableDropdownMenuItem(MenuItem item) => new GlassDropdownItem(item);

            private partial class GlassDropdownItem : DrawableDropdownMenuItem
            {
                public GlassDropdownItem(MenuItem item)
                    : base(item)
                {
                    Foreground.Padding = new MarginPadding { Horizontal = 10, Vertical = 5 };
                    BackgroundColour = GlassTheme.SURFACE_SOLID;
                    BackgroundColourHover = GlassTheme.CYAN_LIGHT;
                    BackgroundColourSelected = GlassTheme.CYAN;
                }

                protected override Drawable CreateContent() => new OsuSpriteText
                {
                    Font = GlassTheme.Font(13),
                    Colour = GlassTheme.INK,
                    Shadow = false,
                };
            }
        }
    }
}
