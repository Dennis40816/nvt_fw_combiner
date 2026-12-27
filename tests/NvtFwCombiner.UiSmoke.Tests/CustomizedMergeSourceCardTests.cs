using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Data.Converters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.CustomizedMergeEmptyRowTests;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Production source-card geometry, selection state, focus and explicit ready wording.</summary>
public sealed class CustomizedMergeSourceCardTests
{
    /// <summary>A message under the fields makes the card taller without moving its actions onto a field.</summary>
    [AvaloniaFact]
    public async Task SourceActionsStayPutWhenTheCardShowsAnError()
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-error");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: 940, height: 1100, dark: false, chinese: false);
        await host.LoadGeneralAsync(workspace);
        FirmwareSlotCard card = Assert.Single(Cards(host));
        Button[] actions = [card.FindControl<Button>("BrowseButton")!, card.FindControl<Button>("ClearButton")!];
        Point[] before = [.. actions.Select(button => button.TranslatePoint(default, Frame(card))!.Value)];
        double height = card.Bounds.Height;
        TextBox[] fields = [.. card.GetVisualDescendants().OfType<TextBox>().Where(box => box.IsEffectivelyVisible)];

        fields[1].Text = "0x";
        await host.SettleAsync();

        Assert.True(card.Bounds.Height > height);
        Assert.Equal(before, actions.Select(button => button.TranslatePoint(default, Frame(card))!.Value));
        Assert.All(actions, button => Assert.DoesNotContain(fields, box => host.Bounds(box).Intersects(host.Bounds(button))));
    }

    /// <summary>Loaded and empty sources use the same card at narrow and wide widths in both languages.</summary>
    [AvaloniaTheory]
    [InlineData(960, false, false)]
    [InlineData(960, true, true)]
    [InlineData(940, false, true)]
    [InlineData(940, true, false)]
    [InlineData(1280, false, true)]
    [InlineData(1280, true, false)]
    public async Task SourceCardsKeepApprovedGeometryAndLocalizedStates(int width, bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-geometry");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: width, height: 1100, dark: dark, chinese: chinese);
        host.Window.WindowState = WindowState.Normal;
        host.Window.Width = width;
        await host.LoadGeneralAsync(workspace);
        SourceCardTextResources text = new(host.Shell.Text.Language);
        FirmwareSlotCard loaded = Assert.Single(Cards(host));
        Assert.Equal(chinese ? "來源 1" : "Source 1", loaded.FindControl<TextBlock>("SlotTitle")!.Text);
        Assert.Contains(loaded.GetVisualDescendants().OfType<TextBlock>(), item => item.Text == text.Loaded);
        ToggleButton badge = Assert.Single(loaded.GetVisualDescendants().OfType<ToggleButton>(),
            item => item.Classes.Contains("slotStateAction"));
        Assert.True(badge.IsVisible);
        Assert.Contains("verified", badge.Classes);
        Assert.Contains(loaded.GetVisualDescendants().OfType<Button>(), button =>
            button.Classes.Contains("fileRevealAction") && button.IsVisible);
        AssertActions(loaded);
        MergeWorkspace merge = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = merge.FindControl<IssueList>("MergeIssues")!;
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Assert.Equal(text.NoSourceIssues, issues.EmptyMessage);
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<TextBlock>(), item =>
            item.IsEffectivelyVisible && item.Classes.Contains("readinessText"));

        GeneralMergeSources sources = Assert.Single(host.Window.GetVisualDescendants().OfType<GeneralMergeSources>());
        Button add = sources.FindControl<Button>("AddSourceButton")!;
        Assert.Equal(text.AddSource, AutomationProperties.GetName(add));
        _ = Assert.Single(add.GetVisualDescendants().OfType<Rectangle>(), shape => shape.StrokeDashArray?.Count > 0);
        Assert.True(add.TranslatePoint(default, loaded)!.Value.Y >= loaded.Bounds.Height);
        Press(host.Window, add);
        await host.SettleAsync();
        FirmwareSlotCard empty = Cards(host)[^1];
        Assert.Equal(2, Cards(host).Length);
        Assert.Equal(text.Source(2), empty.FindControl<TextBlock>("SlotTitle")!.Text);
        Assert.True(empty.FindControl<Button>("BrowseButton")!.IsFocused);
        Border frame = Frame(empty);
        Assert.Contains("sourceEmpty", frame.Classes);
        Assert.Equal(default, frame.BorderThickness);
        _ = Assert.Single(empty.GetVisualDescendants().OfType<Rectangle>(), shape =>
            shape.IsVisible && shape.StrokeDashArray?.Count > 0);
        Assert.Contains(empty.GetVisualDescendants().OfType<TextBlock>(), item => item.IsVisible && item.Text == text.EmptyFile);
        AssertActions(empty);
        // A source without a file is not part of the draft, so it does not block Build.
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Assert.Equal(text.NoSourceIssues, issues.EmptyMessage);
        GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(empty.DataContext);
        mapping.UnavailableIc = "NT12345";
        mapping.SlotName = "right";
        mapping.HasAuthoringIssue = true;
        Assert.Equal(chinese ? "此 IC 無法使用 Customized Merge。\nIC：NT12345\n請改選其他 IC。"
            : "Customized Merge is unavailable for this IC.\nIC: NT12345\nSelect another IC.", mapping.FileSelectionAvailabilityMessage);
        host.Render();
        Assert.Contains(empty.GetVisualDescendants().OfType<TextBlock>(), item =>
            item.IsEffectivelyVisible && item.Text == mapping.FileSelectionAvailabilityMessage);
        Assert.Contains(empty.GetVisualDescendants().OfType<TextBlock>(), item =>
            item.IsEffectivelyVisible && item.Text == mapping.IssueMessage);
        mapping.UnavailableIc = null;
        mapping.SlotName = null;
        mapping.HasAuthoringIssue = false;
        host.Render();
        Button browse = empty.FindControl<Button>("BrowseButton")!;
        Assert.True(browse.Focus());
        Tab(host.Window);
        Assert.True(empty.FindControl<Button>("ClearButton")!.IsFocused);
        Assert.DoesNotContain(empty.GetVisualDescendants().OfType<TextBox>(), item => item.IsEffectivelyVisible);
        Tab(host.Window);
        Assert.True(add.IsFocused);
        Assert.True(loaded.FindControl<Button>("BrowseButton")!.Focus());
        Tab(host.Window);
        Assert.True(loaded.FindControl<Button>("ClearButton")!.IsFocused);
        TextBox[] editors = [.. loaded.GetVisualDescendants().OfType<TextBox>().Where(item => item.IsEffectivelyVisible)];
        Assert.Equal(3, editors.Length);
        Border loadedFrame = Frame(loaded);
        foreach (TextBox editor in editors)
        {
            Tab(host.Window);
            Assert.True(editor.IsFocused);
            Assert.Equal(FontWeight.Medium, editor.FontWeight);
            Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(editor)));
            Assert.True(editor.Bounds.Width > 0);
            Point at = editor.TranslatePoint(default, loadedFrame)!.Value;
            Assert.True(at.X >= 0 && at.X + editor.Bounds.Width <= loadedFrame.Bounds.Width + 0.5);
        }
        Press(host.Window, empty.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();
        _ = Assert.Single(Cards(host));
        Assert.True(loaded.FindControl<Button>("BrowseButton")!.IsFocused);
        Assert.Equal(text.NoSourceIssues, issues.EmptyMessage);
        host.Capture($"source-cards-{width}-{dark}-{chinese}");
        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Render();
        Assert.Equal(chinese ? "Source 1" : "來源 1", loaded.FindControl<TextBlock>("SlotTitle")!.Text);
        Assert.Equal(chinese ? "+ Add source" : "+ 新增來源", AutomationProperties.GetName(add));
        GeneralMergeSourceFields fields = Assert.Single(loaded.GetVisualDescendants().OfType<GeneralMergeSourceFields>());
        TextBox[] localizedEditors = [.. fields.GetVisualDescendants().OfType<TextBox>()];
        Assert.Equal(chinese ? "Source start" : "來源起始位址", AutomationProperties.GetName(localizedEditors[0]));
        Assert.Equal(chinese ? "Output start" : "輸出起始位址", AutomationProperties.GetName(localizedEditors[1]));
    }

    /// <summary>Removing the only source clears its file and keeps the empty row with its typed ranges.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task RemovingTheOnlySourceClearsItsFileAndKeepsTheRow(bool dark, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-remove-last");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, dark: dark, chinese: chinese);
        await host.LoadGeneralAsync(workspace);
        FirmwareSlotCard card = Assert.Single(Cards(host));
        GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(card.DataContext);
        (string, string, string) ranges = (mapping.SourceStartAddress, mapping.TargetStartAddress, mapping.Length);
        Assert.True(mapping.HasFile);
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Assert.NotNull(host.Shell.Merge.OutputLayout.Current.Layout);
        host.Capture($"source-remove-last-loaded-{dark}-{chinese}");

        Press(host.Window, card.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();
        host.Capture($"source-remove-last-removed-{dark}-{chinese}");

        FirmwareSlotCard kept = Assert.Single(Cards(host));
        Assert.Same(mapping, kept.DataContext);
        Assert.False(mapping.HasFile);
        Assert.Null(mapping.AcceptedFileStamp);
        Assert.Equal(ranges, (mapping.SourceStartAddress, mapping.TargetStartAddress, mapping.Length));
        Assert.Contains("sourceEmpty", Frame(kept).Classes);
        Assert.True(kept.FindControl<Button>("BrowseButton")!.IsFocused);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.WorkflowSession.HasSelectedInputs(ShellPage.Merge));
        // The output layout no longer shows the cleared file.
        Assert.Null(host.Shell.Merge.OutputLayout.Current.Layout);

        // A second press on the empty row changes nothing.
        Press(host.Window, kept.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();
        Assert.Same(mapping, Assert.Single(host.Shell.Merge.GeneralMergeMappings));

        // The kept row takes another file of the same length and builds again.
        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("again.bin", [0x30, 0x31, 0x32, 0x33]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        _ = Assert.NotNull(mapping.AcceptedFileStamp);
        Assert.NotNull(host.Shell.Merge.OutputLayout.Current.Layout);
        Assert.True(host.Shell.Merge.CanBuildMerge);
    }

    /// <summary>A selected finding of one mapping marks that source card only.</summary>
    [AvaloniaFact]
    public async Task SelectedSourceFindingHighlightsOnlyItsCard()
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-issue-location");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[^1];
        second.TargetStartAddress = "0x7010";
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("second.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        CompositionIssueSnapshotIdentity identity = projection.Snapshot!.Identity;
        CompositionIssue warning = new("synthetic.source-warning", "Source warning.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview naming = new("fixture.bin", null, [warning],
            [new(warning, new(CompositionIssueSource.OutputNaming, warning.Code, "source"), "source",
                new CompositionIssueLocation(mappingId: second.MappingId))]);
        projection.Present(CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Merge.BuildAvailability), [], naming: new(identity, naming)), host.Shell.Text);
        host.Render();
        projection.SelectedKey = Assert.Single(projection.Model!.Issues).Key;
        host.Render();
        FirmwareSlotCard marked = Assert.Single(Cards(host), static card => card.Classes.Contains("issueSelected"));
        Assert.Same(second, marked.DataContext);
        projection.SelectedKey = null;
        host.Render();
        Assert.All(Cards(host), static card => Assert.DoesNotContain("issueSelected", card.Classes));
    }

    /// <summary>Neither a zero count nor an unfinished binding can manufacture ready wording.</summary>
    [AvaloniaFact]
    public void ReadyWordingRequiresExplicitBuildAvailabilityAndKnownFindings()
    {
        IMultiValueConverter converter = MergeWorkspace.ReadyIssueMessage;
        ShellTextResources chinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        ShellTextResources english = ShellTextResources.For(ShellLanguage.English);
        Assert.Equal(string.Empty, converter.Convert([false, null, true, chinese], typeof(string), null, CultureInfo.InvariantCulture));
        Assert.Equal(string.Empty, converter.Convert([true, AvaloniaProperty.UnsetValue, true, english], typeof(string), null, CultureInfo.InvariantCulture));
        Assert.Equal("沒有問題。來源範圍沒有重疊。", converter.Convert([true, null, true, chinese], typeof(string), null, CultureInfo.InvariantCulture));
        Assert.Equal("No issues.", converter.Convert([true, null, false, english], typeof(string), null, CultureInfo.InvariantCulture));
    }

    /// <summary>Coalesced tiny writes retain each source number and filename in the layout heading.</summary>
    [AvaloniaFact]
    public async Task AdjacentSourcesRetainEveryNameInTheLayoutList()
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-adjacent-layout");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel added = host.Shell.Merge.GeneralMergeMappings[^1];
        added.TargetStartAddress = "0x7004";
        added.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(added.MappingId,
            workspace.Write("second.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        foreach (GeneralMergeMappingViewModel mapping in host.Shell.Merge.GeneralMergeMappings)
        {
            string title = $"Source {mapping.Index} · {mapping.DisplayName}";
            Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text?.Contains(title, StringComparison.Ordinal) == true);
        }
    }

    /// <summary>Correcting an overlap preserves both accepted sources and builds their adjacent slices.</summary>
    [AvaloniaFact]
    public async Task AdjacentMappingsRecoverAfterOverlapAndBuildAcceptedSlices()
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-adjacent-build");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("standard-merge", "nt51929-gen-flash");
        string dpPath = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "dp-input"));
        string tpPath = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input"));
        string output = workspace.PathFor("adjacent.bin");
        byte[] dpBytes = await File.ReadAllBytesAsync(dpPath, cancellationToken);
        byte[] tpBytes = await File.ReadAllBytesAsync(tpPath, cancellationToken);
        byte[] expected = [.. Enumerable.Repeat((byte)0xA5, 16)];
        Array.Copy(dpBytes, 1, expected, 4, 3);
        Array.Copy(tpBytes, 0, expected, 7, 2);

        MergePresentationViewModel merge = host.Shell.Merge;
        merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        merge.GeneralMergeOutputLength = "0x10";
        merge.GeneralMergeOutputFillByte = "0xA5";
        GeneralMergeMappingViewModel dp = Assert.Single(merge.GeneralMergeMappings);
        dp.SourceStartAddress = "0x1";
        dp.TargetStartAddress = "0x4";
        dp.Length = "0x3";
        await host.Shell.WorkflowSession.SetSlotFileAsync(dp.MappingId, dpPath, cancellationToken);
        await host.SettleAsync();
        merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel tp = merge.GeneralMergeMappings[1];
        tp.TargetStartAddress = "0x7";
        tp.Length = "0x2";
        await host.Shell.WorkflowSession.SetSlotFileAsync(tp.MappingId, tpPath, cancellationToken);
        await host.SettleAsync();
        Assert.True(merge.GeneralMergeAdmission is { IsAdmitted: true });
        Assert.True(merge.CanBuildMerge);
        string[] mappingIds = [dp.MappingId, tp.MappingId];
        int[] displayOrder = [dp.Index, tp.Index];
        FileStamp dpStamp = Assert.NotNull(dp.AcceptedFileStamp);
        FileStamp tpStamp = Assert.NotNull(tp.AcceptedFileStamp);

        tp.TargetStartAddress = "0x6";
        await host.SettleAsync();
        GeneralAuthoringAdmissionResult rejected = Assert.IsType<GeneralAuthoringAdmissionResult>(merge.GeneralMergeAdmission);
        Assert.False(rejected.IsAdmitted);
        GeneralAuthoringAdmissionIssue overlap = Assert.Single(rejected.Issues,
            static issue => issue.Code == GeneralAuthoringIssueCodes.TargetIntersection);
        Assert.Equal("general.admission.target-intersection", overlap.Code);
        Assert.Equal(mappingIds.Order(StringComparer.Ordinal), overlap.MappingIds);
        Assert.Equal(new ByteRange(6, 1), overlap.Intersection);
        // The accepted session still holds the old target; the row must show the draft and its conflict.
        OutputLayoutNodeViewModel edited = Assert.Single(merge.OutputLayout.Current.Panel!.Nodes,
            node => node.Node.SourceSlotId == tp.MappingId);
        Assert.Equal([new ByteRange(6, 2)], edited.Node.Ranges);
        Assert.True(edited.HasProblem);
        Assert.Contains(edited.Problems, fact => fact.Label == host.Shell.Text.Get("OutputLayoutOverlap"));
        Assert.Contains(edited.Problems, fact => fact.Label == host.Shell.Text.Get("OutputLayoutWith"));
        Assert.False(merge.PreviewMergeCommand.CanExecute(null));
        Assert.False(merge.BuildMergeCommand.CanExecute(null));
        Assert.False(host.Shell.OutputDelivery.IsOpen);
        Assert.Empty(Directory.EnumerateFiles(workspace.Root, "*.bin"));

        tp.TargetStartAddress = "0x7";
        await host.SettleAsync();
        Assert.Equal(mappingIds, merge.GeneralMergeMappings.Select(static row => row.MappingId));
        Assert.Equal(displayOrder, merge.GeneralMergeMappings.Select(static row => row.Index));
        Assert.Equal(dpStamp, merge.GeneralMergeMappings[0].AcceptedFileStamp);
        Assert.Equal(tpStamp, merge.GeneralMergeMappings[1].AcceptedFileStamp);
        Assert.True(merge.GeneralMergeAdmission is { IsAdmitted: true });
        Assert.True(merge.PreviewMergeCommand.CanExecute(null));
        Assert.True(merge.BuildMergeCommand.CanExecute(null));
        await merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.True(merge.CanBuildMerge);
        await merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(output);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        GoldenAssert.AssertEqualsGolden(expected, await File.ReadAllBytesAsync(output, cancellationToken));
    }

    /// <summary>Removing a loaded card preserves only the surviving source in the accepted draft and layout.</summary>
    [AvaloniaFact]
    public async Task RemovingLoadedSourceKeepsOnlyTheSurvivingMapping()
    {
        using TempWorkspace workspace = TempWorkspace.Create("source-card-remove-loaded");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel removed = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel survivor = host.Shell.Merge.GeneralMergeMappings[^1];
        survivor.TargetStartAddress = "0x8000";
        survivor.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(survivor.MappingId,
            workspace.Write("survivor.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        GeneralMergeDraftState before = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        GeneralMappingDraftRow expected = Assert.Single(before.Mappings.Rows, row => row.MappingId == survivor.MappingId);
        FirmwareSlotCard card = Assert.Single(Cards(host), item => ReferenceEquals(item.DataContext, removed));

        Press(host.Window, card.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();

        Assert.Same(survivor, Assert.Single(host.Shell.Merge.GeneralMergeMappings));
        Assert.Same(survivor, Assert.Single(Cards(host)).DataContext);
        Assert.Equal(1, survivor.Index);
        GeneralMergeDraftState after = Assert.IsType<GeneralMergeDraftState>(host.Shell.Merge.CurrentIssueSession!.DraftState);
        Assert.Equal(before.OutputInitializer, after.OutputInitializer);
        // The survivor moved up, so only its binding name changes. Every other value stays.
        GeneralMappingDraftRow kept = Assert.Single(after.Mappings.Rows);
        Assert.Equal("customized-merge-map-1", kept.MappingId);
        Assert.Equal(expected.SourceReference, kept.SourceReference);
        Assert.Equal(expected.AcceptedFileStamp, kept.AcceptedFileStamp);
        Assert.Equal(expected.SourceRange, kept.SourceRange);
        Assert.Equal(expected.TargetRange, kept.TargetRange);
        ExplicitMapping beforeCopy = expected.ToGeneralMergeMapping(1, "input");
        ExplicitMapping afterCopy = kept.ToGeneralMergeMapping(0, "input");
        Assert.Equal(beforeCopy.TargetSpaceId, afterCopy.TargetSpaceId);
        Assert.Equal(beforeCopy.OverlapPolicy, afterCopy.OverlapPolicy);
        Assert.Equal(expected.Alignment, kept.Alignment);
        MemoryLayoutSegment write = Assert.Single(host.Model.Layout!.AfterSegments,
            static segment => segment.IsPlannedWrite);
        Assert.Equal(survivor.MappingId, write.SourceSlotId);
        Assert.True(host.Shell.Merge.GeneralMergeAdmission!.IsAdmitted);
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Assert.True(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));
    }

    private static void AssertActions(FirmwareSlotCard card)
    {
        Border frame = Frame(card);
        Button browse = card.FindControl<Button>("BrowseButton")!;
        Button trash = card.FindControl<Button>("ClearButton")!;
        Assert.Equal(new Size(32, 32), browse.Bounds.Size);
        Assert.Equal(new Size(32, 32), trash.Bounds.Size);
        Point left = browse.TranslatePoint(default, frame)!.Value;
        Point right = trash.TranslatePoint(default, frame)!.Value;
        Assert.Equal(10, right.X - left.X - browse.Bounds.Width, 3);
        Assert.Equal(left.Y + 16, right.Y + 16, 3);
        Assert.True(left.X > 0 && right.X + trash.Bounds.Width <= frame.Bounds.Width);
    }

    private static Border Frame(FirmwareSlotCard card)
    {
        return Assert.Single(card.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("firmwareSlot"));
    }

    private static FirmwareSlotCard[] Cards(MergeOutputLayoutTestHost host)
    {
        return [.. host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(card => card.IsEffectivelyVisible && card.DataContext is GeneralMergeMappingViewModel)];
    }

    private static void Tab(Window window)
    {
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
    }
}
