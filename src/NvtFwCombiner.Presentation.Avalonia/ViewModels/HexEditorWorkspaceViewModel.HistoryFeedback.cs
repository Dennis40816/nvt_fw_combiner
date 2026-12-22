using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    public IReadOnlyList<long> HistoryFeedbackAddresses { get; private set; } = [];

    public int HistoryFeedbackVersion { get; private set; }

    private bool CanUndo => _state.UndoCount > 0;
    private bool CanRedo => _state.RedoCount > 0;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        ApplyOperation(_editor.Undo(), ViewportSnapshot.SelectedAddress, updateHistoryFeedback: true);
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        ApplyOperation(_editor.Redo(), ViewportSnapshot.SelectedAddress, updateHistoryFeedback: true);
    }

    private void UpdateHistoryFeedback(IReadOnlyList<RawBinaryEditorViewportRow> rows)
    {
        HistoryFeedbackAddresses = [.. rows.SelectMany(row => row.Bytes)
            .Where(cell => !ViewportSnapshot.TryGetVisibleCell(cell.Address, out HexViewportCell previous) ||
                previous.PrimaryValue != cell.CurrentValue || previous.ComparisonValue != cell.OriginalValueAtAddress ||
                previous.IsDataChanged != cell.IsDataChanged || previous.IsStructuralChanged != cell.IsStructuralChanged)
            .Select(cell => cell.Address)];
        OnPropertyChanged(nameof(HistoryFeedbackAddresses));
        HistoryFeedbackVersion++;
        OnPropertyChanged(nameof(HistoryFeedbackVersion));
    }
}
