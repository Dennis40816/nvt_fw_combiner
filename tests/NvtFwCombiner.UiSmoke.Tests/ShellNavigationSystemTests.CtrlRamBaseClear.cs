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
    /// <summary>Base clear rejects a late output proposal and permits a fresh Base selection.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CtrlRamClearDuringOutputPreparationRejectsLateOpen(
        bool ab, bool preserveOtherSelections)
    {
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(
            true, BuiltInCanonicalCapabilityPolicy.Load(), TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        PresentationHostServices services = PresentationTestHost.CreateServices(
            "test", host, static authoring => authoring, outputNaming: naming);
        MainWindowViewModel viewModel = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        await (ab
            ? ReplaceOutputLayoutScenarios.LoadAbAsync(viewModel, AbCtrlRamBankSelection.Both)
            : XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
                viewModel, TestContext.Current.CancellationToken));
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext captured = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(captured.AcceptedSession);
        Assert.True(captured.IsPublicationCurrent);
        string basePath = Assert.IsType<string>(viewModel.Replace.ReplaceBaseSlot.FilePath);
        byte[] baseBytes = File.ReadAllBytes(basePath);
        Dictionary<string, string> selectedInputs = viewModel.Replace.ReplaceSlots
            .Where(static slot => slot.HasFile && slot.SlotId != CompositionSlotIds.ReplaceBase)
            .ToDictionary(static slot => slot.SlotId, static slot => Assert.IsType<string>(slot.FilePath));
        Assert.NotEmpty(selectedInputs);
        Task<bool> preparing = viewModel.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted);
        try
        {
            Assert.Same(accepted, await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(preparing.IsCompleted);
            Task clearing = preserveOtherSelections
                ? viewModel.WorkflowSession.ClearSlotFilesAsync(
                    [viewModel.Replace.ReplaceBaseSlot], preserveOtherSelections: true,
                    cancellationToken: TestContext.Current.CancellationToken)
                : viewModel.WorkflowSession.ClearSlotFileAsync(
                    CompositionSlotIds.ReplaceBase, TestContext.Current.CancellationToken);
            Assert.False(captured.IsPublicationCurrent);
            await clearing;
            Assert.False(viewModel.Replace.ReplaceBaseSlot.HasFile);
            Assert.False(viewModel.Replace.CanBuildReplace);
            Assert.False(viewModel.Replace.PreviewReplaceCommand.CanExecute(null));
            Assert.All(selectedInputs, input => Assert.Equal(
                preserveOtherSelections ? input.Value : null,
                viewModel.Replace.ReplaceSlots.SingleOrDefault(slot => slot.SlotId == input.Key)?.FilePath));
        }
        finally
        {
            naming.Release.SetResult();
        }
        Assert.False(await preparing.WaitAsync(TestContext.Current.CancellationToken));
        Assert.False(viewModel.OutputDelivery.IsOpen);
        Assert.Equal(baseBytes, File.ReadAllBytes(basePath));
        Assert.All(selectedInputs.Values, static path => Assert.True(File.Exists(path)));

        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.ReplaceBase, basePath, TestContext.Current.CancellationToken);
        await viewModel.Replace.SelectCtrlRamDraftAsync(accepted.DraftState as CtrlRamAuthoringDraftState);
        await (preserveOtherSelections ? Task.CompletedTask : RestoreCtrlRamInputsAsync(viewModel, selectedInputs));
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext rebound = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ActiveSessionSnapshot current = Assert.IsType<ActiveSessionSnapshot>(rebound.AcceptedSession);
        Assert.NotSame(accepted, current);
        Assert.True(rebound.IsPublicationCurrent);
        Assert.False(await viewModel.Replace.RequestBuildOutputDeliveryAsync(exactSession: accepted));
        Assert.False(viewModel.OutputDelivery.IsOpen);
        Assert.True(await viewModel.Replace.RequestBuildOutputDeliveryAsync(exactSession: current));
        Assert.True(viewModel.OutputDelivery.IsOpen);
        Assert.Equal(baseBytes, File.ReadAllBytes(basePath));
    }

    private static async Task RestoreCtrlRamInputsAsync(
        MainWindowViewModel viewModel, Dictionary<string, string> selectedInputs)
    {
        foreach ((string slotId, string path) in selectedInputs)
        {
            await viewModel.WorkflowSession.SetSlotFileAsync(
                slotId, path, TestContext.Current.CancellationToken);
        }
    }
}
