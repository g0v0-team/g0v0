// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osuTK;

namespace osu.Game.Overlays.InterfaceStyle.Components
{
    /// <summary>
    /// A rounded header panel with an optional back button, title/subtitle and trailing content.
    /// </summary>
    public partial class GlassHeader : CompositeDrawable
    {
        public LocalisableString Title { get; set; } = string.Empty;

        public LocalisableString Subtitle { get; set; } = string.Empty;

        public Action? BackAction { get; set; }

        public Drawable? Trailing { get; set; }

        public float PanelRadius { get; set; } = GlassMetrics.RADIUS_PANEL;

        public MarginPadding ContentPadding { get; set; } = new MarginPadding { Horizontal = 14, Vertical = 8 };

        public GlassHeader()
        {
            Height = 56;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var backButton = new GlassIconButton
            {
                Icon = OsuIcon.Prev,
                Size = BackAction != null ? new Vector2(32) : Vector2.Zero,
                IconSize = 16,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Action = () => BackAction?.Invoke(),
                TooltipText = CommonStrings.Back,
                Alpha = BackAction != null ? 1 : 0,
            };

            var titleFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 1),
                Children = new Drawable[]
                {
                    new GlassMarquee
                    {
                        Text = Title,
                        TextSize = 19,
                    },
                    new GlassMarquee
                    {
                        Text = Subtitle,
                        TextSize = 12,
                        Weight = FontWeight.Medium,
                        TextColour = GlassTheme.INK_FAINT,
                        Alpha = string.IsNullOrEmpty(Subtitle.ToString()) ? 0 : 1,
                    },
                },
            };

            var grid = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                RowDimensions = new[]
                {
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        backButton,
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Left = BackAction != null ? 8 : 0 },
                            Child = titleFlow,
                        },
                        new Container
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Child = Trailing ?? Empty(),
                        },
                    },
                },
            };

            var panel = new GlassPanel
            {
                RelativeSizeAxes = Axes.Both,
                PanelRadius = PanelRadius,
                ContentPadding = ContentPadding,
            };
            panel.Content.Add(grid);
            InternalChild = panel;
        }
    }
}
