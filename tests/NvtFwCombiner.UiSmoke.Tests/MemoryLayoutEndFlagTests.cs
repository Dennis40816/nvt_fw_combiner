using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real fixture inspections reach the existing expandable TP hierarchy without changing execution coverage.</summary>
public sealed class MemoryLayoutEndFlagTests
{
    /// <summary>Pending, declared hit, fallback and undeclared placement retain their distinct display facts.</summary>
    [AvaloniaTheory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public async Task EndFlagStatesUseTheInspectedPositionAndExistingChildren(int state, bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("layout-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese);
        if (state == 4) { await host.LoadStandardAsync(); }
        else
        {
            host.Shell.WorkflowSession.SelectedIc = "NT51950";
            using var golden = StandardMergeGoldenManifest.Load();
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
        MemoryCoverageSegmentViewModel[] flags = [.. Descendants(host.Model.Rows.SelectMany(row => row.Children))
            .Where(node => node.EndFlag is not null).Distinct()];
        Assert.Equal(state == 3 ? 2 : 1, flags.Length);
        MemoryCoverageSegmentViewModel actual = Assert.Single(flags, node => !node.EndFlag!.IsExpected);
        NvtFwCombiner.Application.MemoryLayout.MemoryLayoutEndFlag fact = actual.EndFlag!;
        Assert.Equal(state == 1, fact.IsPending);
        Assert.Equal(state == 3, fact.IsMismatch);
        Assert.Equal(state == 1 ? darkChinese ? "TP 搜尋範圍" : "TP search range" : "FWConfig Backup + end flag", actual.DisplayTitle);
        if (state == 1) { Assert.Equal(darkChinese ? "待定位" : "position pending", actual.SourceLabel); }
        if (state is 2 or 3)
        {
            Assert.Equal(state == 2 ? 0x36FFC : 0x34FFC, fact.Marker);
            Assert.Equal(0x36FFC, fact.ExpectedMarker);
        }
        if (state == 3)
        {
            Assert.Equal(-0x2000, fact.Marker - fact.ExpectedMarker);
            Assert.Equal(0x36000, Assert.Single(flags, node => node.EndFlag!.IsExpected).RangeStart);
            Assert.Equal(darkChinese ? "預期位置" : "Expected position", Assert.Single(flags, node => node.EndFlag!.IsExpected).DisplayTitle);
        }
        if (state == 4)
        {
            _ = Assert.NotNull(fact.Marker);
            Assert.Null(fact.ExpectedMarker);
            Assert.Contains(darkChinese ? "規則位置未提供" : "rule position not provided", actual.SourceLabel);
        }
        OutputLayoutPanelRow row = host.Model.Rows.Single(row => Descendants(row.Children).Contains(actual));
        int errors = host.Model.ErrorCount;
        int warnings = host.Model.WarningCount;
        host.Open(row.Primary);
        Assert.True(OpenPath(row.Children));
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == actual.AddressRangeLabel);
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == actual.SourceLabel);
        _ = Assert.Single(host.Inline.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == actual.SourceLabel);
        foreach (Canvas rail in host.Inline.GetVisualDescendants().OfType<Canvas>().Where(canvas => canvas.Name == "CtrlRamEndFlags"))
        {
            NvtFwCombiner.Presentation.Avalonia.Views.CtrlRamZoomBar bar = Assert.IsType<NvtFwCombiner.Presentation.Avalonia.Views.CtrlRamZoomBar>(rail.GetVisualAncestors()
                .First(control => control is NvtFwCombiner.Presentation.Avalonia.Views.CtrlRamZoomBar));
            foreach (Control paint in rail.Children)
            {
                MemoryCoverageSegmentViewModel flagNode = Assert.IsType<MemoryCoverageSegmentViewModel>(paint.DataContext);
                if (flagNode.EndFlag is { IsPending: true } or { IsExpected: true })
                {
                    Assert.Null(Assert.IsType<Panel>(paint).Children.OfType<Border>().Single().Background);
                }
                Assert.Equal(rail.Bounds.Width * (flagNode.RangeStart!.Value - bar.Lane!.Start) /
                    (bar.Lane.EndExclusive - bar.Lane.Start), Canvas.GetLeft(paint), 3);
            }
        }
        Assert.Equal(errors, host.Model.ErrorCount);
        Assert.Equal(warnings, host.Model.WarningCount);

        bool OpenPath(IReadOnlyList<MemoryCoverageSegmentViewModel> children)
        {
            foreach (MemoryCoverageSegmentViewModel node in children)
            {
                if (node != actual && !Descendants(node.ExpandableParts).Contains(actual)) { continue; }
                Button button = host.Inline.GetVisualDescendants().OfType<Button>().Single(button =>
                    button.Classes.Contains("outputLayoutMappingButton") && ReferenceEquals(button.DataContext, node));
                button.Command!.Execute(null);
                host.Render();
                if (node != actual) { Assert.True(OpenPath(node.ExpandableParts)); }
                return true;
            }
            return false;
        }
    }

    /// <summary>Each AB bank carries its own inspection and output translation.</summary>
    [AvaloniaFact]
    public async Task AbEndFlagsKeepTheirOwnBankPositions()
    {
        using var workspace = TempWorkspace.Create("layout-ab-end-flag");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync("NT51950", "nt51950-ab-boe-d82t80");
        MemoryCoverageSegmentViewModel[] flags = [.. Descendants(host.Model.Rows.SelectMany(row => row.Children)).Where(node => node.EndFlag is not null)];
        Assert.Equal([0x36FFC, 0x76FFC], flags.Select(node => node.EndFlag!.Marker));
        Assert.Equal(2, flags.Select(node => node.EndFlag!.SlotId).Distinct().Count());
    }

    /// <summary>Reference observation reaches Replace through the same TP child controls.</summary>
    [AvaloniaFact]
    public async Task ReplaceEndFlagUsesTheReferenceObservation()
    {
        using var workspace = TempWorkspace.Create("layout-replace-end-flag");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAsync(host);
        _ = Assert.Single(Descendants(host.Model.Rows.SelectMany(row => row.Children)), node => node.EndFlag is not null);
    }

    /// <summary>Both banks of an AB Reference retain their inspected flags at their own output addresses.</summary>
    [AvaloniaFact]
    public async Task ReplaceAbEndFlagsKeepTheirOwnBankPositions()
    {
        using var workspace = TempWorkspace.Create("layout-replace-ab-end-flag");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host, NvtFwCombiner.Application.Authoring.AbCtrlRamBankSelection.Both);
        foreach (bool bankB in new[] { false, true })
        {
            host.Model.Bank!.SelectBankCommand.Execute(bankB);
            host.Render();
            MemoryCoverageSegmentViewModel flag = Assert.Single(Descendants(host.Model.Rows.SelectMany(row => row.Children))
                .Where(node => node.EndFlag is not null).DistinctBy(node => node.EndFlag));
            long offset = bankB ? 0x40000 : 0;
            Assert.Equal(0x2EFFC + offset, flag.EndFlag!.Marker);
            Assert.Equal(0x2E000 + offset, flag.RangeStart);
            Assert.Equal(0x2F000 + offset, flag.RangeEndExclusive);
            Assert.True(flag.EndFlag.IsSourcePosition);
        }
    }

    /// <summary>Cascade placement uses the compiled expected address and labels the pre-run source position.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CascadeEndFlagUsesCompiledPlacementAndSourcePosition(bool moved)
    {
        using var workspace = TempWorkspace.Create("layout-cascade-end-flag");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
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
        await host.SettleAsync();
        MemoryCoverageSegmentViewModel actual = Assert.Single(Descendants(host.Model.Rows.SelectMany(row => row.Children)),
            node => node.EndFlag is { IsExpected: false });
        Assert.Equal(moved ? 0x32FFC : 0x31FFC, actual.EndFlag!.Marker);
        Assert.Equal(0x31FFC, actual.EndFlag.ExpectedMarker);
        Assert.Equal(moved, actual.EndFlag.IsMismatch);
        Assert.True(actual.EndFlag.IsSourcePosition);
        Assert.Contains("source file position", actual.SourceLabel);

        string Input(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(fixture.GetProperty("artifacts").EnumerateArray()
                .Single(artifact => artifact.GetProperty("artifactId").GetString() == id));
        }
    }

    private static IEnumerable<MemoryCoverageSegmentViewModel> Descendants(IEnumerable<MemoryCoverageSegmentViewModel> nodes)
    {
        foreach (MemoryCoverageSegmentViewModel node in nodes)
        {
            yield return node;
            foreach (MemoryCoverageSegmentViewModel child in Descendants(node.ExpandableParts)) { yield return child; }
        }
    }
}
