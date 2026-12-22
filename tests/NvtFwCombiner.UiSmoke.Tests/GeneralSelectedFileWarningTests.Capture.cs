// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Records the real Customized Merge page after both selected-file warnings.</summary>
public sealed partial class GeneralSelectedFileWarningTests
{
    /// <summary>The same synthetic accepted inputs and frame names are used before and after the change.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CaptureCustomizedMergeSelectedFileWarnings(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, chinese: chinese);
        await LoadChangedAndUnavailableAsync(host, workspace);
        string output = workspace.PathFor("output.bin");
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(output);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.Equal(2, host.Shell.Reports.LoadedReport.Issues.Count);
        host.Shell.ShowMergeCommand.Execute(null);
        host.Render();
        host.Window.GetVisualDescendants().OfType<IssueList>().Single().BringIntoView();
        host.Render();
        host.Capture($"gmwarn-light-{(chinese ? "zh-TW" : "en")}");
    }

    private static async Task LoadChangedAndUnavailableAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace)
    {
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.GeneralMergeOutputLength = "0x10";
        host.Shell.Merge.GeneralMergeMappings[0].TargetStartAddress = "0x0";
        host.Shell.Merge.AddGeneralMergeMapping();
        GeneralMergeMappingViewModel missing = host.Shell.Merge.GeneralMergeMappings[1];
        missing.TargetStartAddress = "0x8";
        missing.Length = "0x4";
        string missingPath = workspace.Write("unavailable.bin", [0x30, 0x31, 0x32, 0x33]);
        await host.Shell.WorkflowSession.SetSlotFileAsync(missing.MappingId, missingPath,
            TestContext.Current.CancellationToken);
        await host.SettleAsync();
        _ = workspace.Write("source.bin", [0x20, 0x21, 0x22, 0x23]);
        File.Move(missingPath, workspace.PathFor("moved.bin"));
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
    }
}
