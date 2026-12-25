// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens.Footer;

namespace osu.Game.Screens.Manage
{
    /// <summary>
    /// The manage and sync screen: two installations side by side, with the means to inspect what they contain and to
    /// move content between them.
    /// </summary>
    public partial class ManageScreen : OsuScreen, IKeyBindingHandler<GlobalAction>, IKeyBindingHandler<PlatformAction>
    {
        public override LocalisableString Title => ManageScreenStrings.Title;

        public override bool HideOverlaysOnEnter => true;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        private readonly Bindable<ManageContentType> content = new Bindable<ManageContentType>();

        private readonly Box background;
        private readonly ManageSyncOverlay syncOverlay;

        private Box headerBackground = null!;
        private Box footerBackground = null!;
        private ProgressBar progressBar = null!;
        private ManageRowText statusText = null!;
        private MenuBarTabControl<ManageContentType> tabs = null!;
        private OsuMenuItem closeAllMenuItem = null!;
        private OsuMenuItem swapMenuItem = null!;
        private OsuMenuItem syncMenuItem = null!;
        private readonly SideMenuItems leftMenu;
        private readonly SideMenuItems rightMenu;
        private readonly ManagePane leftPane;
        private readonly ManagePane rightPane;
        private readonly ManageCentreBar centreBar;

        private CancellationTokenSource? transferCancellation;

        [Resolved(canBeNull: true)]
        private INotificationOverlay? notifications { get; set; }

        [Resolved(canBeNull: true)]
        private IDialogOverlay? dialogs { get; set; }

        public ManageScreen()
        {
            RelativeSizeAxes = Axes.Both;
            FooterContent.Value = ScreenFooterContent.None;

            AddInternal(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
            });

            leftMenu = new SideMenuItems(this, leftPane = new ManagePane());
            rightMenu = new SideMenuItems(this, rightPane = new ManagePane());

            leftPane.Sibling = rightPane;
            rightPane.Sibling = leftPane;

            var layout = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 40 },
                RowDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 30),
                },
                Content = new[]
                {
                    new Drawable?[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = new GridContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(),
                                    new Dimension(GridSizeMode.AutoSize),
                                    new Dimension(),
                                },
                                Content = new[]
                                {
                                    new Drawable?[]
                                    {
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Child = leftPane,
                                        },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Y,
                                            AutoSizeAxes = Axes.X,
                                            Child = centreBar = new ManageCentreBar(),
                                        },
                                        new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Child = rightPane,
                                        },
                                    },
                                },
                            },
                        },
                    },
                    new Drawable?[] { createFooter() },
                },
            };

            AddInternal(new PopoverContainer
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    layout,
                    // Overlaid after the layout so the menu bar's drop-downs render above (and take input before) the panes.
                    createHeader(),
                },
            });

            AddInternal(syncOverlay = new ManageSyncOverlay());
        }

        private Drawable createHeader()
        {
            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                Children = new Drawable[]
                {
                    headerBackground = new Box { RelativeSizeAxes = Axes.Both },
                    new ManageMenuBar
                    {
                        RelativeSizeAxes = Axes.Both,

                        Items = new[]
                        {
                            new MenuItem(CommonStrings.MenuBarFile)
                            {
                                Items = new OsuMenuItem[]
                                {
                                    swapMenuItem = new OsuMenuItem(ManageScreenStrings.SwapSides, MenuItemType.Standard, swapPanes),
                                    syncMenuItem = new OsuMenuItem(ManageScreenStrings.Sync, MenuItemType.Standard, openSyncPreview),
                                    closeAllMenuItem = new OsuMenuItem(ManageScreenStrings.CloseAll, MenuItemType.Standard, closeAllPanes),
                                    new OsuMenuItemSpacer(),
                                    // TODO: point this at the help documentation once it exists.
                                    new OsuMenuItem(ManageScreenStrings.Help, MenuItemType.Standard, () => { }) { Action = { Disabled = true } },
                                    new OsuMenuItem(CommonStrings.Exit, MenuItemType.Standard, this.Exit),
                                },
                            },
                            new MenuItem(ManageScreenStrings.MenuLeft)
                            {
                                Items = leftMenu.CreateItems(),
                            },
                            new MenuItem(ManageScreenStrings.MenuRight)
                            {
                                Items = rightMenu.CreateItems(),
                            },
                        },
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 20 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable?[]
                            {
                                new Container { RelativeSizeAxes = Axes.Both },
                                tabs = new MenuBarTabControl<ManageContentType>
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                },
                            },
                        },
                    },
                },
            };
        }

        private Drawable createFooter()
        {
            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    footerBackground = new Box { RelativeSizeAxes = Axes.Both },
                    statusText = new ManageRowText(ManageEntryRow.SECONDARY_TEXT_SIZE, dim: true)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Margin = new MarginPadding { Left = 20 },
                    },
                    progressBar = new ProgressBar(false)
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Height = 3,
                        Alpha = 0,
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            background.Colour = colourProvider.Background6;
            headerBackground.Colour = colourProvider.Background4;
            footerBackground.Colour = colourProvider.Background4;
            progressBar.FillColour = colourProvider.Highlight1;

            createMenus();

            content.BindValueChanged(category =>
            {
                if (transferCancellation != null)
                    return;

                leftPane.SetContent(category.NewValue);
                rightPane.SetContent(category.NewValue);
                updateTransferAvailability();
            }, true);

            tabs.Current.BindTo(content);

            centreBar.RightToLeft.BindValueChanged(_ => updateTransferAvailability(), true);
            centreBar.TransferRequested += mode => _ = transferAsync(activePane, mode);
            centreBar.DeleteRequested += () => confirmDeleteSelected(activePane);
            centreBar.SyncRequested += openSyncPreview;

            leftPane.ContentChanged += updateTransferAvailability;
            rightPane.ContentChanged += updateTransferAvailability;

            leftPane.StatusReported += reportStatus;
            rightPane.StatusReported += reportStatus;

            syncOverlay.ApplyRequested += selections => _ = applySyncAsync(selections);
        }

        private ManagePane activePane => centreBar.RightToLeft.Value ? rightPane : leftPane;

        private void createMenus()
        {
        }

        private void updateTransferAvailability()
        {
            ManageContentType category = content.Value;

            ManagePane source = centreBar.RightToLeft.Value ? rightPane : leftPane;
            ManagePane target = centreBar.RightToLeft.Value ? leftPane : rightPane;

            centreBar.CanTransfer.Value = transferCancellation == null
                                          && source.IsReady && target.IsReady
                                          && ManageInstance.SupportsTransfer(category)
                                          && source.Instance != null
                                          && target.Instance != null
                                          && target.Instance.SupportsWriting(category);
            centreBar.CanSync.Value = transferCancellation == null && leftPane.IsReady && rightPane.IsReady
                                      && ManageInstance.SupportsTransfer(category)
                                      && (leftPane.Instance?.SupportsWriting(category) == true || rightPane.Instance?.SupportsWriting(category) == true);
            centreBar.CanMove.Value = centreBar.CanTransfer.Value && category == ManageContentType.Replays && source.Instance?.SupportsDeleting(category) == true;
            centreBar.SelectedCount.Value = source.IsReady ? source.SelectedKeys.Count() : 0;
            centreBar.DeletableCount.Value = transferCancellation == null && source.IsReady && dialogs != null && source.Instance?.SupportsDeleting(category) == true
                ? source.DeletableSelectedKeys.Count() : 0;
            content.Disabled = transferCancellation != null;
            leftPane.Header.Locked = rightPane.Header.Locked = transferCancellation != null;

            updateMenuAvailability();
        }

        private void updateMenuAvailability()
        {
            bool busy = transferCancellation != null;
            bool anyInstance = leftPane.Instance != null || rightPane.Instance != null;

            closeAllMenuItem.Action.Disabled = busy || !anyInstance;
            swapMenuItem.Action.Disabled = busy || !anyInstance;
            syncMenuItem.Action.Disabled = !centreBar.CanSync.Value;

            updateSideMenuAvailability(leftMenu, leftPane, rightPane, busy);
            updateSideMenuAvailability(rightMenu, rightPane, leftPane, busy);
        }

        private void updateSideMenuAvailability(SideMenuItems items, ManagePane side, ManagePane other, bool busy)
        {
            ManageContentType category = content.Value;
            ManageInstance? instance = side.Instance;
            bool ready = !busy && side.IsReady;
            bool hasSelection = ready && side.HasSelection;

            items.Refresh.Action.Disabled = busy || instance == null;
            items.OpenDirectory.Action.Disabled = instance == null || !Directory.Exists(instance.Path);
            items.Close.Action.Disabled = busy || instance == null;
            items.SelectAll.Action.Disabled = !ready || !side.HasSelectableItems;
            items.InvertSelection.Action.Disabled = !ready || !side.HasSelectableItems;
            items.ClearSelection.Action.Disabled = !hasSelection;
            items.ExportSelected.Action.Disabled = !hasSelection || !supportsExport(category);
            items.CopySelected.Action.Disabled = !hasSelection || !canTransferInstances(side, other, category);
            items.MoveSelected.Action.Disabled = !hasSelection || !canTransferInstances(side, other, category) || !canMoveInstance(side, category);
            items.DeleteSelected.Action.Disabled = !hasSelection
                                                   || dialogs == null
                                                   || instance?.SupportsDeleting(category) != true
                                                   || !side.DeletableSelectedKeys.Any();
        }

        private bool canTransferInstances(ManagePane source, ManagePane target, ManageContentType category)
            => transferCancellation == null
               && source.IsReady && target.IsReady
               && ManageInstance.SupportsTransfer(category)
               && source.Instance != null
               && target.Instance != null
               && target.Instance.SupportsWriting(category);

        private static bool canMoveInstance(ManagePane source, ManageContentType category)
            => category == ManageContentType.Replays && source.Instance?.SupportsDeleting(category) == true;

        private static bool supportsExport(ManageContentType category)
            => category is ManageContentType.Beatmaps or ManageContentType.Skins or ManageContentType.Replays;

        private void refreshPane(ManagePane pane)
        {
            if (transferCancellation != null || pane.Instance == null)
                return;

            pane.Refresh();
        }

        private void closePane(ManagePane pane)
        {
            if (transferCancellation != null || pane.Instance == null)
                return;

            pane.CloseInstance();
        }

        private void closeAllPanes()
        {
            if (transferCancellation != null)
                return;

            leftPane.CloseInstance();
            rightPane.CloseInstance();
        }

        private void swapPanes()
        {
            if (transferCancellation != null)
                return;

            leftPane.SwapInstanceWith(rightPane);
        }

        private void selectAll(ManagePane pane)
        {
            if (transferCancellation == null)
                pane.SelectAll();
        }

        private void invertSelection(ManagePane pane)
        {
            if (transferCancellation == null)
                pane.InvertSelection();
        }

        private void clearSelection(ManagePane pane)
        {
            if (transferCancellation == null)
                pane.ClearSelection();
        }

        private async Task exportSelectedAsync(ManagePane pane)
        {
            if (transferCancellation != null || !pane.IsReady || pane.Instance == null)
                return;

            await pane.ExportSelectedAsync().ConfigureAwait(true);
        }

        public bool OnPressed(KeyBindingPressEvent<PlatformAction> e)
        {
            if (e.Repeat)
                return false;

            ManagePane side = activePane;

            switch (e.Action)
            {
                case PlatformAction.Copy:
                    _ = transferAsync(side, ManageTransferMode.Copy);
                    return true;

                case PlatformAction.Cut:
                    _ = transferAsync(side, ManageTransferMode.Move);
                    return true;

                case PlatformAction.Delete:
                    confirmDeleteSelected(side);
                    return true;

                case PlatformAction.SelectAll:
                    selectAll(side);
                    return true;

                case PlatformAction.DocumentClose:
                    closePane(side);
                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<PlatformAction> e)
        {
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Repeat)
                return false;

            if (e.Action == GlobalAction.ManageRefresh)
            {
                refreshPane(activePane);
                return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private void reportStatus(LocalisableString message)
        {
            statusText.Text = message;
            statusText.FadeInFromZero(200, Easing.OutQuint);
        }

        private void setProgress(float value)
        {
            progressBar.Current.Value = value;
            progressBar.Alpha = value > 0 && value < 1 ? 1 : 0;
        }

        private void cancelTransfer()
        {
            transferCancellation?.Cancel();
            transferCancellation = null;
        }

        #region Transfer

        private async Task transferAsync(ManagePane source, ManageTransferMode mode)
        {
            ManagePane target = source == leftPane ? rightPane : leftPane;
            ManageContentType category = content.Value;

            if (transferCancellation != null
                || !ManageInstance.SupportsTransfer(category)
                || !source.IsReady || !target.IsReady
                || mode == ManageTransferMode.Move && !canMoveInstance(source, category))
                return;

            ManageInstance? sourceInstance = source.Instance;
            ManageInstance? targetInstance = target.Instance;

            if (sourceInstance == null || targetInstance == null || !targetInstance.SupportsWriting(category))
            {
                reportStatus(ManageScreenStrings.NothingToDo);
                return;
            }

            List<string> keys = source.SelectedKeys.ToList();

            if (keys.Count == 0)
            {
                reportStatus(ManageScreenStrings.NothingSelected);
                return;
            }

            using var cancellation = new CancellationTokenSource();
            transferCancellation = cancellation;
            updateTransferAvailability();

            leftPane.SetBusy(true);
            rightPane.SetBusy(true);
            setProgress(0);

            try
            {
                var items = new List<ManageTransferItem>(keys.Count);

                foreach (string key in keys)
                {
                    ManageTransferItem? item = await source.CreateTransferItemAsync(key, cancellation.Token).ConfigureAwait(true);

                    if (item != null)
                        items.Add(item);
                }

                var progress = new Progress<float>(setProgress);

                ManageWriteResult result = await ManageTransferEngine.ExecuteAsync(sourceInstance, targetInstance, items, mode, progress, cancellation.Token).ConfigureAwait(true);

                reportResult(result, mode);
            }
            catch (OperationCanceledException)
            {
                // The screen was closed.
            }
            catch (Exception e)
            {
                reportFailure(e);
            }
            finally
            {
                if (transferCancellation == cancellation)
                {
                    transferCancellation = null;

                    leftPane.SetBusy(false);
                    rightPane.SetBusy(false);
                    setProgress(0);

                    source.Refresh();
                    target.Refresh();
                }
            }
        }

        private void reportResult(ManageWriteResult result, ManageTransferMode mode)
        {
            if (result.Failures.Count > 0)
                notifications?.Post(new SimpleErrorNotification { Text = ManageScreenStrings.TransferFailed(result.Failures[0].Reason) });

            reportStatus(mode == ManageTransferMode.Move
                ? ManageScreenStrings.MoveCompleted(result.Written)
                : ManageScreenStrings.TransferSummary(result.Written, result.Skipped - result.ConflictKeys.Count, result.ConflictKeys.Count));
        }

        private void reportFailure(Exception exception)
        {
            notifications?.Post(new SimpleErrorNotification { Text = ManageScreenStrings.TransferFailed(exception.Message) });
            reportStatus(ManageScreenStrings.TransferFailed(exception.Message));
        }

        #endregion

        private void confirmDeleteSelected(ManagePane source)
        {
            if (transferCancellation != null || !source.IsReady || dialogs == null)
                return;

            ManageContentType category = content.Value;
            if (source.Instance is not { } instance || !instance.SupportsDeleting(category))
                return;

            string[] keys = source.DeletableSelectedKeys.ToArray();

            if (keys.Length == 0)
                return;

            dialogs.Push(new ConfirmDialog(ManageScreenStrings.DeleteSelectedHeader(keys.Length), () => _ = deleteSelectedAsync(source, instance, category, keys))
            {
                BodyText = ManageScreenStrings.DeleteSelectedBody(category.GetLocalisableDescription(), sideName(source)),
            });
        }

        private async Task deleteSelectedAsync(ManagePane source, ManageInstance instance, ManageContentType category, string[] keys)
        {
            if (transferCancellation != null || !source.IsReady || source.Instance != instance || source.Content != category || !instance.SupportsDeleting(category))
                return;

            using var cancellation = new CancellationTokenSource();
            transferCancellation = cancellation;
            updateTransferAvailability();
            source.SetBusy(true);

            try
            {
                await instance.DeleteAsync(category, keys, cancellation.Token).ConfigureAwait(true);
                cancellation.Token.ThrowIfCancellationRequested();
                reportStatus(ManageScreenStrings.DeleteSelectedCompleted(keys.Length));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                reportFailure(e);
            }
            finally
            {
                if (transferCancellation == cancellation)
                {
                    transferCancellation = null;
                    source.Refresh();
                }
            }
        }

        #region Sync

        private async void openSyncPreview()
        {
            if (!centreBar.CanSync.Value)
            {
                reportStatus(ManageScreenStrings.NothingToDo);
                return;
            }

            using var cancellation = new CancellationTokenSource();
            transferCancellation = cancellation;
            updateTransferAvailability();
            leftPane.SetBusy(true);
            rightPane.SetBusy(true);

            try
            {
                var onlyInLeft = await findDifferencesAsync(leftPane, rightPane, cancellation.Token).ConfigureAwait(true);
                var onlyInRight = await findDifferencesAsync(rightPane, leftPane, cancellation.Token).ConfigureAwait(true);
                cancellation.Token.ThrowIfCancellationRequested();

                if (onlyInLeft.Count == 0 && onlyInRight.Count == 0)
                    reportStatus(ManageScreenStrings.NothingToDo);
                else
                    syncOverlay.Present(sideName(leftPane), sideName(rightPane), onlyInLeft, onlyInRight);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                reportFailure(e);
            }
            finally
            {
                if (transferCancellation == cancellation)
                {
                    transferCancellation = null;
                    leftPane.SetBusy(false);
                    rightPane.SetBusy(false);
                    updateTransferAvailability();
                }
            }
        }

        private static async Task<List<ManageSyncItem>> findDifferencesAsync(ManagePane pane, ManagePane comparedTo, CancellationToken cancellationToken)
        {
            var result = new List<ManageSyncItem>();
            if (comparedTo.Instance?.SupportsWriting(pane.Content) != true)
                return result;

            ManageStableDuplicates? stableIndex = null;
            if (comparedTo.Instance is StableManageInstance stable && pane.Content is ManageContentType.Beatmaps or ManageContentType.Skins)
                stableIndex = await stable.BuildDuplicateIndexAsync(pane.Content, cancellationToken).ConfigureAwait(true);

            var known = new HashSet<string>(comparedTo.Items.Select(row => comparedTo.GetIdentity(row.Key)).OfType<string>());

            foreach (var row in pane.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool conflict = false;

                if (stableIndex != null)
                {
                    ManageStableDuplicates.Match match;

                    if (pane.GetEntry(row.Key) is ManageBeatmapSetEntry set)
                        match = stableIndex.Compare(set);
                    else if (pane.GetEntry(row.Key) is ManageSkinEntry { BuiltIn: false } skin && pane.Instance is { } instance)
                    {
                        var files = await instance.GetFilesAsync(pane.Content, row.Key, cancellationToken).ConfigureAwait(true);
                        string? fingerprint = await Task.Run(() => ManageStableDuplicates.Fingerprint(files, cancellationToken), cancellationToken).ConfigureAwait(true);
                        match = stableIndex.Compare(skin.Name, fingerprint);
                    }
                    else
                        continue;

                    if (match == ManageStableDuplicates.Match.Existing)
                        continue;

                    conflict = match == ManageStableDuplicates.Match.Conflict;
                }
                else
                {
                    string? identity = pane.GetIdentity(row.Key);
                    if (identity == null || known.Contains(identity))
                        continue;
                }

                result.Add(new ManageSyncItem
                {
                    Key = row.Key,
                    Name = row.DisplayName,
                    Conflict = conflict,
                });
            }

            return result;
        }

        private static string sideName(ManagePane pane) => pane.Instance is { } instance
            ? $@"[{ManagePaneHeader.GetKindLabel(instance)}] {instance.Path}"
            : ManageScreenStrings.Unknown.ToString();

        private async Task applySyncAsync(IReadOnlyList<ManageSyncSelection> selections)
        {
            ManageContentType category = content.Value;

            ManageInstance? leftInstance = leftPane.Instance;
            ManageInstance? rightInstance = rightPane.Instance;

            if (selections.Count == 0 || !centreBar.CanSync.Value || leftInstance == null || rightInstance == null)
                return;

            using var cancellation = new CancellationTokenSource();
            transferCancellation = cancellation;
            updateTransferAvailability();

            leftPane.SetBusy(true);
            rightPane.SetBusy(true);
            setProgress(0);

            try
            {
                List<ManageTransferItem> toRight = rightInstance.SupportsWriting(category)
                    ? await buildItemsAsync(leftPane, selections.Where(s => s.FromLeft), cancellation.Token).ConfigureAwait(true) : new List<ManageTransferItem>();
                List<ManageTransferItem> toLeft = leftInstance.SupportsWriting(category)
                    ? await buildItemsAsync(rightPane, selections.Where(s => !s.FromLeft), cancellation.Token).ConfigureAwait(true) : new List<ManageTransferItem>();

                int total = toRight.Count + toLeft.Count;

                if (total == 0)
                {
                    reportStatus(ManageScreenStrings.NothingToDo);
                    return;
                }

                var rightProgress = new Progress<float>(value => setProgress(value * toRight.Count / total));
                var leftProgress = new Progress<float>(value => setProgress((toRight.Count + value * toLeft.Count) / total));

                ManageWriteResult writtenRight = await ManageTransferEngine.ExecuteAsync(leftInstance, rightInstance, toRight, ManageTransferMode.Copy, rightProgress, cancellation.Token).ConfigureAwait(true);
                ManageWriteResult writtenLeft = await ManageTransferEngine.ExecuteAsync(rightInstance, leftInstance, toLeft, ManageTransferMode.Copy, leftProgress, cancellation.Token).ConfigureAwait(true);

                int failed = writtenRight.Failures.Count + writtenLeft.Failures.Count;

                if (failed > 0)
                {
                    ManageWriteFailure failure = writtenRight.Failures.Count > 0 ? writtenRight.Failures[0] : writtenLeft.Failures[0];
                    notifications?.Post(new SimpleErrorNotification { Text = ManageScreenStrings.TransferFailed(failure.Reason) });
                }

                int conflicts = writtenRight.ConflictKeys.Count + writtenLeft.ConflictKeys.Count;
                reportStatus(ManageScreenStrings.TransferSummary(writtenRight.Written + writtenLeft.Written, writtenRight.Skipped + writtenLeft.Skipped - conflicts, conflicts));
            }
            catch (OperationCanceledException)
            {
                // The screen was closed.
            }
            catch (Exception e)
            {
                reportFailure(e);
            }
            finally
            {
                if (transferCancellation == cancellation)
                {
                    transferCancellation = null;

                    leftPane.SetBusy(false);
                    rightPane.SetBusy(false);
                    setProgress(0);

                    leftPane.Refresh();
                    rightPane.Refresh();
                }
            }
        }

        private static async Task<List<ManageTransferItem>> buildItemsAsync(ManagePane source, IEnumerable<ManageSyncSelection> selections, CancellationToken cancellationToken)
        {
            var items = new List<ManageTransferItem>();

            foreach (ManageSyncSelection selection in selections)
            {
                ManageTransferItem? item = await source.CreateTransferItemAsync(selection.Key, cancellationToken).ConfigureAwait(true);

                if (item != null)
                    items.Add(item);
            }

            return items;
        }

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            cancelTransfer();

            base.Dispose(isDisposing);
        }

        private sealed class SideMenuItems
        {
            public OsuMenuItem Refresh { get; }
            public OsuMenuItem OpenDirectory { get; }
            public OsuMenuItem Close { get; }
            public OsuMenuItem SelectAll { get; }
            public OsuMenuItem InvertSelection { get; }
            public OsuMenuItem ClearSelection { get; }
            public OsuMenuItem ExportSelected { get; }
            public OsuMenuItem CopySelected { get; }
            public OsuMenuItem MoveSelected { get; }
            public OsuMenuItem DeleteSelected { get; }

            public SideMenuItems(ManageScreen screen, ManagePane side)
            {
                Refresh = new OsuMenuItem(ManageScreenStrings.Refresh, MenuItemType.Standard, () => screen.refreshPane(side))
                {
                    Hotkey = new Hotkey(GlobalAction.ManageRefresh),
                };
                OpenDirectory = new OsuMenuItem(ManageScreenStrings.OpenDirectory, MenuItemType.Standard, side.OpenDirectory);
                SelectAll = new OsuMenuItem(ManageScreenStrings.SelectAll, MenuItemType.Standard, () => screen.selectAll(side))
                {
                    Hotkey = new Hotkey(PlatformAction.SelectAll),
                };
                InvertSelection = new OsuMenuItem(ManageScreenStrings.InvertSelection, MenuItemType.Standard, () => screen.invertSelection(side));
                ClearSelection = new OsuMenuItem(ManageScreenStrings.ClearSelection, MenuItemType.Standard, () => screen.clearSelection(side));
                ExportSelected = new OsuMenuItem(ManageScreenStrings.ExportSelected, MenuItemType.Standard, () => _ = screen.exportSelectedAsync(side));
                CopySelected = new OsuMenuItem(ManageScreenStrings.CopySelectedItems, MenuItemType.Standard, () => _ = screen.transferAsync(side, ManageTransferMode.Copy));
                MoveSelected = new OsuMenuItem(ManageScreenStrings.MoveSelectedItems, MenuItemType.Standard, () => _ = screen.transferAsync(side, ManageTransferMode.Move));
                DeleteSelected = new OsuMenuItem(ManageScreenStrings.DeleteSelectedItems, MenuItemType.Destructive, () => screen.confirmDeleteSelected(side))
                {
                    Hotkey = new Hotkey(PlatformAction.Delete),
                };
                Close = new OsuMenuItem(ManageScreenStrings.Close, MenuItemType.Standard, () => screen.closePane(side))
                {
                    Hotkey = new Hotkey(PlatformAction.DocumentClose),
                };
            }

            public MenuItem[] CreateItems() => new MenuItem[]
            {
                Refresh,
                OpenDirectory,
                new OsuMenuItemSpacer(),
                SelectAll,
                InvertSelection,
                ClearSelection,
                new OsuMenuItemSpacer(),
                ExportSelected,
                CopySelected,
                MoveSelected,
                DeleteSelected,
                new OsuMenuItemSpacer(),
                Close,
            };
        }
    }
}
