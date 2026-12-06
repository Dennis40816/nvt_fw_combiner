// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Declared overlay source labels in the shared memory display.</summary>
public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Overlay rows and assistive details retain every declared source in order across languages.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000, "English", "DP BIN")]
    [InlineData("NT51950", 0x40000, "Traditional Chinese", "DP BIN")]
    [InlineData("NT51951", 0x80000, "English", "DP BIN")]
    [InlineData("NT51951", 0x80000, "Traditional Chinese", "DP BIN")]
    public void OverlayCoverageShowsDeclaredSourcesInOrder(
        string icId, int capacity, string language, string expectedSources)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(expectedSources);
        using TempWorkspace workspace = TempWorkspace.Create("overlay-source-labels");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = icId;
        viewModel.SetSlotFile("merge-dp", workspace.Write("dp.bin", new byte[capacity]));

        viewModel.SelectedLanguage = language;

        Assert.NotEmpty(viewModel.Merge.OutputLayout.Current.Rows);
        Assert.All(viewModel.Merge.OutputLayout.Current.Rows, row => Assert.Equal(expectedSources, row.AfterSource));
        Assert.NotEmpty(viewModel.Merge.OutputLayout.Current.CoverageSegments);
        Assert.All(viewModel.Merge.OutputLayout.Current.CoverageSegments, segment =>
        {
            Assert.Equal(expectedSources, segment.SourceLabel);
            Assert.Contains(expectedSources, segment.AccessibleDetail, StringComparison.Ordinal);
        });
    }

    /// <summary>Loaded TP contributes to rows and assistive overlay details in both languages.</summary>
    [Theory]
    [InlineData("English", "DP BIN + TP BIN")]
    [InlineData("Traditional Chinese", "DP BIN、TP BIN")]
    public async Task OverlayCoverageIncludesLoadedTpInDeclaredOrder(string language, string expectedSources)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(expectedSources);
        using TempWorkspace workspace = TempWorkspace.Create("overlay-loaded-tp-labels");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        byte[] dp = new byte[0x40000];
        dp.AsSpan(0xA000, 0x2D000).Fill(0xFF);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "merge-dp", workspace.Write("dp.bin", dp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "merge-tp", workspace.Write("tp.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)),
            TestContext.Current.CancellationToken);
        viewModel.SelectedLanguage = language;

        MemoryCoverageSegmentViewModel overlay = Assert.Single(
            viewModel.Merge.OutputLayout.Current.CoverageSegments,
            static segment => segment.RangeLabel == "0x0A000-0x36FFF (len 0x2D000)");
        Assert.Equal(expectedSources, overlay.SourceLabel);
        Assert.Contains(expectedSources, overlay.AccessibleDetail, StringComparison.Ordinal);
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row => row.AfterSource == expectedSources);
    }
}
