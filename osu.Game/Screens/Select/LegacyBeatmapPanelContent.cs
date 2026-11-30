// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// What the legacy client song list item draws (BeatmapTreeItem): the skin's menu-button-background, the set's thumbnail on its
    /// left, the title over the artist and mapper, and the difficulty's rank, name and star row. Song select's difficulty panels and the
    /// multiplayer room's beatmap both draw it; each decides its colours and which parts show.
    /// </summary>
    public partial class LegacyBeatmapPanelContent : CompositeDrawable
    {
        // The legacy client draws menu-button-background (699 x 103) at its own size.
        public const float WIDTH = 699;
        public const float HEIGHT = 101;

        // BeatmapTreeItem.PopulateSprites: text starts 75 + 8 units in, or 75 + 25 while the item shows its rank (x1.6 to lazer units).
        public const float TEXT_INSET = 133;
        public const float RANK_TEXT_SHIFT = 17 * 1.6f;
        private const float rank_x = 79 * 1.6f;

        // Song list thumbnail (BeatmapTreeItem.PopulateSprites): the 160x120 "l" thumb at 1.425 * 0.5 scale, i.e. 71.25 x 53.4 the legacy client
        // units, 5.2 units in from the panel's left edge and 0.25 below its centre (x1.6 to lazer units).
        public const float THUMBNAIL_X = 5.2f * 1.6f;
        private const float thumbnail_y = 0.25f * 1.6f;
        public static readonly Vector2 THUMBNAIL_SIZE = new Vector2(114, 85.5f);

        public Sprite Background { get; private set; } = null!;
        public LegacyPanelThumbnail Thumbnail { get; private set; } = null!;

        /// <summary>
        /// Where a thumbnail from elsewhere (an online cover) goes, over the local one.
        /// </summary>
        public Container ThumbnailOverlay { get; private set; } = null!;

        public Container Metadata { get; private set; } = null!;
        public OsuSpriteText Title { get; private set; } = null!;
        public OsuSpriteText Artist { get; private set; } = null!;
        public Container Details { get; private set; } = null!;
        public Sprite Rank { get; private set; } = null!;
        public Container Difficulty { get; private set; } = null!;
        public OsuSpriteText DifficultyText { get; private set; } = null!;

        /// <summary>
        /// The skin's <c>SongSelectActiveText</c>, for the selected item.
        /// </summary>
        public Color4 ActiveText { get; private set; } = Color4.Black;

        /// <summary>
        /// The skin's <c>SongSelectInactiveText</c>, for the rest.
        /// </summary>
        public Color4 InactiveText { get; private set; } = Color4.White;

        /// <summary>
        /// The skin changed and its textures and colours were read again.
        /// </summary>
        public event Action? SkinRefreshed;

        private readonly List<Sprite> stars = new List<Sprite>();
        private readonly List<Sprite> starBackgrounds = new List<Sprite>();

        // the stars shown, -1 while hidden.
        private double displayedStars = -1;

        [Resolved]
        private ISkinSource skinSource { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        public LegacyBeatmapPanelContent()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren = new Drawable[]
            {
                Background = new Sprite
                {
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Stretch,
                },
                Thumbnail = new LegacyPanelThumbnail
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Position = new Vector2(THUMBNAIL_X, thumbnail_y),
                    Size = THUMBNAIL_SIZE,
                },
                ThumbnailOverlay = new Container
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Position = new Vector2(THUMBNAIL_X, thumbnail_y),
                    Size = THUMBNAIL_SIZE,
                    Masking = true,
                },
                Metadata = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        Title = createLabel(25.6f, FontWeight.Regular, -25.6f),
                        Artist = createLabel(19.2f, FontWeight.Regular, -6.4f),
                    },
                },
                Details = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        Rank = new Sprite
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            X = rank_x,
                        },
                        Difficulty = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                DifficultyText = createLabel(19.2f, FontWeight.Bold, 11.2f),
                                createStarRow(),
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            skinSource.SourceChanged += onSkinChanged;
            RefreshSkin();
        }

        private void onSkinChanged() => Scheduler.AddOnce(RefreshSkin);

        /// <summary>
        /// Reads the background, the star and the text colours from the skin.
        /// </summary>
        public void RefreshSkin()
        {
            if (!IsLoaded)
                return;

            Background.Texture = skinSource.GetStableTexture(@"menu-button-background") ?? skins.DefaultClassicSkin.GetStableTexture(@"menu-button-background");

            // the skin's SongSelectActiveText / SongSelectInactiveText (black and white by default).
            ActiveText = skinSource.GetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(@"SongSelectActiveText"))?.Value ?? Color4.Black;
            InactiveText = skinSource.GetConfig<SkinCustomColourLookup, Color4>(new SkinCustomColourLookup(@"SongSelectInactiveText"))?.Value ?? Color4.White;

            var texture = skinSource.GetStableTexture(@"star") ?? skins.DefaultClassicSkin.GetStableTexture(@"star");
            var size = texture == null ? Vector2.Zero : new Vector2(texture.DisplayWidth, texture.DisplayHeight) * 0.6f;

            for (int i = 0; i < stars.Count; i++)
            {
                foreach (var star in new[] { stars[i], starBackgrounds[i] })
                {
                    star.Texture = texture;
                    star.Size = size;
                    star.X = (i + 0.5f) * size.X;
                }
            }

            SkinRefreshed?.Invoke();
        }

        /// <summary>
        /// The skin's <c>ranking-{rank}-small</c>, or none.
        /// </summary>
        public void SetRank(string? rank)
        {
            var texture = rank == null ? null : skinSource.GetStableTexture($@"ranking-{rank}-small") ?? skins.DefaultClassicSkin.GetStableTexture($@"ranking-{rank}-small");
            Rank.Texture = texture;
            Rank.Size = texture == null ? Vector2.Zero : new Vector2(texture.DisplayWidth, texture.DisplayHeight);
        }

        /// <summary>
        /// Colours the filled stars as the difficulty's name.
        /// </summary>
        public void SetStarColour(Color4 colour)
        {
            foreach (var star in stars)
                star.Colour = colour;
        }

        private static OsuSpriteText createLabel(float size, FontWeight weight, float y) => new OsuSpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Position = new Vector2(TEXT_INSET, y),
            Font = LegacyFonts.Get(size, weight),
        };

        // the skin's star at 0.6 scale, ten in a row 18 units below the centre: dim additive copies at 0.35 behind, and the filled stars
        // scaled by how much of each star the rating covers (BeatmapTreeItem.UpdateSprites, UpdateStarDifficultyDisplay).
        private Container createStarRow()
        {
            var row = new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(TEXT_INSET, 28.8f),
            };

            for (int i = 0; i < 10; i++)
            {
                var background = createStar();
                background.Blending = BlendingParameters.Additive;
                background.Colour = new Color4(1f, 1f, 1f, 30f / 255);
                background.Scale = new Vector2(0.35f);
                starBackgrounds.Add(background);
                row.Add(background);

                var filled = createStar();
                filled.Scale = Vector2.Zero;
                stars.Add(filled);
                row.Add(filled);
            }

            return row;
        }

        private static Sprite createStar() => new Sprite
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.Centre,
        };

        /// <summary>
        /// Shows the next difficulty's stars from nothing.
        /// </summary>
        public void ResetStars() => displayedStars = -1;

        /// <summary>
        /// Scales the filled stars to the rating. Each star past the first grows a little more, and each one that changes eases out with a little
        /// overshoot 80ms after the one before it, from the lowest changed star up, or from the highest down (BeatmapTreeItem.UpdateStarDifficultyDisplay).
        /// </summary>
        /// <param name="starRating">the rating.</param>
        /// <param name="shown">whether the details show; the legacy client drops the star sprites while they are hidden, so they grow from nothing when shown again.</param>
        /// <param name="instant">whether to show the rating at once.</param>
        public void UpdateStars(double starRating, bool shown, bool instant)
        {
            if (!shown)
            {
                if (displayedStars >= 0)
                {
                    foreach (var star in stars)
                    {
                        star.ClearTransforms(targetMember: nameof(Scale));
                        star.Scale = Vector2.Zero;
                    }
                }

                displayedStars = -1;
                return;
            }

            double target = Math.Clamp(starRating, 0, 10);

            if (displayedStars == target)
                return;

            double previous = displayedStars;
            displayedStars = target;

            if (previous < 0)
            {
                foreach (var background in starBackgrounds)
                    background.FadeInFromZero(instant ? 0 : 600);
            }

            for (int i = 0; i < stars.Count; i++)
            {
                double fraction = target - i;
                // the filled star's scale on top of its 0.6 size: 0.6 for a whole star, at least half that for part of one.
                float scale = fraction <= 0 ? 0 : 0.6f * (float)Math.Max(0.5, Math.Min(1, fraction) + i * 0.04);
                var star = stars[i];

                star.ClearTransforms(targetMember: nameof(Scale));

                if (instant)
                {
                    star.Scale = new Vector2(scale);
                    continue;
                }

                int fromLowest = (int)Math.Floor(i - Math.Min(target, previous));
                int order = previous <= target ? fromLowest : (int)Math.Floor(previous - target) - fromLowest - 1;

                star.Delay(Math.Max(0, order * 80 + 50)).ScaleTo(scale, 500, Easing.OutBack);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            if (skinSource != null)
                skinSource.SourceChanged -= onSkinChanged;

            base.Dispose(isDisposing);
        }
    }
}
