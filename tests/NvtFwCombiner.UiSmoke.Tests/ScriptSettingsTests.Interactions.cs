using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ScriptSettingsTests
{
    /// <summary>The optional port preserves the pre-existing no-catalog navigation and creates no hidden script controls.</summary>
    [AvaloniaFact]
    public async Task MissingCatalogKeepsScriptsHiddenAndTheOpeningSection()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-hidden");
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace);
        // These preservation assertions catch unconditional wiring; the pre-feature no-port behavior is intentional.
        Assert.Null(host.Shell.Settings.Scripts);
        Assert.False(host.Shell.Settings.HasScripts);
        Assert.True(host.Shell.Settings.IsPreferencesSelected);
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<RadioButton>(),
            button => button.IsEffectivelyVisible && Equals(button.CommandParameter, SettingsSection.Scripts));
        Assert.Empty(host.Window.GetVisualDescendants().OfType<ScriptSettingsPage>());
    }

    /// <summary>Both Alt directions submit full ordered lists and return focus to the moved handle; edges are no-ops.</summary>
    [AvaloniaFact]
    public async Task AltUpAndDownSaveOrderAndRetainFocus()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-keyboard");
        RecordingCatalog catalog = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        UserScriptGlobalEntry[] before = [.. vm.Rows.Select(row => row.Entry)];
        Button handle = Handle(host, vm.Rows[0]);
        Assert.True(handle.Focus());
        host.Window.KeyPress(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
        host.Window.KeyRelease(Key.Down, RawInputModifiers.Alt, PhysicalKey.ArrowDown, null);
        host.Render();

        // Without page key routing and post-receipt focus restoration, the list/focused row remains unchanged or disappears.
        UserScriptGlobalsEdit down = Assert.Single(catalog.Saves);
        Assert.Equal(before.Reverse(), down.Entries);
        Assert.Equal(0, down.Revision);
        Assert.Equal(down.Entries, vm.Rows.Select(row => row.Entry));
        Assert.Same(Handle(host, vm.Rows[1]), host.Window.FocusManager.GetFocusedElement());
        host.Window.KeyPress(Key.Up, RawInputModifiers.Alt, PhysicalKey.ArrowUp, null);
        host.Window.KeyRelease(Key.Up, RawInputModifiers.Alt, PhysicalKey.ArrowUp, null);
        host.Render();
        Assert.Equal(2, catalog.Saves.Count);
        Assert.Equal(before, catalog.Saves[1].Entries);
        Assert.Equal(1, catalog.Saves[1].Revision);
        Assert.Equal(before, vm.Rows.Select(row => row.Entry));
        Assert.Same(Handle(host, vm.Rows[0]), host.Window.FocusManager.GetFocusedElement());

        host.Window.KeyPress(Key.Up, RawInputModifiers.Alt, PhysicalKey.ArrowUp, null);
        host.Window.KeyRelease(Key.Up, RawInputModifiers.Alt, PhysicalKey.ArrowUp, null);
        host.Render();
        Assert.Equal(2, catalog.Saves.Count);
        Assert.Equal(0, catalog.LibraryRemovals);
    }

    /// <summary>A real pointer drag uses the same global-list write and restores the moved row's focus.</summary>
    [AvaloniaFact]
    public async Task PointerDragReordersWithoutDeletingImportedVersions()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-drag");
        RecordingCatalog catalog = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        UserScriptGlobalEntry[] before = [.. vm.Rows.Select(row => row.Entry)];
        Point start = Handle(host, vm.Rows[0]).TranslatePoint(new Point(17, 17), host.Window)!.Value;
        Point end = Handle(host, vm.Rows[1]).TranslatePoint(new Point(17, 17), host.Window)!.Value;
        host.Window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
        host.Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
        host.Render();

        // A decorative handle cannot satisfy the complete persisted order or focused-identity checks.
        Assert.Equal(before.Reverse(), Assert.Single(catalog.Saves).Entries);
        Assert.Equal(before.Reverse(), vm.Rows.Select(row => row.Entry));
        Assert.Same(Handle(host, vm.Rows[1]), host.Window.FocusManager.GetFocusedElement());
        Assert.Equal(0, catalog.LibraryRemovals);
    }

    /// <summary>The bound timeout editor keeps refused input, supports Escape, retries, and removes only the global reference.</summary>
    [AvaloniaFact]
    public async Task TimeoutControlRecoversAndRemoveButtonOnlySavesGlobals()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-edit");
        RecordingCatalog catalog = new();
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        ScriptGlobalRowViewModel row = vm.Rows[0];
        TextBox box = TimeoutBox(host);
        Assert.True(box.Focus());
        box.Text = "125";
        catalog.NextSaveFailure = UserScriptStoreFailure.Unavailable;
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Render();

        // The old one-way field and rollback overwrite this draft after a refusal.
        Assert.Equal("125", TimeoutBox(host).Text);
        Assert.Equal("125", row.TimeoutText);
        Assert.Null(row.Entry.Timeout);
        _ = Assert.Single(catalog.Saves);
        Assert.True(vm.HasError);
        Assert.True(TimeoutBox(host).Focus());
        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.Equal(row.SavedTimeout, TimeoutBox(host).Text);
        Assert.True(host.Shell.IsSettingsModalOpen);
        _ = Assert.Single(catalog.Saves);

        TimeoutBox(host).Text = "125";
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Render();
        Assert.Equal(TimeSpan.FromSeconds(125), vm.Rows[0].Entry.Timeout);
        Assert.Equal("125", TimeoutBox(host).Text);
        Assert.False(vm.HasError);
        UserScriptIdentity identity = vm.Rows[0].Entry.Script;
        Button remove = Assert.Single(Page(host).GetVisualDescendants().OfType<Button>(),
            button => AutomationProperties.GetName(button) == vm.Rows[0].RemoveName);
        remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        _ = Assert.Single(vm.Rows);
        Assert.DoesNotContain(catalog.Saves[^1].Entries, entry => entry.Script == identity);
        Assert.Contains((await SnapshotAsync(catalog)).Entries, entry => entry.Script == identity);
        Assert.Equal(0, catalog.LibraryRemovals);
    }

    /// <summary>Loading is visible before a receipt; an empty interpreter receipt never invents language defaults.</summary>
    [AvaloniaFact]
    public async Task LoadingAndMissingInterpretersAreVisibleWithoutFabricatedPaths()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-loading");
        RecordingCatalog catalog = new() { ReadGate = new TaskCompletionSource(), Interpreters = System.Collections.Immutable.ImmutableArray<UserScriptInterpreter>.Empty };
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Scripts);
        ScriptSettingsViewModel vm = host.Shell.Settings.Scripts!;
        Task load = vm.LoadCommand.ExecutionTask!;
        host.Render();
        try
        {
            // Without an explicit loading state an empty, editable list would be misleading.
            Assert.True(vm.IsLoading);
            Assert.False(vm.CanEdit);
            Assert.False(vm.IsEmpty);
            Assert.Contains(Page(host).GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == vm.Text.Loading);
        }
        finally
        {
            catalog.ReadGate!.SetResult();
            await load;
        }
        host.Render();
        Assert.False(vm.IsLoading);
        // A language-based fallback would invent Python/PowerShell rows when the port returned none.
        Assert.Empty(vm.Interpreters);
        // Rows that need an absent interpreter replace the resting notice with the warning.
        Assert.True(vm.ShowsMissingInterpreter);
        Assert.Equal(vm.Text.MissingInterpreterFor(string.Join(", ", vm.Rows.Select(static row => row.Name))), vm.Notice);
        Assert.Contains(Page(host).GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("statusNotice") && border.Classes.Contains("warning"));
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.Interpreters);
        await vm.LoadCommand.ExecutionTask!;
        host.Render();
        ScriptInterpretersPage page = Assert.Single(host.Window.GetVisualDescendants().OfType<ScriptInterpretersPage>(),
            control => control.IsEffectivelyVisible);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<TextBox>(), box => box.IsEffectivelyVisible);
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == vm.Text.InterpreterSettingsUnavailable);
        // An empty table with only its header would not say that no interpreter is there.
        Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == vm.Text.Unavailable);
        Assert.All(vm.Rows, row => Assert.Null(row.Entry.Interpreter));
        Assert.Empty(catalog.Saves);
    }

    /// <summary>An empty successful receipt and a refused read are distinct, localized visible states.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyAndReadFailureNeverInventRows(bool refused)
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-empty");
        FakeUserScriptCatalog catalog = new(UiPortSample.Empty, refused ? UserScriptStoreFailure.Unavailable : null);
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, catalog, chinese: true);
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        // Omitting the empty/refusal projections leaves these controls absent or incorrectly editable.
        Assert.Empty(vm.Rows);
        Assert.Equal(!refused, vm.IsEmpty);
        Assert.Equal(refused, vm.HasError);
        Assert.Equal(!refused, vm.CanEdit);
        Assert.Contains(Page(host).GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == (refused ? vm.Notice : vm.Text.Empty));
        if (refused)
        {
            Button retry = Assert.Single(Page(host).GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && button.Command == vm.LoadCommand);
            Assert.True(retry.IsEffectivelyEnabled);
        }
    }

    /// <summary>Five hundred entries remain virtualized, with the last row reachable and drafts retained across recycling.</summary>
    [AvaloniaFact]
    public async Task ManyRowsRemainReachableWithoutLosingDrafts()
    {
        using TempWorkspace workspace = TempWorkspace.Create("script-settings-many");
        await using MergeOutputLayoutTestHost host = await HostAsync(workspace, new FakeUserScriptCatalog(UiPortSample.LongList));
        ScriptSettingsViewModel vm = await SelectScriptsAsync(host);
        ListBox list = Page(host).FindControl<ListBox>("ScriptRows")!;
        // A non-virtualized or unbounded list realizes all 500 entries; view-only drafts disappear on recycling.
        Assert.Equal(500, list.ItemCount);
        Assert.InRange(list.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 40);
        vm.Rows[0].TimeoutText = "draft";
        list.ScrollIntoView(vm.Rows[^1]);
        host.Render();
        Assert.Contains(list.GetVisualDescendants().OfType<ListBoxItem>(), item => ReferenceEquals(item.DataContext, vm.Rows[^1]));
        Assert.InRange(list.GetVisualDescendants().OfType<ListBoxItem>().Count(), 1, 40);
        list.ScrollIntoView(vm.Rows[0]);
        host.Render();
        Assert.Equal("draft", Assert.Single(Page(host).GetVisualDescendants().OfType<TextBox>(),
            box => ReferenceEquals(box.DataContext, vm.Rows[0])).Text);
    }

    private static ScriptSettingsPage Page(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<ScriptSettingsPage>(), page => page.IsEffectivelyVisible);
    }

    private static Button Handle(MergeOutputLayoutTestHost host, ScriptGlobalRowViewModel row)
    {
        return Assert.Single(Page(host).GetVisualDescendants().OfType<Button>(),
            button => button.Name == "ScriptDragHandle" && ReferenceEquals(button.DataContext, row));
    }

    private static TextBox TimeoutBox(MergeOutputLayoutTestHost host)
    {
        return Page(host).GetVisualDescendants().OfType<TextBox>().First(box => box.DataContext is ScriptGlobalRowViewModel);
    }
}
