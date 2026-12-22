using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>A fresh catalog token disables Build until the blocked CtrlRAM batch is accepted.</summary>
    [Fact]
    public async Task CtrlRamCatalogRefreshWaitsForFreshTokenBaseAcceptance()
    {
        (PresentationHostServices services, MainWindowViewModel viewModel, BlockingInspectionReader reader) =
            CreateCatalogInspectionViewModel("ctrlram-catalog-revalidation");
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext original = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ResolutionToken originalToken = Assert.IsType<ActiveSessionSnapshot>(original.AcceptedSession).ResolutionToken;
        int batches = reader.BatchCount;
        reader.BlockNextBatch();

        try
        {
            await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);
            await reader.InspectionEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            ResolutionToken refreshed = services.Composition.Capabilities.GetSelectorPublication().ResolutionToken;
            Assert.NotEqual(originalToken, refreshed);
            Assert.False(original.IsPublicationCurrent);
            Assert.Contains(CompositionSlotIds.ReplaceBase, reader.LastInspectionIds);
            Assert.False(viewModel.Replace.CanBuildReplace);
            Assert.False(viewModel.Replace.BuildReplaceCommand.CanExecute(null));
            Assert.Null(viewModel.Replace.ReplaceBaseSlot.CurrentInspectionProjection);
        }
        finally
        {
            _ = reader.ReleaseInspection.TrySetResult();
        }

        await AwaitStableInspectionAsync(viewModel.Replace.Inspection);
        ResolutionToken currentToken = services.Composition.Capabilities.GetSelectorPublication().ResolutionToken;
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.True(reader.BatchCount > batches);
        Assert.Equal(currentToken, accepted.ResolutionToken);
        Assert.Equal(currentToken, ProjectionToken(viewModel.Replace.ReplaceBaseSlot.CurrentInspectionProjection));
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
    }

    /// <summary>Changing Number cancels fresh-token revalidation and reentry publishes only the new token.</summary>
    [Fact]
    public async Task CtrlRamCancelledCatalogRevalidationRecoversOnContextReentry()
    {
        (PresentationHostServices services, MainWindowViewModel viewModel, BlockingInspectionReader reader) =
            CreateCatalogInspectionViewModel("ctrlram-catalog-cancellation");
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(
            viewModel, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext original = viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace);
        ResolutionToken originalToken = Assert.IsType<ActiveSessionSnapshot>(original.AcceptedSession).ResolutionToken;
        List<ResolutionToken> published = [];
        void ObserveBase(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(FirmwareSlotViewModel.DetectedBaseTypeLabel) &&
                viewModel.Replace.ReplaceBaseSlot.CurrentInspectionProjection is { } projection)
            {
                published.Add(ProjectionToken(projection));
            }
        }
        viewModel.Replace.ReplaceBaseSlot.PropertyChanged += ObserveBase;
        reader.BlockNextBatch();

        try
        {
            await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);
            await reader.InspectionEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Task<WorkflowInspectionAttemptState> cancelledAttempt = Assert.IsType<Task<WorkflowInspectionAttemptState>>(
                viewModel.Replace.Inspection.ActiveTask, exactMatch: false);
            viewModel.WorkflowSession.SelectedNumber = "cascade";
            Assert.False(original.IsPublicationCurrent);
            Assert.False(viewModel.Replace.CanBuildReplace);
            viewModel.WorkflowSession.SelectedNumber = "single";
            _ = reader.ReleaseInspection.TrySetResult();
            Assert.Equal(WorkflowInspectionAttemptState.Cancelled,
                await cancelledAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            await AwaitStableInspectionAsync(viewModel.Replace.Inspection);
        }
        finally
        {
            _ = reader.ReleaseInspection.TrySetResult();
            viewModel.Replace.ReplaceBaseSlot.PropertyChanged -= ObserveBase;
        }

        ResolutionToken refreshed = services.Composition.Capabilities.GetSelectorPublication().ResolutionToken;
        Assert.NotEqual(originalToken, refreshed);
        Assert.NotEmpty(published);
        Assert.All(published, token => Assert.Equal(refreshed, token));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(
            viewModel.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.Equal(refreshed, accepted.ResolutionToken);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, viewModel.Replace.Inspection.State);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
    }
}
