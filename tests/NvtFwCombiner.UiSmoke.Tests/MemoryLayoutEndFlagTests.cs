using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real TP observations reach the shared two-level rows and bars.</summary>
public sealed class MemoryLayoutEndFlagTests
{
    /// <summary>The four states retain their localized facts, marker geometry and accessibility.</summary>
    [AvaloniaTheory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public async Task FourStatesAnnotateExistingNodesAndBars(int state, bool darkChinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("layout-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese);
        if (state == 4) { await host.LoadStandardAsync(); }
        else
        {
            host.Shell.WorkflowSession.SelectedIc = "NT51950";
            using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
            JsonElement inputs = golden.CaseByIc("51950", "51950-dp-256k").GetProperty("inputs");
            foreach (FirmwareSlotViewModel slot in host.Shell.Merge.MergeSlots.ToArray())
            {
                if (state == 1 && slot.AddressSpaceId == "tp-input") { continue; }
                if (!inputs.TryGetProperty(slot.AddressSpaceId!, out JsonElement input)) { continue; }
                string path = golden.ManifestPath(input);
                if (state == 3 && slot.AddressSpaceId == "tp-input")
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    bytes.AsSpan(0x36000, 0x1000).CopyTo(bytes.AsSpan(0x34000));
                    bytes.AsSpan(0x36FFC, 4).Clear();
                    path = workspace.Write("moved-tp.bin", bytes);
                }
                await host.Shell.WorkflowSession.SetSlotFileAsync(slot.SlotId, path, TestContext.Current.CancellationToken);
            }
            await host.SettleAsync();
        }
        MemoryLayoutSnapshot layout = Assert.IsType<MemoryLayoutSnapshot>(host.Model.Layout);
        MemoryLayoutEndFlag actual = Assert.Single(layout.EndFlags, flag => !flag.IsExpected);
        Assert.Equal(state == 1, actual.IsPending);
        Assert.Equal(state == 3, actual.IsMismatch);
        if (state is 2 or 3)
        {
            Assert.Equal(state == 2 ? 0x36FFC : 0x34FFC, actual.Marker);
            Assert.Equal(0x36FFC, actual.ExpectedMarker);
        }
        if (state == 4) { _ = Assert.NotNull(actual.Marker); Assert.Null(actual.ExpectedMarker); }
        OutputLayoutNodeViewModel attached = Assert.Single(host.Model.Nodes.SelectMany(root => root.Children.Prepend(root)),
            node => node.Node.EndFlags.Contains(actual));
        string text = Assert.Single(attached.Facts, fact => fact.Label == host.Shell.Text.GetMemoryEndFlagTitle(actual)).Value;
        Assert.Contains(state == 1 ? darkChinese ? "待定位" : "position pending"
            : state == 3 ? "-8192" : state == 4 ? darkChinese ? "規則位置未提供" : "rule position not provided"
            : darkChinese ? "符合規則位置" : "matches rule position", text);
        // The row label already says "end flag", so the value starts at the address and fits one line.
        if (state != 1) { Assert.StartsWith(OutputLayoutPanelText.Address(actual.Marker!.Value) + " · ", text, StringComparison.Ordinal); }
        Assert.Equal(state == 3, attached.HasWarning);
        int errors = host.Model.ErrorCount;
        int warnings = host.Model.WarningCount;
        bool ready = host.Shell.Merge.CanBuildMerge;
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        OutputLayoutNodeViewModel root = host.Model.Nodes.Single(root => root == attached || root.Children.Contains(attached));
        tree.OpenPath = root == attached ? [root.Id] : [root.Id, attached.Id];
        host.Render();
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == text);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<Button>(), button =>
            ReferenceEquals(button.DataContext, attached) && (AutomationProperties.GetName(button) ?? string.Empty).Contains(text, StringComparison.Ordinal));
        AssertMarkers(host.Panel, attached);
        Assert.Equal(errors, host.Model.ErrorCount);
        Assert.Equal(warnings, host.Model.WarningCount);
        Assert.Equal(ready, host.Shell.Merge.CanBuildMerge);
    }

    /// <summary>Independent AB inputs retain their bank-specific positions in the shared components.</summary>
    [AvaloniaFact]
    public async Task AbBanksKeepTheirOwnFlagsAndOutputPositions()
    {
        using TempWorkspace workspace = TempWorkspace.Create("layout-ab-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync("NT51950", "nt51950-ab-boe-d82t80");
        MemoryLayoutEndFlag[] flags = [.. host.Model.Layout!.EndFlags.Where(flag => !flag.IsExpected)];
        Assert.Equal([0x36FFCL, 0x76FFCL], flags.Select(flag => flag.Marker!.Value));
        Assert.Equal(2, flags.Select(flag => flag.SlotId).Distinct().Count());
        foreach (MemoryLayoutEndFlag flag in flags)
        {
            OutputLayoutNodeViewModel node = Assert.Single(host.Model.Nodes.SelectMany(root => root.Children.Prepend(root)),
                node => node.Node.EndFlags.Contains(flag));
            OutputLayoutNodeViewModel root = host.Model.Nodes.Single(root => root == node || root.Children.Contains(node));
            host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.OpenPath = root == node ? [root.Id] : [root.Id, node.Id];
            host.Render();
            AssertMarkers(host.Panel, node);
            Assert.Contains(OutputLayoutPanelText.Address(flag.Marker!.Value), node.AccessibleName);
        }
    }

    /// <summary>A discontiguous node places its annotation in concatenated range coordinates.</summary>
    [AvaloniaFact]
    public void MarkerUsesItsPositionInsideTheNodeSegment()
    {
        MemoryLayoutEndFlag flag = new("tp", new("flash", new(220, 10)), 228, 228, false, false);
        MemoryLayoutNode node = new("tp", MemoryLayoutNodeKind.Input, "flash", [new(0, 100), new(200, 100)],
            MemoryArtifactKind.Tp, "tp", null, null, [], endFlags: [flag]);
        using OutputLayoutTreeTestHost host = new(nodes: [node]);
        OutputLayoutNodeViewModel model = Assert.Single(host.Tree.Nodes);
        AssertMarkers(host.Window, model);
        host.Click(host.Row("0"));
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.Text == model.Facts[^1].Value);
    }

    /// <summary>Reference inspection retains independent bank facts even outside the published replacement tree.</summary>
    [AvaloniaFact]
    public async Task AbReferenceFlagsRemainFactsWhenNoPublishedNodeContainsThem()
    {
        using TempWorkspace workspace = TempWorkspace.Create("layout-reference-ab-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowReplaceCommand.Execute(null);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host.Shell, AbCtrlRamBankSelection.Both);
        await host.Shell.Replace.Inspection.ActiveTask;
        host.Render();
        Assert.Equal([0x2EFFCL, 0x6EFFCL], host.Model.Layout!.EndFlags.Where(flag => !flag.IsExpected).Select(flag => flag.Marker!.Value));
        Assert.All(host.Model.Layout.EndFlags, flag => Assert.True(flag.IsSourcePosition));
        Assert.All(host.Model.Nodes.SelectMany(root => root.Children.Prepend(root)), node => Assert.Empty(node.Node.EndFlags));
    }

    /// <summary>Compiled placement is compared against the inspected source inside an existing replacement node.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CascadeReferenceUsesCompiledPlacementAndSourceObservation(bool moved)
    {
        using TempWorkspace workspace = TempWorkspace.Create("layout-cascade-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51932-diffdlm-nf-mask-cascade4-20260727");
        string reference = Input("expected-output");
        if (moved)
        {
            byte[] bytes = File.ReadAllBytes(reference);
            bytes.AsSpan(0x31000, 0x1000).CopyTo(bytes.AsSpan(0x32000));
            bytes.AsSpan(0x31000, 0x1000).Clear();
            reference = workspace.Write("moved-reference.bin", bytes);
        }
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow", "ctrlram-replace", "--ic", "NT51932", "--ic-num", "cascade_2to8",
            "--base", reference, "--ctrlram", "replace-ctrlram-normal=" + Input("normal-ctrlram-input"),
            "--ctrlram", "replace-ctrlram-diff=" + Input("diffdlm-input")]);
        Assert.Empty(options.Issues);
        host.Shell.ShowHomeCommand.Execute(null);
        await MainWindow.ApplyCtrlRamLaunchAsync(host.Shell, options.CtrlRam!, TestContext.Current.CancellationToken);
        await host.Shell.Replace.Inspection.ActiveTask;
        host.Render();
        MemoryLayoutEndFlag flag = Assert.Single(host.Model.Layout!.EndFlags, flag => !flag.IsExpected);
        Assert.Equal(moved ? 0x32FFC : 0x31FFC, flag.Marker);
        Assert.Equal(0x31FFC, flag.ExpectedMarker);
        Assert.Equal(moved, flag.IsMismatch);
        Assert.True(flag.IsSourcePosition);
        OutputLayoutNodeViewModel node = Assert.Single(host.Model.Nodes.SelectMany(root => root.Children.Prepend(root)),
            node => node.Node.EndFlags.Contains(flag));
        OutputLayoutNodeViewModel root = host.Model.Nodes.Single(root => root == node || root.Children.Contains(node));
        host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!.OpenPath = root == node ? [root.Id] : [root.Id, node.Id];
        host.Render();
        AssertMarkers(host.Panel, node);
        Assert.Contains("source file position", node.AccessibleName);

        string Input(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(fixture.GetProperty("artifacts").EnumerateArray()
                .Single(artifact => artifact.GetProperty("artifactId").GetString() == id));
        }
    }

    private static void AssertMarkers(Control panel, OutputLayoutNodeViewModel node)
    {
        Rectangle[] markers = [.. panel.GetVisualDescendants().OfType<Rectangle>().Where(marker =>
            marker.Classes.Contains("layoutEndFlagMarker") && node.Node.EndFlags.Contains((MemoryLayoutEndFlag)marker.DataContext!))];
        Assert.Equal(node.Node.EndFlags.Count, markers.Length);
        foreach (Rectangle marker in markers)
        {
            MemoryLayoutEndFlag flag = (MemoryLayoutEndFlag)marker.DataContext!;
            Assert.NotNull(marker.Stroke);
            Assert.Equal(flag.IsPending || flag.IsExpected, marker.StrokeDashArray is { Count: > 0 });
            Assert.Equal(flag.IsPending || flag.IsExpected, marker.Fill is null);
            double position = flag.IsPending ? flag.OutputRange.Range.Start : flag.IsExpected ? flag.ExpectedMarker!.Value : flag.Marker!.Value;
            long preceding = node.Node.Ranges.TakeWhile(range => !range.Contains(flag.OutputRange.Range)).Sum(range => range.Length);
            ByteRange containing = node.Node.Ranges.Single(range => range.Contains(flag.OutputRange.Range));
            double width = marker.GetVisualParent()!.Bounds.Width;
            double expected = Math.Clamp(width * (preceding + position - containing.Start) / node.Length, 0, Math.Max(0, width - marker.Bounds.Width));
            Assert.InRange(Math.Abs(expected - marker.Bounds.X), 0, 0.5);
            Assert.True(marker.Bounds.Width >= 2);
            if (flag.IsMismatch) { Assert.True(node.HasWarning); Assert.NotEmpty(node.ProblemLabel); }
        }
    }
}
