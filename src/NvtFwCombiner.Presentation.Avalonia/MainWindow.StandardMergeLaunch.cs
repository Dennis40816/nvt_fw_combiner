using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    internal static async Task ApplyStandardMergeLaunchAsync(
        MainWindowViewModel shell, StandardMergeLaunchRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplyStartupContext(shell, shell.BeginNormalMergeFromHomeCommand, request.IcId, request.Number);
        await ApplyMergeInputsAsync(shell, [
            (shell.Merge.MergeDpSlot.SlotId, request.DpPath),
            (shell.Merge.MergeTpSlot.SlotId, request.TpPath),
        ], ab: false, cancellationToken);
    }
}
