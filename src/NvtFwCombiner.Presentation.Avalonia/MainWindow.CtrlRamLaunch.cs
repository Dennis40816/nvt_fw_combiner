using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    private bool _isStartupInputLoading;
    private bool _startupInputsAttempted;
    private Exception? _startupInputFailure;

    private async Task LoadStartupInputsAsync(MainWindowViewModel shell, CancellationToken cancellationToken)
    {
        if (!_launchOptions.HasStartupInputs || _startupInputsAttempted) { return; }
        _startupInputsAttempted = true;
        try
        {
            if (_launchOptions.CtrlRam is { } ctrlRam)
            {
                await ApplyCtrlRamLaunchAsync(shell, ctrlRam, cancellationToken);
            }
            else if (_launchOptions.AbMerge is { } abMerge)
            {
                await ApplyAbMergeLaunchAsync(shell, abMerge, cancellationToken);
            }
            else if (_launchOptions.StandardMerge is { } standardMerge)
            {
                await ApplyStandardMergeLaunchAsync(shell, standardMerge, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Closing the window owns cancellation; never resume remaining selections.
        }
        catch (Exception exception)
        {
            // Shown after the stored history loads, which would otherwise replace it on screen.
            _startupInputFailure = exception;
        }
        finally
        {
            _isStartupInputLoading = false;
            ApplyShellInteractionState(shell);
        }
    }

    // Never recorded in the history: that saves the list and, when it is full, drops a stored report.
    // When the history did not load, a newer report may be on screen, so it is not replaced.
    private void PublishStartupInputFailure(MainWindowViewModel shell, bool historyLoaded)
    {
        if (_startupInputFailure is not { } failure) { return; }
        _startupInputFailure = null;
        shell.Reports.NotifyStartupInputFailed(failure.Message, historyLoaded,
            failure.Data[nameof(ApplyStartupContext)] as (string, string?, string)?);
    }

    internal static async Task ApplyCtrlRamLaunchAsync(
        MainWindowViewModel shell, CtrlRamLaunchRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplyStartupContext(shell, shell.BeginCtrlRamReplaceFromHomeCommand, request.IcId, request.Number);
        WorkflowSessionPresentationViewModel workflow = shell.WorkflowSession;

        await workflow.SetSlotFileAsync(shell.Replace.ReplaceBaseSlot.SlotId, request.BasePath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (NeedsInputAttention(shell.Replace.ReplaceBaseSlot)) { return; }
        // Slot availability comes from the inspected Base, not a second IC-to-region table.
        string[] ctrlRamSlots = [.. shell.Replace.ReplaceSlots
            .Where(slot => slot.SlotKind == FirmwareSlotKind.CtrlRam && slot.CanSelectFile)
            .Select(slot => slot.SlotId)];
        foreach (CtrlRamLaunchInput input in request.Inputs)
        {
            if (!ctrlRamSlots.Contains(input.SlotId, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"CtrlRAM slot '{input.SlotId}' is unavailable. Choices: {string.Join(", ", ctrlRamSlots)}.");
            }
        }
        foreach (CtrlRamLaunchInput input in request.Inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await workflow.SetSlotFileAsync(input.SlotId, input.Path, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            FirmwareSlotViewModel slot = shell.Replace.ReplaceSlots.Single(slot => slot.SlotId == input.SlotId);
            if (NeedsInputAttention(slot)) { return; }
        }

        bool NeedsInputAttention(FirmwareSlotViewModel slot)
        {
            return slot.IsSemanticStateError || HasStartupMismatch(workflow);
        }
    }

    private static bool HasStartupMismatch(WorkflowSessionPresentationViewModel workflow)
    {
        return workflow.IsFirmwareIcMismatchModalOpen || workflow.IsFirmwareNumberMismatchModalOpen;
    }

    private static void ApplyStartupContext(MainWindowViewModel shell, IRelayCommand begin, string icId, string number)
    {
        WorkflowSessionPresentationViewModel workflow = shell.WorkflowSession;
        if (!workflow.IsCanonicalCatalogReady || shell.HasSelectedFiles ||
            shell.SelectedPage != ShellPage.Home || !begin.CanExecute(null))
        {
            throw new InvalidOperationException("Input startup requires a ready, empty Home session.");
        }
        begin.Execute(null);
        try
        {
            WorkflowContextSetupViewModel setup = workflow.WorkflowContextSetup;
            if (!setup.IcChoices.Contains(icId, StringComparer.Ordinal))
            {
                throw UnavailableStartupChoice(icId, null, setup.IcChoices);
            }
            setup.SelectedIc = icId;
            string[] numbers = setup.IsNumberVisible
                ? [.. setup.NumberChoices.Select(choice => choice.Token)]
                : [IcNumberSelectionTokens.SingleChip];
            if (!numbers.Contains(number, StringComparer.Ordinal))
            {
                throw UnavailableStartupChoice(icId, number, numbers);
            }
            if (setup.IsNumberVisible) { setup.SelectedNumber = number; }
            if (!workflow.ConfirmWorkflowContextCommand.CanExecute(null))
            {
                throw new InvalidOperationException("Input startup context is not available.");
            }
            workflow.ConfirmWorkflowContextCommand.Execute(null);
        }
        finally
        {
            if (workflow.IsWorkflowContextModalOpen) { workflow.CancelWorkflowContextCommand.Execute(null); }
        }
    }

    private static InvalidOperationException UnavailableStartupChoice(string icId, string? number, IEnumerable<string> choices)
    {
        string rejected = number is null ? $"IC '{icId}' is unavailable" : $"IC Number '{number}' is unavailable for {icId}";
        string available = string.Join(", ", choices);
        return new InvalidOperationException($"{rejected}. Choices: {available}.")
        {
            Data = { [nameof(ApplyStartupContext)] = (icId, number, available) },
        };
    }
}
