using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AsciiSearchResultLabel), nameof(HasAsciiSearchResults))]
    private partial RawBinaryEditorSearchResult? SearchResult { get; set; }

    public string AsciiSearchResultLabel => SearchResult is { } result
        ? string.Format(CultureInfo.InvariantCulture, Text.HexEditorAsciiSearchIndexTemplate, result.MatchIndex + 1, result.TotalMatchCount)
        : string.Empty;

    public bool HasAsciiSearchResults => SearchResult is not null;

    private bool CanFindAscii => HasDocument && !string.IsNullOrWhiteSpace(AsciiSearchText);

    partial void OnAsciiSearchTextChanged(string value)
    {
        FindAsciiCommand.Cancel();
        if (HasAsciiSearchResults)
        {
            SearchResult = null;
            RefreshViewportSnapshot();
        }
        FindAsciiCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanFindAscii))]
    private async Task FindAsciiAsync(CancellationToken cancellationToken)
    {
        // Enter also invokes this command directly from the search box.
        if (!CanFindAscii)
        {
            return;
        }

        long startOffset = ViewportSnapshot.SelectedAddress is long address && address < _state.WorkingLength - 1
            ? address + 1 : 0;
        string searchText = AsciiSearchText;
        RawBinaryEditorSearchResult result;
        try
        {
            result = await _findAsciiAsync(searchText, startOffset, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested ||
            !string.Equals(searchText, AsciiSearchText, StringComparison.Ordinal))
        {
            return;
        }

        if (!result.Succeeded)
        {
            EditorStatus = DescribeIssue(result.Issue!);
            return;
        }

        UpdateState(result.State);
        SearchResult = result;
        ViewportStartRow = Math.Clamp(checked((int)(result.Address / BytesPerRow)) - 4, 0, DocumentScrollMaximum);
        RefreshViewportSnapshot();
        ViewportAddress = FormatAddress(result.Address);
        RangeStartAddress = ViewportAddress;
        RangeEndAddress = FormatAddress(result.Address + result.Length - 1L);
        UpdateSelection(result.Address);
        EditorStatus = string.Format(
            CultureInfo.InvariantCulture, Text.HexEditorAsciiSearchFoundDetail,
            result.Wrapped ? Text.HexEditorAsciiSearchWrappedLabel : string.Empty,
            result.MatchIndex + 1, result.TotalMatchCount, ViewportAddress);
    }

    private bool IsAsciiSearchMatch(long address)
    {
        if (SearchResult is not { } result)
        {
            return false;
        }

        int index = RawBinaryEditorSearch.FindFirstMatchAtOrAfter(result.Matches, address - result.Length + 1);
        return index >= 0 && result.Matches[index] <= address;
    }
}
