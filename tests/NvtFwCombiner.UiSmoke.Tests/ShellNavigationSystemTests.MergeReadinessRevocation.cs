// Copyright (c) 2026. All rights reserved.

using System.Reflection;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises shell navigation and accepted workflow ownership.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Revoked inputs or a different mode cannot start a confirmed AB build after readiness awaits.</summary>
    [Theory]
    [InlineData("clear")]
    [InlineData("mode")]
    [InlineData("unchanged")]
    [InlineData("owned")]
    public async Task AbMergeReadinessWaitPreservesOnlyCurrentOrOwnedBuild(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        using TempWorkspace workspace = TempWorkspace.Create("ab-merge-readiness-revocation");
        CompositionHostServices host = await CreateMergeClearHostAsync(workspace);
        IAbMergeAuthoring proxy = DispatchProxy.Create<IAbMergeAuthoring, FirmwareInspectionSlotTests.GatedAbReadinessProxy>();
        FirmwareInspectionSlotTests.GatedAbReadinessProxy gate = (FirmwareInspectionSlotTests.GatedAbReadinessProxy)proxy;
        gate.Inner = host.AbMergeAuthoring;
        MainWindowViewModel shell = await CreateLoadedFormatAbViewModelAsync(workspace, host, proxy);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(shell.OutputDelivery.IsOpen);
        string output = workspace.PathFor("stale.bin");
        bool runStarted = false;
        shell.RunSession.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(CompositionRunPresentationViewModel.IsRunInProgress) &&
                shell.RunSession.IsRunInProgress && !runStarted)
            {
                runStarted = true;
                if (change == "owned")
                {
                    shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge);
                }
            }
        };
        gate.Arm();
        Task confirming = shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(output)));
        try
        {
            await gate.Started.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(shell.OutputDelivery.IsOpen);
            Assert.False(shell.RunSession.IsRunInProgress);
            if (change == "clear")
            {
                shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge);
            }
            else if (change == "mode")
            {
                shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            }
        }
        finally
        {
            gate.Release();
            await confirming.WaitAsync(TestContext.Current.CancellationToken);
        }
        bool preserved = change is "unchanged" or "owned";
        Assert.Equal(preserved, File.Exists(output));
        Assert.Equal(preserved, runStarted);
        Assert.False(shell.RunSession.IsRunInProgress);
    }
}
