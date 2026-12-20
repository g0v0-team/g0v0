// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Overlays.InterfaceStyle;
using osu.Game.Overlays.InterfaceStyle.Components;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Ranking.Statistics;
using osu.Game.Screens.RankingV2;
using osu.Game.Utils;
using osuTK;

namespace osu.Game.Screens.Ranking
{
    internal partial class GlassResultsDisplay : CompositeDrawable, IResultsDisplay
    {
        [Resolved]
        private IResultsScreenV2 results { get; set; } = null!;

        private Container layout = null!;
        private Container details = null!;
        private StatisticsPanel statistics = null!;
        private V2ResultsScoreButton? rankings;
        private readonly Bindable<ScoreInfo?> score = new Bindable<ScoreInfo?>();

        public GlassResultsDisplay()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                new GlassBackgroundWash(),
                layout = new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 88, Horizontal = 30, Bottom = 78 } },
                new GlassHeader
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.46f,
                    Position = new Vector2(25, 18),
                    Title = SkinEditorStrings.Results,
                    BackAction = results.Back,
                },
            };
            ((IBindable<ScoreInfo?>)score).BindTo(results.SelectedScore);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            score.BindValueChanged(e => showScore(e.NewValue), true);
        }

        private void showScore(ScoreInfo? selected)
        {
            layout.Clear();
            if (selected == null)
                return;

            var summary = new GlassRail { Title = ResultsScreenStrings.ScoreOverview, Skewed = true };
            var beatmap = new GlassRail { Title = SongSelectStrings.Details, Skewed = true };
            var timing = new GlassRail { Title = ResultsScreenStrings.TimingDistributionGraphPanelHeader, Skewed = true };
            var grade = new GlassPanel
            {
                Size = new Vector2(106),
                SurfaceColour = OsuColour.ForRank(selected.Rank),
            };
            grade.Content.Add(new OsuSpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Font = GlassTheme.Font(64, FontWeight.Bold),
                Text = selected.Rank switch { ScoreRank.X or ScoreRank.XH => "SS", ScoreRank.SH => "S", _ => selected.Rank.ToString() },
                Colour = GlassTheme.INK,
                Shadow = false,
            });
            summary.Content.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Padding = new MarginPadding(12),
                Children = new Drawable[]
                {
                    grade,
                    new GlassMarquee { Text = selected.User.Username, TextSize = 20 },
                    value(BeatmapLeaderboardWedgeStrings.Score, $@"{selected.TotalScore:N0}", 34),
                    value(BeatmapLeaderboardWedgeStrings.Accuracy, selected.Accuracy.FormatAccuracy()),
                    value(BeatmapLeaderboardWedgeStrings.MaxCombo, $@"{selected.MaxCombo:N0}x"),
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(8),
                        Children = selected.GetStatisticsForDisplay().Where(s => s.Result.IsBasic()).Select(s => new GlassChip
                        {
                            Text = LocalisableString.Interpolate($@"{s.DisplayName} · {s.Count:N0}"),
                            Style = s.Result == HitResult.Miss ? GlassChipStyle.Danger : GlassChipStyle.Neutral,
                        }).ToArray(),
                    },
                    new ModDisplay { Current = new Bindable<IReadOnlyList<Mod>>(selected.Mods) },
                },
            });

            if (selected.BeatmapInfo is { } info)
            {
                var metadata = info.Metadata;
                beatmap.Content.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        new GlassMarquee { Text = new RomanisableString(metadata.TitleUnicode, metadata.Title), TextSize = 20 },
                        new GlassMarquee { Text = new RomanisableString(metadata.ArtistUnicode, metadata.Artist), TextColour = GlassTheme.INK_SECONDARY },
                        new GlassMarquee { Text = info.DifficultyName, TextColour = GlassTheme.CYAN_DARK },
                    },
                });
            }

            if (selected.HitEvents.Count > 0)
                timing.Content.Add(new HitEventTimingDistributionGraph(selected.HitEvents) { RelativeSizeAxes = Axes.Both });

            var metrics = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = 20 },
                RowDimensions = new[] { new Dimension(GridSizeMode.Absolute, 120), new Dimension() },
                Content = new[] { new Drawable[] { beatmap }, new Drawable[] { timing } },
            };
            rankings = new V2ResultsScoreButton(() => results.Scores.OrderByTotalScore(), results.SelectScore, () => score.Value)
            {
                Size = new Vector2(118, 40),
                Child = new GlassButton
                {
                    RelativeSizeAxes = Axes.Both,
                    Text = SongSelectStrings.Ranking,
                    Style = GlassButtonStyle.Secondary,
                },
            };
            layout.AddRange(new Drawable[]
            {
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Content = new[] { new Drawable[] { summary, metrics } },
                },
                details = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Alpha = 0,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = GlassTheme.SURFACE_SOLID },
                        new OsuScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = statistics = new StatisticsPanel(embedded: true)
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Score = { Value = selected },
                                AchievedScore = results.IsLocalPlay ? results.PlayedScore : null,
                            },
                        },
                    },
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    Y = 60,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(10, 0),
                    Children = new Drawable[]
                    {
                        rankings,
                        new GlassButton { Width = 148, Text = CommonStrings.Details, Style = GlassButtonStyle.Secondary, Action = () => OnSelect() },
                        new GlassButton { Width = 138, Text = GameplayMenuOverlayStrings.Retry, Style = GlassButtonStyle.Secondary, Action = results.Retry, Alpha = results.AllowRetry.Value ? 1 : 0 },
                        new GlassButton { Width = 188, Text = SongSelectStrings.WatchReplay, Icon = FontAwesome.Solid.Play, Skewed = true, Action = results.WatchReplay, Alpha = results.AllowWatchingReplay.Value ? 1 : 0 },
                    },
                },
            });

            grade.ScaleTo(1.6f).FadeOut().Delay(200).FadeIn(240).ScaleTo(0.96f, 360, Easing.OutQuint).Then().ScaleTo(1, 240, Easing.OutQuint);
            beatmap.MoveToY(10).FadeOut().Delay(310).MoveToY(0, 400, Easing.OutQuint).FadeIn(400, Easing.OutQuint);
            timing.MoveToY(10).FadeOut().Delay(480).MoveToY(0, 400, Easing.OutQuint).FadeIn(400, Easing.OutQuint);
        }

        private static Drawable value(LocalisableString caption, LocalisableString text, float size = 18) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Children = new Drawable[]
            {
                new GlassMarquee { Text = caption, TextSize = 12, TextColour = GlassTheme.INK_SECONDARY },
                new OsuSpriteText { Text = text, Font = GlassTheme.NumericFont(size, FontWeight.Bold), Colour = GlassTheme.INK, Shadow = false },
            },
        };

        public bool OnSelect()
        {
            if (score.Value == null)
                return false;

            if (OnBack())
                return true;

            details.FadeIn(220, Easing.OutQuint);
            statistics.Show();
            return true;
        }

        public bool OnBack()
        {
            if (rankings?.ClosePopover() == true)
                return true;

            if (statistics?.State.Value != Visibility.Visible)
                return false;

            statistics.Hide();
            details.FadeOut(180, Easing.OutQuint);
            return true;
        }
    }
}
