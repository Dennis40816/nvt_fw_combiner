using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>Clearing Base revokes a captured accepted context without deleting its source.</summary>
    [Fact]
    public async Task CtrlRamBaseClearRevokesCapturedContextBeforeOutputPreparation()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        await viewModel.Replace.PreviewReplaceCommand.ExecuteAsync(null);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        CompositionRunContext captured = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        string basePath = Assert.IsType<string>(viewModel.Replace.ReplaceBaseSlot.FilePath);
        Assert.True(captured.IsPublicationCurrent);

        await viewModel.WorkflowSession.ClearSlotFileAsync(
            CompositionSlotIds.ReplaceBase, TestContext.Current.CancellationToken);

        Assert.False(captured.IsPublicationCurrent);
        Assert.False(viewModel.Replace.CanBuildReplace);
        Assert.False(viewModel.Replace.PreviewReplaceCommand.CanExecute(null));
        Assert.False(await viewModel.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted));
        Assert.False(viewModel.OutputDelivery.IsOpen);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
        Assert.Equal("Context changed", viewModel.RunSession.LastRunResult.Title);
        Assert.True(File.Exists(basePath));
    }

    /// <summary>A source selected before Base acceptance is held back until it can acquire an accepted stamp.</summary>
    [Fact]
    public async Task CtrlRamSourceSelectionWaitsForAcceptedBase()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-selection-order");
        byte[] source = ReadCtrlRamNormalSource();
        string sourcePath = workspace.Write("normal.bin", source);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-ctrlram-normal", sourcePath, TestContext.Current.CancellationToken);
        FirmwareSlotViewModel pending = Assert.Single(viewModel.Replace.ReplaceSlots,
            static slot => slot.SlotId == "replace-ctrlram-normal");
        Assert.Null(viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace)
            .AcceptedSession?.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        Assert.Equal(sourcePath, pending.FilePath);
        Assert.Null(pending.CurrentInspectionProjection?.InputSlotStatus);
        Assert.False(viewModel.Replace.CanBuildReplace);

        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        _ = Assert.NotNull(viewModel.Replace.ReplaceBaseSlot.CurrentInspectionProjection?.FileStamp);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            "replace-ctrlram-normal", sourcePath, TestContext.Current.CancellationToken);

        FirmwareSlotViewModel selected = Assert.Single(viewModel.Replace.ReplaceSlots,
            static slot => slot.SlotId == "replace-ctrlram-normal");
        Assert.Equal(sourcePath, selected.FilePath);
        Assert.Equal(FileStamp.FromBytes(source), selected.CurrentInspectionProjection?.FileStamp);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.Equal(FileStamp.FromBytes(source), Assert.Single(accepted.Slots,
            static slot => slot.DefinitionId == "replace-ctrlram-normal").FileStamp);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
    }

    /// <summary>Confirmation alone retains accepted Base identity and physical map after disk mutation.</summary>
    [Fact]
    public async Task CtrlRamConfirmationRetainsAcceptedBaseIdentityAndFlashMap()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-confirmation-identity");
        (PresentationHostServices services, MainWindowViewModel viewModel, _) =
            CreateCatalogInspectionViewModel("ctrlram-confirmation");
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        byte[] original = ReadCtrlRamReference();
        string basePath = workspace.Write("accepted-base.bin", original);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, basePath, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        IPhysicalCompilationContext physical = Assert.IsType<IPhysicalCompilationContext>(
            accepted.ExactCapability!.CompiledComposition.V2Details.Provenance.Context, exactMatch: false);
        byte[] changed = [.. original];
        changed[^1] ^= 0x01;
        _ = workspace.Write("accepted-base.bin", changed);

        CompositionOutputBundleProposal proposal = await services.Composition.OutputNaming
            .PrepareBundleProposalAsync(accepted, TestContext.Current.CancellationToken);

        CompositionOutputConfirmationSummary confirmation = Assert.IsType<CompositionOutputConfirmationSummary>(
            proposal.Confirmation);
        CompositionOutputInputSummary reference = Assert.Single(confirmation.Inputs,
            static input => input.SourceFileName == "accepted-base.bin");
        Assert.Equal(FileStamp.FromBytes(original).Sha256, reference.Sha256);
        Assert.Equal(original.LongLength, reference.SizeBytes);
        Assert.Equal(new CompositionOutputFlashMapSummary(physical.MapId, physical.DisplayName), confirmation.FlashMap);
        GoldenAssert.AssertEqualsGolden(changed, File.ReadAllBytes(basePath));
        Assert.Null(viewModel.Replace.RunState.CompletedContext);
    }

    /// <summary>Rebinding a second legal Base in one session publishes readiness for its accepted revision.</summary>
    [Fact]
    public async Task CtrlRamReboundBaseReadinessUsesAcceptedRevision()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-rebound-readiness");
        (PresentationHostServices services, MainWindowViewModel viewModel, _) =
            CreateCatalogInspectionViewModel("ctrlram-rebound");
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext initial = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot first = Assert.IsType<ActiveSessionSnapshot>(initial.AcceptedSession);
        string secondBase = workspace.Write("second-base.bin", ReadCtrlRamReference());

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, secondBase, TestContext.Current.CancellationToken);
        CompositionRunContext rebound = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(rebound.AcceptedSession);
        Dictionary<string, string> paths = viewModel.Replace.ReplaceSlots.Where(static slot => slot.HasFile)
            .ToDictionary(static slot => slot.SlotId, static slot => slot.FilePath!, StringComparer.Ordinal);
        paths[CompositionSlotIds.ReplaceBase] = secondBase;
        CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
            await services.Composition.CtrlRamAuthoring.GetActionReadinessAsync(
                "NT51950", "single", paths, accepted, TestContext.Current.CancellationToken));

        Assert.Same(initial.AuthoringSession, rebound.AuthoringSession);
        Assert.NotEqual(first.AuthoringRevision, accepted.AuthoringRevision);
        Assert.False(initial.IsPublicationCurrent);
        Assert.True(rebound.IsPublicationCurrent);
        Assert.Equal(secondBase, viewModel.Replace.ReplaceBaseSlot.FilePath);
        Assert.Equal(accepted.AuthoringRevision, readiness.AuthoringRevision);
        Assert.NotNull(accepted.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        Assert.True(readiness.Build.IsAvailable, readiness.Build.PrimaryBlocker?.Message);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
    }
}
