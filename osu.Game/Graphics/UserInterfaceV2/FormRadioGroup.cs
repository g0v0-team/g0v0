// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.IEnumerableExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Graphics.UserInterfaceV2
{
    /// <summary>
    /// A form control offering a set of options of which exactly one can be selected at a time.
    /// </summary>
    public partial class FormRadioGroup<T> : CompositeDrawable, IHasCurrentValue<T>, IFormControl
    {
        private const float option_spacing = 4;

        /// <summary>
        /// The title shown in the header. Required.
        /// </summary>
        public required LocalisableString Title { get; init; }

        /// <summary>
        /// An optional description shown below the header title.
        /// </summary>
        public LocalisableString Description { get; init; }

        /// <summary>
        /// Whether the header (title and description) should be displayed.
        /// </summary>
        public bool ShowHeader { get; init; } = true;

        /// <summary>
        /// The options offered by this control, in display order.
        /// </summary>
        public IEnumerable<FormRadioOption<T>> Items { get; init; } = Array.Empty<FormRadioOption<T>>();

        private readonly BindableWithCurrent<T> current = new BindableWithCurrent<T>();

        public Bindable<T> Current
        {
            get => current.Current;
            set => current.Current = value;
        }

        private FormRadioOption<T>[] optionItems = Array.Empty<FormRadioOption<T>>();
        private OsuTextFlowContainer? titleText;
        private OsuTextFlowContainer? descriptionText;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public FormRadioGroup()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            optionItems = Items.ToArray();

            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
            };

            if (ShowHeader)
            {
                content.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 3),
                    Children = new Drawable[]
                    {
                        titleText = new OsuTextFlowContainer(t => t.Font = OsuFont.UI.With(size: 16, weight: FontWeight.SemiBold))
                        {
                            Text = Title,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                        },
                        descriptionText = new OsuTextFlowContainer(t => t.Font = OsuFont.Default.With(size: 13))
                        {
                            Text = Description,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                        },
                    },
                });
            }

            if (optionItems.Length > 0)
            {
                content.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, option_spacing),
                    ChildrenEnumerable = optionItems,
                });
            }

            foreach (var item in optionItems)
                item.Action = () => Current.Value = item.Value;

            InternalChild = content;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            colourProvider.ColoursChanged += updateState;
            Current.BindValueChanged(_ =>
            {
                updateSelection();
                ValueChanged?.Invoke();
            }, true);
            Current.BindDisabledChanged(_ => updateState(), true);
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isDisposing && LoadState >= LoadState.Ready)
                colourProvider.ColoursChanged -= updateState;

            base.Dispose(isDisposing);
        }

        private void updateSelection()
        {
            foreach (var item in optionItems)
                item.Selected = EqualityComparer<T>.Default.Equals(Current.Value, item.Value);
        }

        private void updateState()
        {
            titleText?.Colour = Current.Disabled ? colourProvider.Background1 : colourProvider.Content2;
            descriptionText?.Colour = Current.Disabled ? colourProvider.Background2 : colourProvider.Light3;

            foreach (var item in optionItems)
                item.Enabled.Value = !Current.Disabled;
        }

        public IEnumerable<LocalisableString> FilterTerms => Title.Yield().Concat(optionItems.Select(item => item.Title));

        public event Action? ValueChanged;

        public bool IsDefault => Current.IsDefault;

        public void SetDefault() => Current.SetDefault();

        public bool IsDisabled => Current.Disabled;

        public float MainDrawHeight => DrawHeight;
    }
}
