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
        ApplyHistory(_editor.Undo());
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        ApplyHistory(_editor.Redo());
    }

    private void ApplyHistory(RawBinaryEditorOperationResult result)
    {
        HexViewportSnapshot before = ViewportSnapshot;
        ApplyOperation(result, before.SelectedAddress);
        if (!result.Succeeded)
        {
            return;
        }

        HistoryFeedbackAddresses = [.. ViewportSnapshot.Rows.SelectMany(row => row.Cells)
            .Where(cell => !before.TryGetVisibleCell(cell.Address, out HexViewportCell previous) ||
                previous.PrimaryValue != cell.PrimaryValue || previous.ComparisonValue != cell.ComparisonValue ||
                previous.IsDataChanged != cell.IsDataChanged || previous.IsStructuralChanged != cell.IsStructuralChanged)
            .Select(cell => cell.Address)];
        OnPropertyChanged(nameof(HistoryFeedbackAddresses));
        HistoryFeedbackVersion++;
        OnPropertyChanged(nameof(HistoryFeedbackVersion));
        RefreshViewportSnapshot();
    }
}
