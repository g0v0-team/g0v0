// Copyright (c) ppy Pty Ltd <contact@ppy.sh> & GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE & LICENCE-OSU file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Scoring;
using osuTK;

namespace osu.Game.Screens.Ranking.Statistics
{
    public partial class PerformanceBreakdownChart : Container
    {
        private const double full_combo_miss_threshold = 3;

        private readonly ScoreInfo score;

        private readonly LoadingSpinner spinner = new LoadingSpinner(true)
        {
            Origin = Anchor.Centre,
            Anchor = Anchor.Centre
        };

        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        public PerformanceBreakdownChart(ScoreInfo score)
        {
            this.score = score.Detach();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Child = spinner;
            spinner.Show();

            _ = computePerformance(cancellationTokenSource.Token);
        }

        private async Task computePerformance(CancellationToken token)
        {
            try
            {
                var calculator = ModSpecificCalculation.CreatePerformanceCalculator(score.Ruleset.CreateInstance());
                if (calculator == null)
                    return;

                var stars = await difficultyCache.GetDifficultyAsync(score.BeatmapInfo!, score.Ruleset, score.Mods, token).ConfigureAwait(false);
                if (stars?.DifficultyAttributes is not { } difficulty)
                    return;

                var actual = await calculator.CalculateAsync(score, difficulty, token).ConfigureAwait(false);
                PerformanceAttributes? target = null;

                if (actual is IHasEffectiveMissCount { EffectiveMissCount: >= full_combo_miss_threshold }
                    && FullComboScoreInfo.Create(score) is { } fullCombo)
                {
                    var estimate = await calculator.CalculateAsync(fullCombo, difficulty, token).ConfigureAwait(false);
                    if (estimate.Total > 0 && double.IsFinite(estimate.Total))
                        target = estimate;
                }

                bool comparingToFC = target != null;
                target ??= PerfectScoreInfo.Create(score) is { } perfectScore
                    ? await calculator.CalculateAsync(perfectScore, difficulty, token).ConfigureAwait(false)
                    : stars.Value.PerformanceAttributes;

                if (target == null)
                    return;

                token.ThrowIfCancellationRequested();
                Schedule(() =>
                {
                    var bar = new PerformanceBar(actual, target, score.PP, comparingToFC);
                    Add(bar);
                    bar.FadeInFromZero(200);
                });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not calculate performance breakdown.");
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    Schedule(spinner.Hide);
            }
        }

        internal partial class PerformanceBar : Container
        {
            private const float bar_height = 24;

            private readonly Track chart;
            private readonly OsuClickableContainer headline;
            private bool labelled;
            private readonly List<Segment> segments = new List<Segment>();
            private readonly PerformanceAttributes performance;
            private readonly PerformanceAttributes target;
            private readonly string targetLabel;
            private float lastWidth = -1;
            private float lastFillWidth = -1;

            public PerformanceBar(PerformanceAttributes performance, PerformanceAttributes target, double? original, bool comparingToFC = false)
            {
                this.performance = performance;
                this.target = target;
                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;

                // Keep the bar and achieved PP in sync even if the stored score predates a PP change.
                double total = original is double pp && double.IsFinite(pp) ? pp : performance.Total;
                double ratio = target.Total > 0 ? total / target.Total : 0;
                targetLabel = comparingToFC ? "FC" : "SS";

                Add(headline = new OsuClickableContainer
                {
                    AutoSizeAxes = Axes.Both,
                    TooltipText = ResultsScreenStrings.ToggleBreakdownStyle,
                    Action = toggleStyle,
                    Child = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Children =
                        [
                            headlineText(roundPP(total).ToLocalisableString(), 60),
                            headlineText(@"PP", 32, 6),
                            headlineText(target.Total > 0 ? LocalisableString.Interpolate($"/ {roundPP(target.Total)} {targetLabel} [{ratio:0%}]") : default, 20, 9),
                        ]
                    }
                });

                Add(chart = new Track((float)Math.Clamp(ratio, 0, 1)));
            }

            private void toggleStyle()
            {
                if (!segments.Any(s => s.Value > 0))
                    return;

                labelled = !labelled;
                lastWidth = lastFillWidth = -1;
                chart.SetLabelled(labelled);
                foreach (var segment in segments)
                    segment.SetLabelled(labelled);
            }

            private static double roundPP(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

            private static OsuSpriteText headlineText(LocalisableString text, float size, float bottom = 0) => new OsuSpriteText
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Margin = new MarginPadding { Bottom = bottom },
                Text = text,
                Font = OsuFont.GetFont(size: size, weight: FontWeight.Black),
            };

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                (Colour4 start, Colour4 end)[] gradients =
                [
                    (colours.Lime1, colours.Lime0),
                    (colours.PinkLight, colours.Purple0),
                    (colours.YellowLight, colours.Orange1),
                    (colours.Red0, colours.Red1),
                    (colours.Sky, colours.Cyan),
                ];
                var values = new List<object>();
                var targetValues = target.GetAttributesForDisplay().ToDictionary(a => a.PropertyName, a => a.Value);

                foreach (var attribute in performance.GetAttributesForDisplay())
                {
                    if (attribute.PropertyName == nameof(PerformanceAttributes.Total) || attribute.IsBeatmapConstant)
                        continue;

                    double targetValue = targetValues.GetValueOrDefault(attribute.PropertyName);
                    if (targetValue <= 0 || !double.IsFinite(targetValue) || !double.IsFinite(attribute.Value))
                        continue;

                    if (attribute.IsMultiplier)
                    {
                        values.Add(LocalisableString.Interpolate($"{attribute.DisplayName}  {attribute.Value:0.###}×"));
                        continue;
                    }

                    string colourKey = attribute.PropertyName == "Difficulty" ? "Speed" : attribute.PropertyName;
                    var (start, end) = colourKey == "Flashlight"
                        ? (Colour4.FromHex("#DFDFDF"), Colour4.FromHex("#AAAAAA"))
                        : gradients[gradientIndex(colourKey, gradients.Length)];
                    var segment = new Segment(attribute, targetValue, targetLabel, start, end, colours.GreyCarmineDarker);
                    segments.Add(segment);
                    values.Add(segment.Description);
                }

                chart.TooltipText = LocalisableString.Join("\n", values.ToArray());

                if (segments.All(s => s.Value == 0))
                    chart.Fill.Add(new Box { RelativeSizeAxes = Axes.Both, Colour = ColourInfo.GradientHorizontal(colours.Sky, colours.Cyan) });

                // The rounded end of each segment overlaps the start of the next.
                for (int i = segments.Count - 1; i >= 0; i--)
                    chart.Fill.Add(segments[i]);
            }

            private static int gradientIndex(string propertyName, int count)
            {
                // Use a stable djb2 hash of the internal name. String.GetHashCode() varies between processes.
                uint hash = 5381;

                foreach (char c in propertyName)
                    hash = unchecked(hash * 33 + c);

                return (int)((hash >> 8) % count);
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();

                if (lastWidth != DrawWidth)
                {
                    lastWidth = DrawWidth;
                    headline.Scale = new Vector2(Math.Clamp(DrawWidth / Math.Max(1, headline.Width), 0.01f, labelled ? 44f / 60 : 1));
                    chart.Y = headline.Height * headline.Scale.Y + 3;
                }

                float width = chart.Fill.DrawWidth;
                if (lastFillWidth == width)
                    return;

                lastFillWidth = width;

                // FC or SS sets the overall fill. Components don't sum to the total PP, so use their own sum for the shares.
                double sum = segments.Sum(s => s.Value);
                float gap = labelled ? 5 : 0;
                width = Math.Max(0, width - gap * Math.Max(0, segments.Count(s => s.Value > 0) - 1));
                if (labelled)
                {
                    float natural = segments.Where(s => s.Value > 0).Sum(s => s.Caption.Width);
                    float scale = Math.Clamp(width / Math.Max(1, natural), 0.01f, 1);
                    foreach (var segment in segments)
                        segment.Caption.Scale = new Vector2(scale);
                }

                float minimum = segments.Sum(s => s.MinimumWidth);
                bool inline = width + 0.01f >= minimum && sum > 0;

                // Keep tiny values legible by taking space from segments with room to spare.
                float spare = 0;
                foreach (var segment in segments)
                {
                    segment.Width = sum > 0 ? (float)(width * segment.Value / sum) : 0;
                    spare += Math.Max(0, segment.Width - segment.MinimumWidth);
                }

                float x = 0;
                foreach (var segment in segments)
                {
                    if (inline && spare > 0)
                        segment.Width = segment.MinimumWidth + Math.Max(0, segment.Width - segment.MinimumWidth) * (width - minimum) / spare;

                    segment.X = x;
                    segment.Background.Width = segment.Width + (labelled ? 0 : Math.Min(x, bar_height));
                    segment.Background.Alpha = segment.Width > 0 ? 1 : 0;
                    segment.Label.Alpha = !labelled && inline && segment.Width > 0 ? 1 : 0;
                    segment.Caption.Alpha = labelled && segment.Width > 0 && segment.Caption.Scale.X >= 0.65f ? 1 : 0;
                    segment.TooltipText = inline && segments.Count > 1 ? segment.Description : chart.TooltipText;
                    if (segment.Width > 0)
                        x += segment.Width + gap;
                }
            }

            internal partial class Track : Container, IHasTooltip
            {
                public LocalisableString TooltipText { get; set; }
                public Container Fill { get; }

                private readonly float ratio;
                private readonly Box background;
                private bool expanded;
                private bool alternateExpanded = true;

                public void SetLabelled(bool labelled)
                {
                    (expanded, alternateExpanded) = (alternateExpanded, expanded);
                    background.Alpha = labelled ? 0 : 1;
                    Height = labelled ? 40 : bar_height;
                    CornerRadius = Fill.CornerRadius = labelled ? 0 : bar_height / 2;
                    Fill.ResizeWidthTo(expanded ? 1 : ratio);
                }

                public Track(float ratio)
                {
                    this.ratio = ratio;
                    RelativeSizeAxes = Axes.X;
                    Height = bar_height;
                    Masking = true;
                    CornerRadius = bar_height / 2;
                    Children =
                    [
                        background = new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.Cyan.Opacity(0.15f) },
                        Fill = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Width = ratio,
                            Masking = true,
                            CornerRadius = bar_height / 2,
                        }
                    ];
                }

                protected override bool OnClick(ClickEvent e) => true;

                protected override bool OnDoubleClick(DoubleClickEvent e)
                {
                    if (ratio is > 0 and < 1)
                    {
                        expanded = !expanded;
                        Fill.ResizeWidthTo(expanded ? 1 : ratio, 200, Easing.OutQuint);
                    }

                    return true;
                }
            }

            internal partial class Segment : Container, IHasTooltip
            {
                public LocalisableString TooltipText { get; set; }
                public LocalisableString Description { get; }
                public double Value { get; }
                public Circle Background { get; }
                public OsuSpriteText Label { get; }
                public FillFlowContainer Caption { get; }
                private readonly ColourInfo gradient;
                private bool labelled;
                public float MinimumWidth => Value <= 0 ? 0 : labelled ? Caption.Width * Caption.Scale.X : Label.DrawWidth + 14;

                public void SetLabelled(bool enabled)
                {
                    labelled = enabled;
                    Background.Height = enabled ? 6 : bar_height;
                    Background.Colour = enabled ? ColourInfo.SingleColour(gradient.Interpolate(new Vector2(0.5f))) : gradient;
                }

                private static OsuSpriteText captionText(string text) => new OsuSpriteText
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Text = text,
                    Font = OsuFont.MapleMono.With(size: 15),
                    Shadow = false
                };

                public Segment(PerformanceDisplayAttribute attribute, double targetValue, string targetLabel, Colour4 start, Colour4 end, Colour4 textColour)
                {
                    Name = attribute.DisplayName;
                    Value = Math.Max(0, attribute.Value);
                    string denominator = targetValue < 0.5 ? "<1" : roundPP(targetValue).ToString("0");
                    Description = LocalisableString.Interpolate($"{attribute.DisplayName}  {roundPP(Value)}pp / {denominator} {targetLabel}");

                    RelativeSizeAxes = Axes.Y;
                    Children =
                    [
                        Background = new Circle
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Height = bar_height,
                            Colour = gradient = ColourInfo.GradientHorizontal(start, end),
                        },
                        Caption = new FillFlowContainer
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Direction = FillDirection.Vertical,
                            AutoSizeAxes = Axes.Both,
                            Y = 10,
                            Alpha = 0,
                            Children =
                            [
                                captionText(attribute.PropertyName == "Flashlight" ? "Flashlight" : attribute.DisplayName),
                                captionText($"{roundPP(Value)}pp")
                            ]
                        },
                        Label = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            X = -7,
                            Shadow = false,
                            Colour = textColour,
                            Text = roundPP(Value).ToLocalisableString(),
                            Font = OsuFont.GetFont(size: 19, weight: FontWeight.Black),
                        }
                    ];
                }
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            cancellationTokenSource.Cancel();

            base.Dispose(isDisposing);
        }
    }
}
