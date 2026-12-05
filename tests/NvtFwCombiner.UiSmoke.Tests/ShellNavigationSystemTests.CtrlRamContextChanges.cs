using System.Text.Json;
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
    /// <summary>Context rebuilds revoke held output and preserve the existing reselection flow.</summary>
    [Theory]
    [InlineData(false, "mode")]
    [InlineData(true, "mode")]
    [InlineData(false, "ic")]
    [InlineData(true, "ic")]
    [InlineData(false, "number")]
    [InlineData(true, "number")]
    [InlineData(false, "unavailable")]
    [InlineData(true, "unavailable")]
    [InlineData(false, "refresh")]
    [InlineData(true, "refresh")]
    public async Task CtrlRamContextRebuildRejectsDelayedOutputAndReselectionMatchesFreshBuild(bool ab, string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-context-change");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices configured = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        (_, MainWindowViewModel shell, BlockingInspectionReader reader) =
            CreateCatalogInspectionViewModel("ctrlram-context-change", configured);
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        if (change == "mode")
        {
            JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(
                "ctrlram-replace", "nt51926-fw200-single-auto-prj-597-20260718");
            shell.WorkflowSession.SelectedIc = "NT51926";
            await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input")),
                TestContext.Current.CancellationToken);
            await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
                CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "normal-ctrlram-input")),
                TestContext.Current.CancellationToken);
        }
        else
        {
            await (ab
                ? ReplaceOutputLayoutScenarios.LoadAbAsync(shell, AbCtrlRamBankSelection.Both)
                : XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
                    shell, TestContext.Current.CancellationToken));
        }
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        string originalIc = shell.WorkflowSession.SelectedIc;
        CompositionRunContext captured = shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        string basePath = Assert.IsType<string>(shell.Replace.ReplaceBaseSlot.FilePath);
        Dictionary<string, string> inputs = shell.Replace.ReplaceSlots
            .Where(static slot => slot.HasFile && slot.SlotId != CompositionSlotIds.ReplaceBase)
            .ToDictionary(static slot => slot.SlotId, static slot => Assert.IsType<string>(slot.FilePath));
        Task<bool> preparing = shell.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted);
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            reader.BlockNextBatch();
            switch (change)
            {
                case "mode":
                    if (ab)
                    {
                        Assert.True(shell.Replace.StageModeForWorkflowNavigation(ExperienceIds.GeneralReplace, isAuthorable: true));
                        shell.WorkflowSession.ApplyAcceptedReplaceModeContext();
                    }
                    else
                    {
                        shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                    }
                    Assert.Equal(ExperienceIds.GeneralReplace, shell.Replace.SelectedReplaceMode);
                    shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
                    break;
                case "ic":
                    shell.WorkflowSession.SelectedIc = "NT51926";
                    shell.WorkflowSession.SelectedIc = originalIc;
                    break;
                case "number":
                    shell.WorkflowSession.SelectedNumber = "cascade";
                    shell.WorkflowSession.SelectedNumber = "single";
                    break;
                case "unavailable":
                    shell.Replace.ClearUnavailableContextState();
                    Assert.False(captured.IsPublicationCurrent);
                    break;
                case "refresh":
                    shell.WorkflowSession.RefreshContextState(WorkflowInspectionOwner.Replace);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(change));
            }
            Assert.False(preparing.IsCompleted);
            naming.Release.SetResult();
            Assert.False(await preparing.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(shell.OutputDelivery.IsOpen);
            Assert.False(captured.IsPublicationCurrent);
            Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
            Assert.False(shell.Replace.CanBuildReplace);
            Assert.Equal(basePath, shell.Replace.ReplaceBaseSlot.FilePath);
            Assert.All(inputs, input => Assert.Equal(
                change == "number" && (ab || input.Key != "replace-ctrlram-nf") ? input.Value : null,
                shell.Replace.ReplaceSlots.SingleOrDefault(slot => slot.SlotId == input.Key)?.FilePath));
        }
        finally
        {
            _ = naming.Release.TrySetResult();
            _ = reader.ReleaseInspection.TrySetResult();
            _ = await preparing;
            await AwaitStableInspectionAsync(shell.Replace.Inspection);
        }
        await AssertCtrlRamReselectionMatchesFreshBuildAsync(
            shell, host, workspace, accepted, basePath, inputs, change == "number" && !ab ? "number" : change == "number" ? "retry" : "page");
    }

    /// <summary>Retry re-reads a corrected Base at the same path using the session's current revision.</summary>
    [Fact]
    public async Task CtrlRamRejectedBaseRetryUsesCurrentRevisionAndMatchesFreshBuild()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-rejected-base-retry");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        PresentationHostServices services = PresentationTestHost.CreateServices("test", host, static authoring => authoring);
        (_, MainWindowViewModel shell, _) = CreateCatalogInspectionViewModel("ctrlram-retry", services);
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            shell, TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        byte[] validBase = File.ReadAllBytes(shell.Replace.ReplaceBaseSlot.FilePath!);
        Dictionary<string, string> inputs = shell.Replace.ReplaceSlots
            .Where(static slot => slot.HasFile && slot.SlotId != CompositionSlotIds.ReplaceBase)
            .ToDictionary(static slot => slot.SlotId, static slot => Assert.IsType<string>(slot.FilePath));
        string basePath = workspace.Write("corrected-base.bin", new byte[validBase.Length]);
        await shell.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, basePath, TestContext.Current.CancellationToken);
        Assert.Equal(WorkflowInspectionAttemptState.Failed, shell.Replace.Inspection.State);
        Assert.True(shell.Replace.Inspection.Loading.CanRetry);
        Assert.False(shell.Replace.CanBuildReplace);
        Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        _ = workspace.Write("corrected-base.bin", validBase);

        await shell.Replace.Inspection.Loading.RetryCommand!.ExecuteAsync(null);

        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, shell.Replace.Inspection.State);
        Assert.Equal(basePath, shell.Replace.ReplaceBaseSlot.FilePath);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        await AssertCtrlRamReselectionMatchesFreshBuildAsync(
            shell, host, workspace, accepted, basePath, inputs, "retry");
    }

    /// <summary>A completed inspection from an older selection cannot adopt after the current path changes.</summary>
    [Fact]
    public async Task CtrlRamLateOlderSelectionCannotReplaceCurrentInspection()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-late-selection");
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        PresentationHostServices services = PresentationTestHost.CreateServices("test", host, static authoring => authoring);
        BlockingInspectionReader reader = new((BuiltInFirmwareInspection)services.Composition.FirmwareInspection);
        MainWindowViewModel shell = new("test", "test", ShellLanguage.English, services,
            new DelegatingFirmwareInspection(services.Composition.FirmwareInspection, batchReader: reader.Read));
        _ = PresentationTestHost.PublishCanonicalCatalog(services, shell);
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            shell, TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        byte[] validBase = File.ReadAllBytes(shell.Replace.ReplaceBaseSlot.FilePath!);
        Dictionary<string, string> inputs = shell.Replace.ReplaceSlots
            .Where(static slot => slot.HasFile && slot.SlotId != CompositionSlotIds.ReplaceBase)
            .ToDictionary(static slot => slot.SlotId, static slot => Assert.IsType<string>(slot.FilePath));
        string olderPath = workspace.Write("older-base.bin", validBase);
        string currentPath = workspace.Write("current-base.bin", validBase);
        reader.BlockNextBatch();
        Task older = shell.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, olderPath, TestContext.Current.CancellationToken);
        Task current = Task.CompletedTask;
        try
        {
            await reader.InspectionEntered.Task.WaitAsync(TestContext.Current.CancellationToken);
            current = shell.WorkflowSession.SetSlotFileAsync(
                CompositionSlotIds.ReplaceBase, currentPath, TestContext.Current.CancellationToken);
            Assert.Null(shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        }
        finally
        {
            _ = reader.ReleaseInspection.TrySetResult();
            await older;
            await current;
        }
        Assert.Equal(currentPath, shell.Replace.ReplaceBaseSlot.FilePath);
        ActiveSessionSnapshot recovered = Assert.IsType<ActiveSessionSnapshot>(
            shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.DoesNotContain(recovered.Slots, slot => slot.SelectedPath == olderPath);
        Assert.Contains(recovered.Slots, slot => slot.SelectedPath == currentPath);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
        await AssertCtrlRamReselectionMatchesFreshBuildAsync(
            shell, host, workspace, accepted, currentPath, inputs, "retry");
    }
}
