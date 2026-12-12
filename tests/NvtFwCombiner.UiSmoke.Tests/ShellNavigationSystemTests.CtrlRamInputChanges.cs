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
    /// <summary>Every changed CtrlRAM input revokes a delayed proposal and permits an equivalent fresh build.</summary>
    [Theory]
    [InlineData(false, "page", false)]
    [InlineData(true, "page", false)]
    [InlineData(false, "base", false)]
    [InlineData(true, "base", false)]
    [InlineData(false, "slot", false)]
    [InlineData(true, "slot", false)]
    [InlineData(false, "base", true)]
    [InlineData(true, "base", true)]
    [InlineData(false, "slot", true)]
    [InlineData(true, "slot", true)]
    public async Task CtrlRamInputChangeRejectsDelayedOutputAndReselectionMatchesFreshBuild(
        bool ab, string change, bool cancelInspection)
    {
        ArgumentNullException.ThrowIfNull(change);
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-input-change");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices configured = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        (_, MainWindowViewModel shell, BlockingInspectionReader reader) =
            CreateCatalogInspectionViewModel("ctrlram-input-change", configured);
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        await (ab
            ? ReplaceOutputLayoutScenarios.LoadAbAsync(shell, AbCtrlRamBankSelection.Both)
            : XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
                shell, TestContext.Current.CancellationToken));
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        CompositionRunContext captured = shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        using CancellationTokenSource cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        string basePath = Assert.IsType<string>(shell.Replace.ReplaceBaseSlot.FilePath);
        Dictionary<string, string> inputs = shell.Replace.ReplaceSlots
            .Where(static slot => slot.HasFile && slot.SlotId != CompositionSlotIds.ReplaceBase)
            .ToDictionary(static slot => slot.SlotId, static slot => Assert.IsType<string>(slot.FilePath));
        Task<bool> preparing = shell.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted);
        Task changing = Task.CompletedTask;
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(preparing.IsCompleted);
            changing = ChangeCtrlRamInputAsync(shell, reader, workspace, change, basePath,
                inputs.Keys.First(), cancellation.Token);
            await (change == "page"
                ? changing
                : reader.InspectionEntered.Task.WaitAsync(TestContext.Current.CancellationToken));
            if (cancelInspection) { cancellation.Cancel(); }
            naming.Release.SetResult();
            Assert.False(await preparing.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(shell.OutputDelivery.IsOpen);
            Assert.False(captured.IsPublicationCurrent);
            Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
            Assert.False(shell.Replace.CanBuildReplace);
        }
        finally
        {
            _ = naming.Release.TrySetResult();
            _ = reader.ReleaseInspection.TrySetResult();
            await changing;
            _ = await preparing;
        }
        if (cancelInspection)
        {
            Assert.Equal(WorkflowInspectionAttemptState.Cancelled, shell.Replace.Inspection.State);
            Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
            Assert.False(shell.Replace.CanBuildReplace);
        }

        await AssertCtrlRamReselectionMatchesFreshBuildAsync(shell, host, workspace, accepted, basePath, inputs, change);
    }

    private static Task ChangeCtrlRamInputAsync(MainWindowViewModel shell, BlockingInspectionReader reader,
        TempWorkspace workspace, string change, string basePath, string inputId, CancellationToken cancellationToken)
    {
        if (change == "page")
        {
            shell.ShowHomeCommand.Execute(null);
            Assert.True(shell.Navigation.IsNavigationClearConfirmationOpen);
            shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            Assert.Equal(ShellPage.Home, shell.SelectedPage);
            Assert.False(shell.Replace.ReplaceBaseSlot.HasFile);
            Assert.All(shell.Replace.ReplaceSlots, static slot => Assert.False(slot.HasFile));
            return Task.CompletedTask;
        }

        reader.BlockNextBatch();
        return change == "base"
            ? shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                workspace.Write("reselected-base.bin", File.ReadAllBytes(basePath)), cancellationToken)
            : shell.WorkflowSession.ClearSlotFileAsync(inputId, cancellationToken);
    }

    private static async Task AssertCtrlRamReselectionMatchesFreshBuildAsync(MainWindowViewModel shell,
        CompositionHostServices host, TempWorkspace workspace, ActiveSessionSnapshot previous, string basePath,
        Dictionary<string, string> inputs, string change)
    {
        Assert.All(inputs, input => Assert.Equal(
            change == "page" || (change == "slot" && input.Key == inputs.Keys.First()) ||
                (change == "number" && input.Key == "replace-ctrlram-nf") ? null : input.Value,
            shell.Replace.ReplaceSlots.SingleOrDefault(slot => slot.SlotId == input.Key)?.FilePath));
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        string selectedBase = shell.Replace.ReplaceBaseSlot.FilePath ?? basePath;
        await shell.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, selectedBase, TestContext.Current.CancellationToken);
        await shell.Replace.SelectCtrlRamDraftAsync(previous.DraftState as CtrlRamAuthoringDraftState);
        await RestoreCtrlRamInputsAsync(shell, inputs);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        ActiveSessionSnapshot current = Assert.IsType<ActiveSessionSnapshot>(
            shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.NotSame(previous, current);
        Assert.False(await shell.Replace.RequestBuildOutputDeliveryAsync(exactSession: previous));
        string recoveredOutput = workspace.PathFor("recovered.bin");
        Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
        await shell.ConfirmLooseBuildAsync(recoveredOutput);
        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);

        MainWindowViewModel fresh = await PresentationTestHost.CreateViewModelAsync(host, TestContext.Current.CancellationToken);
        OpenReplace(fresh, ExperienceIds.CtrlRamReplace);
        fresh.WorkflowSession.SelectedIc = shell.WorkflowSession.SelectedIc;
        fresh.WorkflowSession.SelectedNumber = shell.WorkflowSession.SelectedNumber;
        await fresh.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, selectedBase, TestContext.Current.CancellationToken);
        await fresh.Replace.SelectCtrlRamDraftAsync(current.DraftState as CtrlRamAuthoringDraftState);
        await RestoreCtrlRamInputsAsync(fresh, inputs);
        Assert.True(fresh.Replace.CanBuildReplace, fresh.Replace.ReplaceReadinessStatus);
        string freshOutput = workspace.PathFor("fresh.bin");
        Assert.True(await fresh.Replace.RequestCtrlRamBuildSettingsAsync());
        await fresh.ConfirmLooseBuildAsync(freshOutput);
        Assert.True(fresh.RunSession.LastRunResult.Succeeded, fresh.RunSession.LastRunResult.Detail);
        Assert.Equal(File.ReadAllBytes(freshOutput), File.ReadAllBytes(recoveredOutput));
    }
}
