// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Final Standard Merge source labels in the shared memory display.</summary>
public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Standard rows and assistive details show TP for the TP range and DP elsewhere across languages.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000, "English")]
    [InlineData("NT51950", 0x40000, "Traditional Chinese")]
    [InlineData("NT51951", 0x80000, "English")]
    [InlineData("NT51951", 0x80000, "Traditional Chinese")]
    public void StandardCoverageShowsFinalSourcesAcrossLanguages(
        string icId, int capacity, string language)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(language);
        using TempWorkspace workspace = TempWorkspace.Create("overlay-source-labels");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = icId;
        viewModel.SetSlotFile("merge-dp", workspace.Write("dp.bin", new byte[capacity]));

        viewModel.SelectedLanguage = language;

        Assert.NotEmpty(viewModel.Merge.OutputLayout.Current.Rows);
        Assert.All(viewModel.Merge.OutputLayout.Current.Rows, row => Assert.Equal(
            row.RangeLabel == "0x0A000-0x36FFF (len 0x2D000)" ? "TP BIN" : "DP BIN", row.AfterSource));
        Assert.NotEmpty(viewModel.Merge.OutputLayout.Current.CoverageSegments);
        Assert.All(viewModel.Merge.OutputLayout.Current.CoverageSegments, segment =>
        {
            string expectedSources = segment.RangeLabel == "0x0A000-0x36FFF (len 0x2D000)" ? "TP BIN" : "DP BIN";
            Assert.Equal(expectedSources, segment.SourceLabel);
            Assert.Contains(expectedSources, segment.AccessibleDetail, StringComparison.Ordinal);
        });
    }

    /// <summary>Loaded TP owns the TP range in rows and assistive details in both languages.</summary>
    [Theory]
    [InlineData("English")]
    [InlineData("Traditional Chinese")]
    public async Task StandardCoverageShowsLoadedTpAsFinalSource(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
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

        MemoryCoverageSegmentViewModel tp = Assert.Single(
            viewModel.Merge.OutputLayout.Current.CoverageSegments,
            static segment => segment.RangeLabel == "0x0A000-0x36FFF (len 0x2D000)");
        Assert.Equal("TP BIN", tp.SourceLabel);
        Assert.Contains("TP BIN", tp.AccessibleDetail, StringComparison.Ordinal);
        Assert.Contains(viewModel.Merge.OutputLayout.Current.Rows, row => row.AfterSource == "TP BIN");
    }
}
