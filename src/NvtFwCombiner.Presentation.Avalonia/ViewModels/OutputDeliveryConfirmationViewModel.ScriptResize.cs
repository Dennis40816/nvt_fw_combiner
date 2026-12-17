using Avalonia.Threading;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class OutputDeliveryConfirmationViewModel
{
    private TaskCompletionSource<bool>? _scriptLengthConfirmation;
    private (long Mapping, long Output) _scriptLengths;

    public bool IsScriptLengthConfirmation => _scriptLengthConfirmation is not null;
    public string ScriptOutputLengthWarning => Text.FormatScriptOutputLengthWarning(_scriptLengths.Mapping, _scriptLengths.Output);

    internal async ValueTask<bool> ConfirmScriptOutputLengthAsync(long mappingLength, long outputLength, CancellationToken token)
    {
        TaskCompletionSource<bool> confirmation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _scriptLengthConfirmation = confirmation;
            _scriptLengths = (mappingLength, outputLength);
            IsOpen = true;
            NotifyScriptLengthConfirmation();
        });
        try
        {
            return await confirmation.Task.WaitAsync(token).ConfigureAwait(false);
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _scriptLengthConfirmation = null;
                IsOpen = false;
                NotifyScriptLengthConfirmation();
            });
        }
    }

    internal void ConfirmScriptOutputLength()
    {
        _ = _scriptLengthConfirmation?.TrySetResult(true);
    }

    private void NotifyScriptLengthConfirmation()
    {
        AreScriptDetailsExpanded = false;
        OnPropertyChanged(nameof(IsScriptLengthConfirmation));
        OnPropertyChanged(nameof(ScriptOutputLengthWarning));
        OnPropertyChanged(nameof(CanConfirm));
        OnPropertyChanged(nameof(IsOpen));
    }
}
