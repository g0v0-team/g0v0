// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osu.Framework.Localisation;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterface.PageSelector;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Screens.Manage;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Manage
{
    public partial class TestSceneManageScreen : ScreenTestScene
    {
        [Cached(typeof(INotificationOverlay))]
        private readonly NotificationOverlay notifications = new NotificationOverlay
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
        };

        [Cached(typeof(IDialogOverlay))]
        private readonly DialogOverlay dialogs = new DialogOverlay();

        private static readonly List<string> created_paths = new List<string>();

        private string installationPath = null!;
        private ManagePane leftPane = null!;

        public TestSceneManageScreen()
        {
            Children = new Drawable[] { notifications, dialogs };
        }

        [SetUp]
        public void SetUp()
        {
            installationPath = createStableInstallation();
            created_paths.Add(installationPath);
        }

        [OneTimeTearDown]
        public void RemoveCreatedInstallations()
        {
            foreach (string path in created_paths)
            {
                try
                {
                    Directory.Delete(path, true);
                }
                catch (Exception)
                {
                    // a leftover temporary directory is not worth failing a test over.
                }
            }

            created_paths.Clear();
        }

        [Test]
        public void TestEmptyState()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("screen current", () => Stack.CurrentScreen is ManageScreen);
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));
        }

        [Test]
        public void TestSyncPreview()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open installations", () =>
            {
                string otherPath = createStableInstallation();
                created_paths.Add(otherPath);
                File.WriteAllText(Path.Combine(otherPath, @"Skins", @"Test Skin", @"skin.ini"), "[General]\nName: Another Skin\nAuthor: Tester\n");

                ManagePane[] panes = this.ChildrenOfType<ManagePane>().ToArray();
                panes[0].Header.Instance.Value = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out _);
                panes[1].Header.Instance.Value = ManageInstance.Create(ManageInstanceKind.Stable, otherPath, out _);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("both lists ready", () => this.ChildrenOfType<ManagePane>().All(pane => pane.IsReady));
            AddStep("open sync preview", () => this.ChildrenOfType<ManageCentreBar>().Single().ChildrenOfType<IconButton>()
                                                   .Single(button => button.TooltipText.Equals(ManageScreenStrings.SyncTooltip)).TriggerClick());
            AddUntilStep("sync preview visible", () => this.ChildrenOfType<ManageSyncOverlay>().Single().Alpha > 0.99f);
            AddStep("deselect both columns", () =>
            {
                foreach (IconButton button in this.ChildrenOfType<ManageSyncOverlay>().Single().ChildrenOfType<IconButton>())
                    button.TriggerClick();
            });
            AddAssert("apply disabled without a selection", () => !this.ChildrenOfType<ManageSyncOverlay>().Single().ChildrenOfType<RoundedButton>().Last().Enabled.Value);
            AddStep("restore selection", () =>
            {
                foreach (IconButton button in this.ChildrenOfType<ManageSyncOverlay>().Single().ChildrenOfType<IconButton>())
                    button.TriggerClick();
            });
        }

        private void selectTab(ManageContentType category)
            => this.ChildrenOfType<TabItem<ManageContentType>>().Single(tab => tab.Value == category).TriggerClick();

        [Test]
        public void TestPaginationPreservesSelection()
        {
            AddStep("create a second page of skins", () =>
            {
                for (int i = 0; i < 200; ++i)
                    Directory.CreateDirectory(Path.Combine(installationPath, @"Skins", $@"Paged Skin {i:D3}"));
            });
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open installation", () =>
            {
                leftPane = this.ChildrenOfType<ManagePane>().First();
                leftPane.Header.Instance.Value = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out _);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("first page loaded", () => leftPane.IsReady && leftPane.Rows.Count == 200);
            AddStep("select all matches", () => leftPane.ChildrenOfType<ManageContentList>().Single().ToggleSelectMatches());
            AddAssert("selection covers both pages", () => leftPane.SelectedKeys.Count(), () => Is.EqualTo(201));
            AddStep("go to second page", () => leftPane.ChildrenOfType<PageSelector>().Single().CurrentPage.Value = 1);
            AddUntilStep("last item is still selected", () => leftPane.Rows.Count == 1 && leftPane.Rows[0].IsSelected);
            AddStep("filter to the last item", () => leftPane.ChildrenOfType<ManageContentList>().Single().Search(@"Test Skin"));
            AddAssert("filter resets page and selection", () => leftPane.Rows.Count == 1 && !leftPane.SelectedKeys.Any());
        }

        [Test]
        public void TestDeleteSelectedWithoutTarget()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open source only", () =>
            {
                leftPane = this.ChildrenOfType<ManagePane>().First();
                leftPane.Header.Instance.Value = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out _);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("skin loaded", () => leftPane.IsReady && leftPane.Rows.Count == 1);
            AddStep("tick skin", () => leftPane.Rows.Single().Selected.Value = true);
            AddStep("delete selection", () => this.ChildrenOfType<ManageCentreBar>().Single().ChildrenOfType<IconButton>()
                                                  .Single(button => button.Name.Equals(@"Delete selected button", StringComparison.Ordinal)).TriggerClick());
            AddUntilStep("confirmation opened", () => dialogs.ChildrenOfType<PopupDialogOkButton>().Any());
            AddAssert("skin still exists", () => Directory.Exists(Path.Combine(installationPath, @"Skins", @"Test Skin")));
            AddStep("confirm deletion", () => dialogs.ChildrenOfType<PopupDialogOkButton>().Single().TriggerClick());
            AddUntilStep("skin removed and list refreshed", () => leftPane.IsReady
                                                                  && leftPane.Rows.Count == 0
                                                                  && !Directory.Exists(Path.Combine(installationPath, @"Skins", @"Test Skin")));
        }

        [Test]
        public void TestStableInstallation()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddStep("select left pane", () =>
            {
                leftPane = this.ChildrenOfType<ManagePane>().First();

                ManageInstance? instance = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out ManageInstanceValidationError error);
                Assert.IsNotNull(instance, $@"{error} at {installationPath}");

                leftPane.Header.Instance.Value = instance;
            });

            AddAssert("instance selected", () => leftPane.Instance != null);
            AddUntilStep("statistics shown", () => this.ChildrenOfType<ManageStatisticsView>().Any());

            AddStep("show beatmaps", () => leftPane.SetContent(ManageContentType.Beatmaps));
            AddUntilStep("rows loaded", () => leftPane.Rows.Count, () => Is.EqualTo(1));
            AddUntilStep("beatmaps listed", () => this.ChildrenOfType<ManageBeatmapSetRow>().Count(), () => Is.EqualTo(1));

            AddStep("expand first set", () => this.ChildrenOfType<ManageBeatmapSetRow>().First().Expanded.Value = true);
            AddUntilStep("difficulties listed", () => this.ChildrenOfType<ManageBeatmapSetRow>().First().Expanded.Value);

            AddStep("show skins", () => leftPane.SetContent(ManageContentType.Skins));
            AddUntilStep("skins listed", () => this.ChildrenOfType<ManageSkinRow>().Count(), () => Is.EqualTo(1));

            AddStep("search for nothing", () => this.ChildrenOfType<ManageContentList>().First().Search("no such skin"));
            AddUntilStep("no rows", () => this.ChildrenOfType<ManageSkinRow>().Count(), () => Is.EqualTo(0));

            AddStep("clear search", () => this.ChildrenOfType<ManageContentList>().First().Search(string.Empty));
            AddUntilStep("row back", () => this.ChildrenOfType<ManageSkinRow>().Count(), () => Is.EqualTo(1));
        }

        [Test]
        public void TestTabBarSwitchesBothPanes()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddStep("click skins tab", () => this.ChildrenOfType<TabItem<ManageContentType>>().First(t => t.Value == ManageContentType.Skins).TriggerClick());

            AddUntilStep("both panes show skins", () => this.ChildrenOfType<ManagePane>().All(p => p.Content == ManageContentType.Skins));
        }

        [Test]
        public void TestTextIsNotTruncated()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddStep("select left pane", () =>
            {
                leftPane = this.ChildrenOfType<ManagePane>().First();

                ManageInstance? instance = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out ManageInstanceValidationError error);
                Assert.IsNotNull(instance, $@"{error} at {installationPath}");

                leftPane.Header.Instance.Value = instance;
            });

            // the address is a relative-width, truncating text: if it was given no room it would read as "...".
            AddUntilStep("address shows the installation", () => this.ChildrenOfType<ManagePaneHeader>().First().ChildrenOfType<ManageRowText>()
                                                                     .Any(t => t.Text.ToString() == $@"[{ManagePaneHeader.GetKindLabel(ManageInstanceKind.Stable)}] {installationPath}"));

            // a truncating text which was handed no width at all collapses to "...", which is what the address used to do.
            AddAssert("address has room to show the path", () => this.ChildrenOfType<ManagePaneHeader>().First().ChildrenOfType<ManageRowText>()
                                                                     .Single(t => t.Text.ToString().StartsWith('[')).DrawWidth, () => Is.GreaterThan(200));

            // the values of the statistics sit in auto-sized columns, where a relative width would collapse to "..." too.
            AddUntilStep("statistics shown", () => this.ChildrenOfType<ManageStatisticsView>().Any());
            AddUntilStep("statistics values present", () => this.ChildrenOfType<ManageStatisticsView>().Single().ChildrenOfType<ManageRowText>().Count(), () => Is.GreaterThan(5));
            AddUntilStep("statistics not truncated", () => this.ChildrenOfType<ManageStatisticsView>().Single().ChildrenOfType<ManageRowText>().All(t => !t.IsTruncated));
        }

        [Test]
        public void TestAddressAreaOpensPicker()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddStep("click address area", () => this.ChildrenOfType<ManagePaneHeader>().First().ChildrenOfType<OsuClickableContainer>().First().TriggerClick());

            AddUntilStep("picker shown", () => this.ChildrenOfType<ManageInstancePopover>().Count(), () => Is.EqualTo(1));
            AddAssert("picker has a directory selector", () => this.ChildrenOfType<ManageInstancePopover>().Single().ChildrenOfType<OsuDirectorySelector>().Any());

            AddStep("hide picker", () => this.ChildrenOfType<ManageInstancePopover>().First().HidePopover());
            AddUntilStep("picker gone", () => this.ChildrenOfType<ManageInstancePopover>().Count(), () => Is.EqualTo(0));
        }

        [Test]
        public void TestEmptyStateOffersRunningInstallation()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddUntilStep("both panes offer the running installation", () => this.ChildrenOfType<RoundedButton>()
                                                                                .Count(b => b.Text.ToString() == ManageScreenStrings.OpenCurrentInstance.ToString()),
                () => Is.EqualTo(2));

            AddStep("open running installation", () => this.ChildrenOfType<RoundedButton>()
                                                           .First(b => b.Text.ToString() == ManageScreenStrings.OpenCurrentInstance.ToString())
                                                           .TriggerClick());

            // the database of the running client is already open, so this is the case a second connection is rejected for.
            AddUntilStep("running installation shown", () => this.ChildrenOfType<ManagePane>().Count(p => p.Instance?.IsRunning == true), () => Is.EqualTo(1));
            AddUntilStep("statistics shown", () => this.ChildrenOfType<ManageStatisticsView>().Any());

            // reading the statistics has to reach the database, which can only happen through the access which owns it.
            AddUntilStep("database was read", () => this.ChildrenOfType<ManageRowText>().Any(t => t.Text.ToString() == RealmAccess.SCHEMA_VERSION.ToString()), () => Is.True);
        }

        [Test]
        public void TestSameInstallationCannotBeOpenedTwice()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count(), () => Is.EqualTo(2));

            AddStep("show the installation on the left", () =>
            {
                ManageInstance? instance = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out ManageInstanceValidationError error);
                Assert.IsNotNull(instance, $@"{error} at {installationPath}");

                this.ChildrenOfType<ManagePane>().First().Header.Instance.Value = instance;
            });

            AddUntilStep("left pane shows it", () => this.ChildrenOfType<ManagePane>().First().Instance != null);

            AddStep("show it on the right too", () =>
            {
                ManageInstance? instance = ManageInstance.Create(ManageInstanceKind.Stable, installationPath, out _);
                Assert.IsNotNull(instance);

                this.ChildrenOfType<ManagePane>().Last().Header.Instance.Value = instance;
            });

            AddUntilStep("rejection reported", () => this.ChildrenOfType<ManageRowText>()
                                                         .Any(t => t.Text.ToString() == ManageScreenStrings.InstanceAlreadyOpen.ToString()),
                () => Is.True);

            AddAssert("right pane stayed empty", () => this.ChildrenOfType<ManagePane>().Last().Instance, () => Is.Null);
            AddAssert("left pane kept it", () => this.ChildrenOfType<ManagePane>().First().Instance, () => Is.Not.Null);
        }

        [Test]
        public void TestMenuSelectionItems()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("add a second skin", () => addSkin(installationPath, @"Second Skin"));
            AddStep("open left installation", () => attach(leftSide, installationPath));
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("skins loaded", () => leftSide.IsReady && leftSide.Rows.Count == 2);

            AddStep("select all via menu", () => clickMenuItem(ManageScreenStrings.MenuLeft, ManageScreenStrings.SelectAll));
            AddAssert("both selected", () => leftSide.SelectedKeys.Count(), () => Is.EqualTo(2));
            AddAssert("all rows ticked", () => leftSide.Rows.All(row => row.Selected.Value));

            AddStep("invert selection via menu", () => clickMenuItem(ManageScreenStrings.MenuLeft, ManageScreenStrings.InvertSelection));
            AddAssert("selection inverted to empty", () => leftSide.SelectedKeys.Count(), () => Is.EqualTo(0));
            AddAssert("rows unticked", () => leftSide.Rows.All(row => !row.Selected.Value));

            AddStep("tick first row", () => leftSide.Rows.First().Selected.Value = true);
            AddStep("invert selection via menu", () => clickMenuItem(ManageScreenStrings.MenuLeft, ManageScreenStrings.InvertSelection));
            AddAssert("only the other row selected", () => leftSide.SelectedKeys.Single(), () => Is.EqualTo(leftSide.Rows.Last().Key));
            AddAssert("first row unticked", () => !leftSide.Rows.First().Selected.Value);
            AddAssert("second row ticked", () => leftSide.Rows.Last().Selected.Value);

            AddStep("clear selection via menu", () => clickMenuItem(ManageScreenStrings.MenuLeft, ManageScreenStrings.ClearSelection));
            AddAssert("selection cleared", () => leftSide.SelectedKeys.Count(), () => Is.EqualTo(0));
            AddAssert("clear menu disabled", () => isDisabled(ManageScreenStrings.MenuLeft, ManageScreenStrings.ClearSelection));
        }

        [Test]
        public void TestMenuSwapSides()
        {
            string? otherPath = null;

            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open both installations", () =>
            {
                otherPath = createStableInstallation();
                created_paths.Add(otherPath);
                attach(leftSide, installationPath);
                attach(rightSide, otherPath);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("both ready", () => leftSide.IsReady && rightSide.IsReady);

            AddStep("swap via menu", () => clickMenuItem(CommonStrings.MenuBarFile, ManageScreenStrings.SwapSides));

            AddAssert("left shows former right", () => leftSide.Instance?.Path, () => Is.EqualTo(otherPath));
            AddAssert("right shows former left", () => rightSide.Instance?.Path, () => Is.EqualTo(installationPath));
            AddUntilStep("both reloaded", () => leftSide.IsReady && rightSide.IsReady);
            AddAssert("both still list their skin", () => leftSide.Rows.Count == 1 && rightSide.Rows.Count == 1);
        }

        [Test]
        public void TestMenuSwapWithOneSideEmpty()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open left installation", () => attach(leftSide, installationPath));
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("left ready", () => leftSide.IsReady && leftSide.Rows.Count == 1);

            AddAssert("swap enabled with one side", () => isEnabled(CommonStrings.MenuBarFile, ManageScreenStrings.SwapSides));

            AddStep("swap via menu", () => clickMenuItem(CommonStrings.MenuBarFile, ManageScreenStrings.SwapSides));

            AddAssert("left is now empty", () => leftSide.Instance, () => Is.Null);
            AddAssert("right holds the installation", () => rightSide.Instance?.Path, () => Is.EqualTo(installationPath));
            AddUntilStep("right ready", () => rightSide.IsReady && rightSide.Rows.Count == 1);
            AddAssert("left menu disabled after swap", () => sideMenuItems(ManageScreenStrings.MenuLeft).All(item => item.Action.Disabled));
            AddAssert("right refresh enabled after swap", () => isEnabled(ManageScreenStrings.MenuRight, ManageScreenStrings.Refresh));
        }

        [Test]
        public void TestHotkeys()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open both installations", () =>
            {
                string targetPath = createStableInstallation(false);
                created_paths.Add(targetPath);
                attach(leftSide, installationPath);
                attach(rightSide, targetPath);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("both ready", () => leftSide.IsReady && rightSide.IsReady);
            AddAssert("only left has skins", () => leftSide.Rows.Count == 1 && rightSide.Rows.Count == 0);

            AddStep("select all with ctrl+a", () => InputManager.Keys(PlatformAction.SelectAll));
            AddUntilStep("left skin selected", () => leftSide.SelectedKeys.Count() == 1);
            AddAssert("right side unselected", () => !rightSide.HasSelection);

            AddStep("copy with ctrl+c", () => InputManager.Keys(PlatformAction.Copy));
            AddUntilStep("skin copied to the right", () => rightSide.IsReady && rightSide.Rows.Count == 1);
            AddAssert("left keeps the skin", () => leftSide.Rows.Count == 1);

            int leftChanges = 0;
            int rightChanges = 0;

            AddStep("count pane reloads", () =>
            {
                leftChanges = 0;
                rightChanges = 0;
                leftSide.ContentChanged += () => leftChanges++;
                rightSide.ContentChanged += () => rightChanges++;
            });
            AddStep("refresh with f5", () => InputManager.Key(Key.F5));
            AddUntilStep("left pane refreshed", () => leftChanges > 0);
            AddAssert("right pane not refreshed", () => rightChanges == 0);
            AddUntilStep("left ready again", () => leftSide.IsReady);

            AddStep("select all again with ctrl+a", () => InputManager.Keys(PlatformAction.SelectAll));
            AddUntilStep("left skin selected again", () => leftSide.SelectedKeys.Count() == 1);

            AddStep("delete with delete key", () => InputManager.Keys(PlatformAction.Delete));
            AddUntilStep("confirmation shown", () => dialogs.ChildrenOfType<PopupDialogOkButton>().Any());
            AddStep("confirm deletion", () => dialogs.ChildrenOfType<PopupDialogOkButton>().Single().TriggerClick());
            AddUntilStep("skin deleted from the left", () => leftSide.IsReady && leftSide.Rows.Count == 0);
            AddAssert("skin directory removed", () => !Directory.Exists(Path.Combine(installationPath, @"Skins", @"Test Skin")));

            AddStep("close active side with ctrl+w", () => InputManager.Keys(PlatformAction.DocumentClose));
            AddUntilStep("left closed", () => leftSide.Instance == null);
            AddAssert("right kept", () => rightSide.Instance != null);
        }

        [Test]
        public void TestHotkeysFollowActiveSide()
        {
            AddStep("push screen", () => Stack.Push(new ManageScreen()));
            AddUntilStep("two panes", () => this.ChildrenOfType<ManagePane>().Count() == 2);
            AddStep("open both installations", () =>
            {
                string otherPath = createStableInstallation();
                created_paths.Add(otherPath);
                attach(leftSide, installationPath);
                attach(rightSide, otherPath);
            });
            AddStep("select skins", () => selectTab(ManageContentType.Skins));
            AddUntilStep("both ready", () => leftSide.IsReady && rightSide.IsReady);

            AddStep("aim at the right side", () => this.ChildrenOfType<ManageCentreBar>().Single().RightToLeft.Value = true);

            AddStep("select all with ctrl+a", () => InputManager.Keys(PlatformAction.SelectAll));
            AddUntilStep("right side selected", () => rightSide.SelectedKeys.Count() == 1);
            AddAssert("left side untouched", () => !leftSide.HasSelection);

            int leftChanges = 0;
            int rightChanges = 0;

            AddStep("count pane reloads", () =>
            {
                leftChanges = 0;
                rightChanges = 0;
                leftSide.ContentChanged += () => leftChanges++;
                rightSide.ContentChanged += () => rightChanges++;
            });
            AddStep("refresh with f5", () => InputManager.Key(Key.F5));
            AddUntilStep("right pane refreshed", () => rightChanges > 0);
            AddAssert("left pane not refreshed", () => leftChanges == 0);
            AddUntilStep("right ready again", () => rightSide.IsReady);

            AddStep("close active side with ctrl+w", () => InputManager.Keys(PlatformAction.DocumentClose));
            AddUntilStep("right closed", () => rightSide.Instance == null);
            AddAssert("left kept", () => leftSide.Instance != null);
        }

        private ManageMenuBar menuBar => this.ChildrenOfType<ManageMenuBar>().Single();

        private ManagePane leftSide => this.ChildrenOfType<ManagePane>().First();

        private ManagePane rightSide => this.ChildrenOfType<ManagePane>().Last();

        private MenuItem getMenu(LocalisableString title)
            => menuBar.Items.Single(item => item.Text.ToString() == title.ToString());

        private OsuMenuItem menuItem(LocalisableString menuTitle, LocalisableString itemText)
            => (OsuMenuItem)getMenu(menuTitle).Items.Single(item => item.Text.ToString() == itemText.ToString());

        private OsuMenuItem[] sideMenuItems(LocalisableString menuTitle)
            => getMenu(menuTitle).Items.OfType<OsuMenuItem>().Where(item => item is not OsuMenuItemSpacer).ToArray();

        private bool isEnabled(LocalisableString menuTitle, LocalisableString itemText) => !menuItem(menuTitle, itemText).Action.Disabled;

        private bool isDisabled(LocalisableString menuTitle, LocalisableString itemText) => menuItem(menuTitle, itemText).Action.Disabled;

        private void clickMenuItem(LocalisableString menuTitle, LocalisableString itemText)
        {
            this.ChildrenOfType<Menu.DrawableMenuItem>().Single(item => item.Item.Text.ToString() == menuTitle.ToString()).TriggerClick();
            this.ChildrenOfType<Menu.DrawableMenuItem>().Single(item => item.Item.Text.ToString() == itemText.ToString()).TriggerClick();
        }

        private static void attach(ManagePane pane, string path)
        {
            ManageInstance? instance = ManageInstance.Create(ManageInstanceKind.Stable, path, out ManageInstanceValidationError error);
            Assert.IsNotNull(instance, $@"{error} at {path}");
            pane.Header.Instance.Value = instance;
        }

        private static void addSkin(string installation, string name)
        {
            string directory = Path.Combine(installation, @"Skins", name);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, @"skin.ini"),
                "[General]" + Environment.NewLine
                            + $@"Name: {name}" + Environment.NewLine
                            + @"Author: Tester" + Environment.NewLine);
        }

        /// <summary>
        /// Creates a directory which looks enough like an osu!stable installation for the manage screen to read it.
        /// </summary>
        private static string createStableInstallation(bool withSkin = true)
        {
            string root = Path.Combine(Path.GetTempPath(), $@"g0v0-manage-{Guid.NewGuid():N}");

            Directory.CreateDirectory(Path.Combine(root, @"Songs", @"12345"));
            Directory.CreateDirectory(Path.Combine(root, @"Skins"));

            writeBeatmap(Path.Combine(root, @"Songs", @"12345", @"Test Artist - Test Song (Tester) [Easy].osu"), @"Easy", 67890, 3);
            writeBeatmap(Path.Combine(root, @"Songs", @"12345", @"Test Artist - Test Song (Tester) [Hard].osu"), @"Hard", 67891, 3);

            if (withSkin)
                addSkin(root, @"Test Skin");

            return root;
        }

        private static void writeBeatmap(string path, string difficultyName, int beatmapId, int mode)
        {
            File.WriteAllLines(path, new[]
            {
                @"osu file format v14",
                string.Empty,
                @"[General]",
                $@"Mode: {mode}",
                string.Empty,
                @"[Metadata]",
                @"Title:Test Song",
                @"Artist:Test Artist",
                @"Creator:Tester",
                $@"Version:{difficultyName}",
                @"BeatmapSetID:12345",
                $@"BeatmapID:{beatmapId}",
                string.Empty,
                @"[HitObjects]",
            });
        }
    }
}
