// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Declared overlay source labels in the shared memory display.</summary>
public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Overlay rows and assistive details retain every declared source in order across languages.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000, "English", "DP BIN + TP BIN")]
    [InlineData("NT51950", 0x40000, "Traditional Chinese", "DP BIN、TP BIN")]
    [InlineData("NT51951", 0x80000, "English", "DP BIN + TP BIN")]
    [InlineData("NT51951", 0x80000, "Traditional Chinese", "DP BIN、TP BIN")]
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
}
