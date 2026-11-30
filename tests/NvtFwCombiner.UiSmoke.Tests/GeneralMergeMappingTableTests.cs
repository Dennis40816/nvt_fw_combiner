// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the always-editable General Merge table in the real workspace.</summary>
public sealed class GeneralMergeMappingTableTests
{
    /// <summary>Every column stays inside the scroll viewport and aligns with its single header.</summary>
    [AvaloniaTheory]
    [InlineData(940, false, false)]
    [InlineData(960, false, false)]
    [InlineData(960, true, true)]
    [InlineData(999, true, true)]
    [InlineData(1000, false, false)]
    [InlineData(1000, true, true)]
    [InlineData(1280, false, false)]
    [InlineData(1280, true, true)]
    public async Task EveryRowHasAlignedVisibleColumns(int width, bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-mapping-table-bounds");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, dark: dark, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadGeneralAsync(workspace);
        await AddSourceAsync(host, workspace, "source-with-a-long-file-name-for-the-table.bin", "0x8000");
        await AddSourceAsync(host, workspace, "third.bin", "0x9000");
        GeneralMappingRow[] rows = Rows(host);
        Assert.Equal(3, rows.Length);
        Grid header = Assert.Single(host.Window.GetVisualDescendants().OfType<Grid>(),
            static grid => grid.Name == "GeneralMergeMappingHeader");
        ShellTextResources text = host.Shell.Text;
        string[] labels = [text.GeneralSourceKindLabel, text.SourceStartLabel,
            chinese ? "輸出起始" : "Output start", text.LengthLabel];
        TextBlock title = Assert.Single(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            static control => control.Name == "GeneralMergeMappingTitle");
        Assert.Equal(chinese ? "映射" : "Mapping", title.Text);
        TextBlock[] headers = [.. header.GetVisualDescendants().OfType<TextBlock>()];
        Assert.Equal(labels, headers.Select(static item => item.Text));
        ScrollViewer scroll = MainScroll(host);
        foreach (GeneralMappingRow row in rows)
        {
            row.BringIntoView();
            host.Render();
            Assert.Empty(row.GetVisualDescendants().OfType<Expander>());
            Control[] columns = [row.FindControl<Border>("MappingSource")!,
                row.FindControl<Button>("MappingBrowse")!, .. Editors(row), row.FindControl<Button>("MappingRemove")!];
            Rect viewport = new(host.Bounds(scroll).Position, scroll.Viewport);
            TextBlock glyph = Assert.Single(columns[^1].GetVisualDescendants().OfType<TextBlock>(),
                static block => block.Text == "X");
            Assert.InRange(glyph.Bounds.Width, 6, 32);
            AssertContained(host.Bounds(columns[^1]), host.Bounds(glyph));
            TextBlock name = Assert.Single(row.FindControl<Button>("MappingReveal")!.GetVisualDescendants()
                .OfType<TextBlock>(), static block => block.IsEffectivelyVisible);
            Assert.InRange(Math.Abs(host.Bounds(name).Center.Y - host.Bounds(columns[^1]).Center.Y), 0, 1.5);
            Assert.InRange(name.Bounds.Height, 1, 24);
            foreach (Control column in columns)
            {
                Assert.True(column.IsEffectivelyVisible);
                Assert.True(column.Bounds.Width > 0);
                Assert.InRange(column.Bounds.Height, 31.5, 32.5);
                AssertContained(viewport, host.Bounds(column));
            }
            for (int index = 1; index < columns.Length; index++)
            {
                Assert.True(host.Bounds(columns[index - 1]).Right <= host.Bounds(columns[index]).Left + 0.5);
            }
            TextBox[] editors = Editors(row);
            Assert.Equal(3, editors.Length);
            for (int index = 0; index < editors.Length; index++)
            {
                Assert.InRange(Math.Abs(host.Bounds(headers[index + 1]).Left - host.Bounds(editors[index]).Left), 0, 0.5);
                Assert.InRange(Math.Abs(host.Bounds(headers[index + 1]).Width - editors[index].Bounds.Width), 0, 0.5);
            }
            Assert.InRange(Math.Abs(host.Bounds(headers[0]).Left - host.Bounds(columns[0]).Left), 0, 0.5);
            TextBlock number = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(),
                static block => block.Classes.Contains("mappingIndex"));
            Assert.True(number.IsEffectivelyVisible);
            Assert.True(host.Bounds(number).Right <= host.Bounds(columns[0]).Left + 0.5);
        }
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5);
        host.Capture($"general-mapping-table-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    /// <summary>Editing the actual controls publishes the typed draft and the remove button deletes its row.</summary>
    [AvaloniaTheory]
    [InlineData(960)]
    [InlineData(1280)]
    public async Task EditorsAndRemoveKeepUsingTheAuthoringDraft(int width)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-mapping-table-edit");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width: width);
        await host.LoadGeneralAsync(workspace);
        await AddSourceAsync(host, workspace, "second.bin", "0x8000");
        GeneralMappingRow row = Rows(host)[1];
        GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(row.DataContext);
        TextBox[] editors = Editors(row);
        editors[1].Text = "0x8100";
        await host.SettleAsync();
        editors[2].Text = "0x2";
        await host.SettleAsync();
        Assert.Equal("0x8100", mapping.TargetStartAddress);
        Assert.Equal("0x2", mapping.Length);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        GeneralMappingDraftRow authored = Assert.Single(draft.Mappings.Rows, item => item.MappingId == mapping.MappingId);
        Assert.Equal(new ByteRange(0x8100, 2), authored.TargetRange);
        Assert.Equal(new ByteRange(0, 2), authored.SourceRange);
        row.FindControl<Button>("MappingRemove")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await host.SettleAsync();
        Assert.DoesNotContain(host.Shell.Merge.GeneralMergeMappings, item => item.MappingId == mapping.MappingId);
        _ = Assert.Single(Rows(host));
        Assert.Equal(1, Assert.Single(host.Shell.Merge.GeneralMergeMappings).Index);
    }

    /// <summary>The tab order follows the visible columns and the automation names stay localized.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeyboardOrderAndAutomationNamesStayLocalized(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-mapping-table-keyboard");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await host.LoadGeneralAsync(workspace);
        GeneralMappingRow row = Assert.Single(Rows(host));
        TextBox[] editors = Editors(row);
        ShellTextResources text = host.Shell.Text;
        Assert.Equal([text.SourceStartLabel, text.TargetStartLabel, text.LengthLabel],
            editors.Select(AutomationProperties.GetName));
        Button browse = row.FindControl<Button>("MappingBrowse")!;
        Button remove = row.FindControl<Button>("MappingRemove")!;
        Assert.Equal(text.SelectSourceBinTooltip, AutomationProperties.GetName(browse));
        Assert.Equal(text.RemoveMappingTooltip, AutomationProperties.GetName(remove));
        Control[] order = [row.FindControl<Button>("MappingReveal")!, browse, .. editors, remove];
        row.BringIntoView();
        host.Render();
        Assert.True(order[0].Focus(NavigationMethod.Tab));
        foreach (Control next in order.Skip(1))
        {
            host.Window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            host.Window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            host.Render();
            Assert.True(next.IsFocused);
        }
    }

    /// <summary>An invalid selected input keeps the existing Application-owned live error message.</summary>
    [AvaloniaTheory]
    [InlineData(960, false)]
    [InlineData(1280, true)]
    public async Task InvalidRowRetainsItsMessage(int width, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-mapping-table-invalid");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, height: 640, chinese: chinese);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel mapping = host.Shell.Merge.GeneralMergeMappings[^1];
        mapping.TargetStartAddress = "0x8000";
        mapping.Length = "0x8";
        string locked = workspace.Write("locked.bin", [0x10, 0x11, 0x12, 0x13]);
        // A General Merge row shows only inspection problems; an exclusive handle makes inspection fail.
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, locked,
                TestContext.Current.CancellationToken);
            await host.SettleAsync();
        }
        Assert.True(mapping.HasIssue);
        GeneralMappingRow row = Assert.Single(Rows(host), control => ReferenceEquals(control.DataContext, mapping));
        Border issue = row.FindControl<Border>("MappingIssue")!;
        Assert.True(issue.IsEffectivelyVisible);
        Assert.Contains("error", issue.Classes);
        Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(issue));
        Assert.Equal(mapping.IssueMessage, Assert.Single(issue.GetVisualDescendants().OfType<TextBlock>()).Text);
        Assert.False(string.IsNullOrWhiteSpace(mapping.IssueMessage));
        row.BringIntoView();
        host.Render();
        AssertContained(new Rect(host.Bounds(MainScroll(host)).Position, MainScroll(host).Viewport), host.Bounds(issue));
    }

    /// <summary>Projects an owner-produced rejected admission to isolate finding-to-table navigation.</summary>
    [AvaloniaTheory]
    [InlineData(960)]
    [InlineData(1280)]
    public async Task PublishedFindingScrollsToAndMarksItsMapping(int width)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-mapping-table-finding");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, height: 640);
        await host.LoadGeneralAsync(workspace);
        CompositionIssueSnapshotIdentity identity = host.Shell.Merge.Issues.Projection.Snapshot!.Identity;
        for (int index = 0; index < 8; index++)
        {
            host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        }
        GeneralMergeMappingViewModel mapping = host.Shell.Merge.GeneralMergeMappings[^1];
        mapping.TargetStartAddress = "0x40000";
        mapping.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("past-end.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        GeneralAuthoringAdmissionResult admission = Assert.IsType<GeneralAuthoringAdmissionResult>(host.Shell.Merge.GeneralMergeAdmission);
        Assert.NotEmpty(admission.Issues);
        // Failed drafts do not publish an active session. Supply the owner's admission to the
        // public projector so this UI test covers navigation without changing that contract.
        CapabilityActionAvailability availability = new([]);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, availability), [], generalAdmission: new(identity, admission));
        host.Shell.Merge.Issues.Projection.Publish(snapshot, host.Shell.Text);
        host.Render();
        GeneralMappingRow row = Assert.Single(Rows(host), control => ReferenceEquals(control.DataContext, mapping));
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList list = view.FindControl<IssueList>("MergeIssues")!;
        IssueListItem[] findings = [.. host.Shell.Merge.Issues.Projection.Model!.Issues.Where(
            item => host.Shell.Merge.Issues.Projection.MappingRowIdsFor(item.Key).Contains(mapping.MappingId))];
        Assert.NotEmpty(findings);
        ScrollViewer scroll = MainScroll(host);
        scroll.Offset = default;
        host.Render();
        Control? focused = host.Window.FocusManager!.GetFocusedElement() as Control;
        list.SelectedKey = findings[0].Key;
        host.Render();
        Assert.Contains("issueSelected", row.Classes);
        Assert.Same(focused, host.Window.FocusManager.GetFocusedElement());
        Assert.False(row.IsKeyboardFocusWithin);
        Assert.True(scroll.Offset.Y > 0);
        Rect viewport = new(host.Bounds(scroll).Position, scroll.Viewport);
        AssertContained(viewport, host.Bounds(row));
        list.SelectedKey = null;
        host.Render();
        Assert.DoesNotContain("issueSelected", row.Classes);
    }

    private static async Task AddSourceAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace,
        string name, string target)
    {
        Button add = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => ReferenceEquals(button.Command, host.Shell.Merge.AddGeneralMergeMappingCommand));
        add.Command!.Execute(null);
        GeneralMergeMappingViewModel mapping = host.Shell.Merge.GeneralMergeMappings[^1];
        mapping.TargetStartAddress = target;
        mapping.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write(name, [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }

    private static GeneralMappingRow[] Rows(MergeOutputLayoutTestHost host)
    {
        return [.. host.Window.GetVisualDescendants().OfType<GeneralMappingRow>()
            .Where(static row => row.IsEffectivelyVisible && row.DataContext is GeneralMergeMappingViewModel)];
    }

    private static TextBox[] Editors(GeneralMappingRow row)
    {
        return [.. row.GetVisualDescendants().OfType<TextBox>()
            .Where(static editor => editor.IsEffectivelyVisible && editor.Classes.Contains("addressInput"))];
    }

    private static ScrollViewer MainScroll(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<ScrollViewer>(),
            static scroll => scroll.Name == "MergeMainScroll");
    }

    private static void AssertContained(Rect viewport, Rect bounds)
    {
        Assert.True(bounds.Left >= viewport.Left - 0.5 && bounds.Right <= viewport.Right + 0.5,
            $"Column {bounds} exceeds viewport {viewport} horizontally.");
        Assert.True(bounds.Top >= viewport.Top - 0.5 && bounds.Bottom <= viewport.Bottom + 0.5,
            $"Row {bounds} exceeds viewport {viewport} vertically.");
    }
}
