// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises accepted General workflow inputs and output ownership.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>Every source mutation revokes retained naming before recapture can finish.</summary>
    [AvaloniaTheory]
    [InlineData("clear")]
    [InlineData("remove")]
    [InlineData("picker")]
    [InlineData("drop")]
    [InlineData("same-path")]
    public async Task GeneralMergeMutationRejectsOutputDuringRecapture(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        using var workspace = TempWorkspace.Create("customized-merge-revocation");
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        DelayedGeneralAuthoring delayed = new(host.GeneralAuthoring) { DelayMergePreparation = false };
        ShellNavigationSystemTests.HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion, host, _ => delayed, outputNaming: naming);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel first = Assert.Single(shell.Merge.GeneralMergeMappings);
        first.Length = "2";
        string firstPath = workspace.Write("first.bin", [1, 2]);
        await shell.WorkflowSession.SetSlotFileAsync(first.MappingId, firstPath, TestContext.Current.CancellationToken);
        shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = shell.Merge.GeneralMergeMappings[^1];
        second.TargetStartAddress = "4";
        second.Length = "2";
        await shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("second.bin", [3, 4]), TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        _ = await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        delayed.DelayMergePreparation = true;
        Task selection = Task.CompletedTask;
        try
        {
            switch (change)
            {
                case "clear":
                    first.FilePath = null;
                    break;
                case "remove":
                    shell.WorkflowSession.RemoveGeneralMappingRow(first);
                    break;
                case "picker":
                    WorkflowPickerSelectionLease lease = Assert.IsType<WorkflowPickerSelectionLease>(
                        shell.WorkflowSession.BeginFirmwarePickerSelection(first.MappingId, first));
                    selection = shell.WorkflowSession.SetSlotFileFromPickerAsync(lease,
                        workspace.Write("picked.bin", [5, 6]), TestContext.Current.CancellationToken);
                    break;
                case "drop":
                    // The mapping drop handler dispatches this same typed selection entry point.
                    selection = shell.WorkflowSession.SetSlotFileAsync(first.MappingId,
                        workspace.Write("dropped.bin", [5, 6]), TestContext.Current.CancellationToken);
                    break;
                case "same-path":
                    selection = shell.WorkflowSession.SetSlotFileAsync(first.MappingId, firstPath, TestContext.Current.CancellationToken);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(change));
            }
            await delayed.FirstPreparationStarted.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(shell.Merge.Inspection.ActiveTask.IsCompleted);
            naming.Release.SetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
            string output = workspace.PathFor("stale.bin");
            await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(output)));
            Assert.False(File.Exists(output));
            Assert.False(shell.OutputDelivery.IsOpen);
        }
        finally
        {
            _ = naming.Release.TrySetResult();
            delayed.ReleaseFirstPreparation();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
            await selection.WaitAsync(TestContext.Current.CancellationToken);
            await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        }
    }
}
