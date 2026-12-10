// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises shell navigation and accepted workflow ownership.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Characterizes the existing Merge gap through actual delayed confirmation and complete output delivery.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MergeClearRetainsAcceptedSessionThroughDelayedDelivery(bool ab)
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-clear-evidence");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        MainWindowViewModel shell = ab
            ? await CreateLoadedFormatAbViewModelAsync(workspace, host, outputNaming: naming)
            : await CreateGeneralMergeClearEvidenceAsync(workspace, host, naming);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        string baselinePath = workspace.PathFor("before-clear.bin");
        await shell.Merge.BuildMergeAsync(baselinePath);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        CompositionRunContext captured = shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(preparing.IsCompleted);
            if (ab)
            {
                shell.ShowHomeCommand.Execute(null);
                Assert.True(shell.Navigation.IsNavigationClearConfirmationOpen);
                shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
                Assert.All(shell.Merge.AbMergeSlots, static slot => Assert.False(slot.HasFile));
            }
            else
            {
                Assert.Single(shell.Merge.GeneralMergeMappings).FilePath = null;
                Assert.False(shell.Merge.CanBuildMerge);
            }
            Assert.True(captured.IsPublicationCurrent);
            Assert.Same(accepted, shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode).AcceptedSession);
        }
        finally
        {
            naming.Release.SetResult();
            await preparing;
        }

        Assert.True(shell.OutputDelivery.IsOpen);
        shell.OutputDelivery.SetParentDirectory(workspace.Root);
        string stalePath = workspace.PathFor("after-clear.bin");
        await shell.OutputDelivery.ConfirmLooseAsync(stalePath, null, false, false);
        Assert.True(shell.Merge.RunState.LastRunResult.Succeeded, shell.Merge.RunState.LastRunResult.Detail);
        Assert.Equal(File.ReadAllBytes(baselinePath), File.ReadAllBytes(stalePath));
    }

    private static async Task<MainWindowViewModel> CreateGeneralMergeClearEvidenceAsync(
        TempWorkspace workspace, CompositionHostServices host, HeldOutputPreparation naming)
    {
        PresentationHostServices services = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x20";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.Length = "0x2";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x20, 0x21]), TestContext.Current.CancellationToken);
        return shell;
    }
}
