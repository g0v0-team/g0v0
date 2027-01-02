// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Lines;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osuTK;
using static osu.Game.Rulesets.Osu.Statistics.PerformanceTimeline;

namespace osu.Game.Rulesets.Osu.Statistics
{
    internal partial class PerformanceTimelineChart : Container
    {
        private readonly ScoreInfo score;
        private readonly IBeatmap beatmap;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();

        public PerformanceTimelineChart(ScoreInfo score, IBeatmap beatmap)
        {
            this.score = score.DeepClone();
            this.beatmap = beatmap;
            RelativeSizeAxes = Axes.X;
            Height = 87;
        }

        [BackgroundDependencyLoader]
        private void load(BeatmapDifficultyCache cache)
        {
            var spinner = new LoadingSpinner(true) { Anchor = Anchor.Centre, Origin = Anchor.Centre };
            Child = spinner;
            spinner.Show();
            _ = loadSamples(cache, cancellation.Token);
        }

        private async Task loadSamples(BeatmapDifficultyCache cache, CancellationToken token)
        {
            try
            {
                var difficulty = await cache.GetTimedDifficultyAttributesAsync(new GameplayWorkingBeatmap(beatmap), new OsuRuleset(), score.Mods, token).ConfigureAwait(false);
                var samples = await Task.Run(() => Calculate(score, beatmap, difficulty, token), token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();

                if (samples.Count > 1 && samples[^1].Time > samples[0].Time)
                {
                    Schedule(() => Child = new Graph(samples));
                    return;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not calculate the performance timeline.");
            }

            Schedule(() => Child = new OsuSpriteText { Anchor = Anchor.Centre, Origin = Anchor.Centre, Text = "—" });
        }

        protected override void Dispose(bool isDisposing)
        {
            cancellation.Cancel();
            base.Dispose(isDisposing);
        }

        internal partial class Graph : CompositeDrawable, IHasTooltip
        {
            private readonly List<Sample> samples;
            private readonly List<Sample> breaks;
            private readonly double duration;
            private readonly double axisMaximum;
            private readonly OsuSpriteText[] labels;
            private readonly Container plot;
            private readonly Container lines = new Container { RelativeSizeAxes = Axes.Both };
            private readonly Box guide = new Box { Origin = Anchor.TopCentre, Width = 1, Alpha = 0 };
            private readonly Circle cursor = new Circle { Origin = Anchor.Centre, Size = new Vector2(5), Alpha = 0 };
            private Vector2 plotSize;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public LocalisableString TooltipText { get; private set; }

            public Graph(List<Sample> samples)
            {
                this.samples = samples;
                breaks = samples.FindAll(s => s.Result.BreaksCombo());
                duration = samples[^1].Time - samples[0].Time;
                RelativeSizeAxes = Axes.Both;

                // Round the tick interval up, keeping all three labels integral even on low-PP plays.
                double peak = Math.Max(1, samples.Max(s => s.PP));
                double unit = Math.Max(1, Math.Pow(10, Math.Floor(Math.Log10(peak)) - 1));
                double interval = Math.Ceiling(peak / (2 * unit)) * unit;
                axisMaximum = interval * 2;
                labels = [tick($"{axisMaximum:0} PP"), tick($"{interval:0}"), tick("0")];
                AddRangeInternal(labels);
                AddInternal(plot = new Container { Children = [lines, guide, cursor] });
            }

            private static OsuSpriteText tick(string text) => new OsuSpriteText
            {
                Origin = Anchor.CentreRight,
                Text = text,
                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                Colour = OsuColour.Gray(0.7f)
            };

            private float xAt(Sample sample) => (float)((sample.Time - samples[0].Time) / duration) * plotSize.X;

            private float yAt(double pp) => (1 - (float)(pp / axisMaximum)) * plotSize.Y;

            protected override void Update()
            {
                base.Update();

                float axisWidth = labels[0].DrawWidth;
                var padding = new Vector2(axisWidth + 9, 7);
                var size = DrawSize - new Vector2(padding.X, padding.Y * 2);
                if (size == plotSize || size.X <= 0 || size.Y <= 0)
                    return;

                plot.Position = padding;
                plot.Size = plotSize = size;
                lines.Clear();
                guide.Height = size.Y;

                for (int i = 0; i < labels.Length; i++)
                {
                    float y = size.Y * i / (labels.Length - 1);
                    labels[i].Position = new Vector2(axisWidth, padding.Y + y);
                    lines.Add(new Box { Width = size.X, Height = 1, Y = y, Alpha = 0.09f });
                }

                Colour4 blue = colours.ForHitResult(HitResult.Great);
                var path = new SmoothPath { PathRadius = 1.55f, Colour = blue };
                foreach (var sample in samples)
                    path.AddVertex(new Vector2(xAt(sample), yAt(sample.PP)));

                path.OriginPosition = path.PositionInBoundingBox(Vector2.Zero);
                lines.Add(new AreaUnderCurve(path.Vertices)
                {
                    Size = size,
                    Colour = ColourInfo.GradientVertical(blue.Opacity(0.38f), blue.Opacity(0.04f))
                });
                lines.Add(path);

                // Limit overlapping markers to one per pixel, retaining all events for the tooltip.
                var columns = new HashSet<int>();
                foreach (var sample in breaks)
                {
                    float x = xAt(sample);
                    if (!columns.Add((int)x))
                        continue;

                    lines.Add(new SpriteIcon
                    {
                        Icon = FontAwesome.Solid.Times,
                        Origin = Anchor.Centre,
                        Position = new Vector2(x, yAt(sample.PP)),
                        Size = new Vector2(8.5f),
                        Colour = sample.IsSliderBreak ? colours.DarkOrange1 : colours.Red1,
                        Shadow = true
                    });
                }
            }

            private int upperBound(List<Sample> points, float x)
            {
                int left = 0;
                int right = points.Count;
                while (left < right)
                {
                    int mid = (left + right) / 2;
                    if (xAt(points[mid]) <= x)
                        left = mid + 1;
                    else
                        right = mid;
                }

                return left;
            }

            private Sample nearest(List<Sample> points, float x)
            {
                int i = upperBound(points, x);
                if (i == 0)
                    return points[0];

                return i == points.Count || x - xAt(points[i - 1]) <= xAt(points[i]) - x ? points[i - 1] : points[i];
            }

            protected override bool OnMouseMove(MouseMoveEvent e)
            {
                float x = e.MousePosition.X - plot.X;
                var sample = nearest(samples, x);
                if (breaks.Count > 0)
                {
                    var marker = nearest(breaks, x);
                    if (Math.Abs(xAt(marker) - x) <= 4)
                        sample = marker;
                }

                guide.X = xAt(sample);
                guide.Alpha = 0.55f;
                cursor.Position = new Vector2(guide.X, yAt(sample.PP));
                cursor.Alpha = sample.Result.BreaksCombo() ? 0 : 1;
                string result = sample.Result switch
                {
                    HitResult.Great => "300",
                    HitResult.Ok => "100",
                    HitResult.Meh => "50",
                    HitResult.LargeTickMiss or HitResult.ComboBreak => "Slider Break",
                    HitResult.SmallTickMiss => "Slider End Miss",
                    HitResult.SliderTailHit or HitResult.SmallTickHit => "Slider End",
                    HitResult.LargeTickHit => "Slider Tick",
                    _ => sample.Result.ToString()
                };
                TooltipText = LocalisableString.Interpolate($"{formatTime(sample.Time)}   {sample.PP:0} PP\n{result}   {sample.Combo}×");
                return base.OnMouseMove(e);
            }

            private static string formatTime(double time)
            {
                long ms = (long)Math.Max(0, time);
                return $"{ms / 60000}:{ms / 1000 % 60:00}.{ms % 1000:000}";
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                guide.Alpha = cursor.Alpha = 0;
                base.OnHoverLost(e);
            }
        }

        // Share the line's immutable vertices so the fill follows every abrupt change in PP.
        private partial class AreaUnderCurve : Box
        {
            private readonly IReadOnlyList<Vector2> vertices;

            public AreaUnderCurve(IReadOnlyList<Vector2> vertices)
            {
                this.vertices = vertices;
            }

            protected override DrawNode CreateDrawNode() => new AreaDrawNode(this, vertices);

            private class AreaDrawNode : SpriteDrawNode
            {
                private readonly IReadOnlyList<Vector2> vertices;

                public AreaDrawNode(AreaUnderCurve source, IReadOnlyList<Vector2> vertices)
                    : base(source)
                {
                    this.vertices = vertices;
                }

                protected override void Blit(IRenderer renderer)
                {
                    for (int i = 1; i < vertices.Count; i++)
                    {
                        var a = vertices[i - 1];
                        var b = vertices[i];
                        if (b.X <= a.X)
                            continue;

                        var quad = new Quad(a, b, new Vector2(a.X, DrawRectangle.Height), new Vector2(b.X, DrawRectangle.Height));
                        // Use a single gradient over the plot, including at steep jumps.
                        var colour = DrawColourInfo.Colour;
                        colour.TopLeft = DrawColourInfo.Colour.Interpolate(new Vector2(0, a.Y / DrawRectangle.Height));
                        colour.TopRight = DrawColourInfo.Colour.Interpolate(new Vector2(1, b.Y / DrawRectangle.Height));
                        renderer.DrawQuad(Texture, quad * DrawInfo.Matrix, colour);
                    }
                }
            }
        }
    }
}
