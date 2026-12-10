// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises shell navigation and accepted workflow ownership.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Confirmed whole-page clear revokes AB output that is still being prepared.</summary>
    [Theory]
    [InlineData("home")]
    [InlineData("merge")]
    [InlineData("replace")]
    [InlineData("hex")]
    [InlineData("back")]
    public async Task AbMergePageClearRejectsDelayedOutput(string destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using TempWorkspace workspace = TempWorkspace.Create("ab-merge-page-clear");
        CompositionHostServices host = await CreateMergeClearHostAsync(workspace);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        MainWindowViewModel shell = await CreateLoadedFormatAbViewModelAsync(workspace, host, outputNaming: naming);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        CompositionRunContext captured = shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(preparing.IsCompleted);
            if (destination == "merge")
            {
                shell.WorkflowSession.ClearSelectedInputs(ShellPage.Merge);
            }
            else
            {
                RequestMergeClearNavigation(shell, destination);
                Assert.True(shell.Navigation.IsNavigationClearConfirmationOpen);
                Assert.True(captured.IsPublicationCurrent);
                shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            }
            Assert.All(shell.Merge.AbMergeSlots, static slot => Assert.False(slot.HasFile));
            Assert.False(captured.IsPublicationCurrent);
        }
        finally
        {
            naming.Release.SetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.False(shell.OutputDelivery.IsOpen);
        string outputPath = workspace.PathFor("cleared.bin");
        await shell.OutputDelivery.ConfirmLooseAsync(outputPath, null, false, false);
        Assert.False(File.Exists(outputPath));
        Assert.False(shell.RunSession.IsRunInProgress);
    }

    /// <summary>Actions that keep Merge inputs preserve its accepted context and delayed output.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("settings")]
    [InlineData("view")]
    [InlineData("replace-clear")]
    public async Task AbMergeUnchangedInputsPreserveDelayedOutput(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        using TempWorkspace workspace = TempWorkspace.Create("ab-merge-preserved-context");
        CompositionHostServices host = await CreateMergeClearHostAsync(workspace);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        MainWindowViewModel shell = await CreateLoadedFormatAbViewModelAsync(workspace, host, outputNaming: naming);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        CompositionRunContext captured = shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            switch (action)
            {
                case "cancel":
                    shell.ShowHomeCommand.Execute(null);
                    Assert.True(shell.Navigation.IsNavigationClearConfirmationOpen);
                    shell.Navigation.CancelNavigationClearCommand.Execute(null);
                    break;
                case "settings":
                    shell.OpenSettingsCommand.Execute(null);
                    break;
                case "view":
                    shell.SelectedLanguage = "Traditional Chinese";
                    break;
                case "replace-clear":
                    shell.WorkflowSession.ClearSelectedInputs(ShellPage.Replace);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action));
            }
            Assert.True(captured.IsPublicationCurrent);
            Assert.Same(accepted, shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true).AcceptedSession);
            Assert.Contains(shell.Merge.AbMergeSlots, static slot => slot.HasFile);
        }
        finally
        {
            naming.Release.SetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
        }
        Assert.True(shell.OutputDelivery.IsOpen);
        shell.OutputDelivery.CancelCommand.Execute(null);
    }

    /// <summary>Single and batch slot clears also revoke an earlier AB output proposal.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbMergeSlotClearRejectsDelayedOutput(bool batch)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-merge-slot-clear");
        CompositionHostServices host = await CreateMergeClearHostAsync(workspace);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        MainWindowViewModel shell = await CreateLoadedFormatAbViewModelAsync(workspace, host, outputNaming: naming);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        CompositionRunContext captured = shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true);
        Task preparing = shell.Merge.RequestBuildOutputDeliveryAsync();
        try
        {
            Assert.Same(captured.AcceptedSession, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            if (!batch)
            {
                // Keep the captured proposal, but leave only the slot being cleared selected.
                // Otherwise re-inspecting TP-B revokes it even without the clear invalidation.
                FirmwareSlotSelection.Clear(Assert.Single(shell.Merge.AbMergeSlots,
                    static slot => slot.SlotId == "tp-b-input"));
                Assert.True(captured.IsPublicationCurrent);
            }
            await (batch
                ? shell.WorkflowSession.ClearSlotFilesAsync([.. shell.Merge.AbMergeSlots],
                    cancellationToken: TestContext.Current.CancellationToken)
                : shell.WorkflowSession.ClearSlotFileAsync("tp-a-input", TestContext.Current.CancellationToken));
            Assert.False(captured.IsPublicationCurrent);
        }
        finally
        {
            naming.Release.SetResult();
            await preparing.WaitAsync(TestContext.Current.CancellationToken);
        }
        Assert.False(shell.OutputDelivery.IsOpen);
        string outputPath = workspace.PathFor("cleared.bin");
        await shell.OutputDelivery.ConfirmLooseAsync(outputPath, null, false, false);
        Assert.False(File.Exists(outputPath));
    }

    private static async Task<CompositionHostServices> CreateMergeClearHostAsync(TempWorkspace workspace)
    {
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        CompositionHostServices host = CompositionHostServices.Create(environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        return host;
    }

    private static void RequestMergeClearNavigation(MainWindowViewModel shell, string destination)
    {
        switch (destination)
        {
            case "home":
                shell.ShowHomeCommand.Execute(null);
                break;
            case "replace":
                shell.ShowReplaceCommand.Execute(null);
                break;
            case "hex":
                shell.ShowHexEditorCommand.Execute(null);
                break;
            case "back":
                shell.Navigation.GoBackCommand.Execute(null);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(destination));
        }
    }
}
