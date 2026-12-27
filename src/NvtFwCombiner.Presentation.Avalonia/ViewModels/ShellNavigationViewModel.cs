using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record ShellNavigationBindings(
    Func<ShellPage> SelectedPage, Func<ShellTextResources> Text, Func<ShellPage, bool> HasSelectedInputs,
    Action InvalidateFirmwareNumberMismatch, Action<ShellPage> ClearSelectedInputs,
    Action<ShellPage> ApplySelectedPage, Func<ShellPage, string> PageLabel, Action BlockingSurfaceChanged,
    Func<ShellPage?, string> ConfirmationFiles);

internal sealed partial class ShellNavigationViewModel : ObservableObject
{
    private readonly ShellNavigationBindings _bindings;
    private readonly List<ShellPage> _pageHistory = [ShellPage.Home];
    private PendingNavigation? _pendingNavigation;
    private (Action Confirm, bool HasFiles, bool HasSettingsDraft)? _pendingExit;
    private TaskCompletionSource<bool>? _pendingHexDiscard;

    internal ShellNavigationViewModel(ShellNavigationBindings bindings)
    {
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        RefreshNavigationTrail();
    }

    [ObservableProperty]
    public partial bool IsNavigationClearConfirmationOpen { get; set; }

    public ShellTextResources Text => _bindings.Text();

    public bool IsExitConfirmationOpen => _pendingExit is not null;
    internal bool IsHexDiscardConfirmation => _pendingHexDiscard is not null;
    public bool IsRetainedPageNavigation => !IsExitConfirmationOpen && !IsHexDiscardConfirmation &&
        _bindings.SelectedPage() == ShellPage.HexEditor;
    public string ConfirmationTitle => _pendingExit switch
    {
        // With only a Settings draft no work is running, so the title asks about the draft.
        { HasFiles: false } => Text.EventBufferFormatDiscardConfirmationTitle,
        not null => Text.ExitTitle,
        null when IsHexDiscardConfirmation => Text.HexEditorDiscardTitle,
        _ => IsRetainedPageNavigation ? Text.LeaveEditorTitle : Text.NavigationClearTitle,
    };
    // A closed dialog keeps its text blocks, so it must not keep the file names it listed.
    public string ConfirmationDetail => !IsNavigationClearConfirmationOpen ? string.Empty : _pendingExit switch
    {
        { HasFiles: false } => Text.ExitSettingsDetail,
        { HasSettingsDraft: var hasSettingsDraft } => ExitFilesDetail(hasSettingsDraft),
        null when IsHexDiscardConfirmation => Text.HexEditorDiscardDetail,
        _ => IsRetainedPageNavigation ? Text.LeaveEditorDetail :
            Text.Format("NavigationClearDetail", _bindings.ConfirmationFiles(_bindings.SelectedPage())),
    };

    // The action sentence stays last, so the Settings fact joins the files above it.
    private string ExitFilesDetail(bool hasSettingsDraft)
    {
        string files = _bindings.ConfirmationFiles(null);
        if (hasSettingsDraft) { files = $"{files}\n{Text.ExitSettingsDetail}"; }
        return Text.Format("ExitDetail", files).TrimStart('\n');
    }
    public string ConfirmationCancelLabel => IsExitConfirmationOpen ? Text.OutputDeliveryCancelLabel :
        IsHexDiscardConfirmation ? Text.HexEditorDiscardCancelLabel : Text.NavigationClearCancelLabel;
    public string ConfirmationAcceptLabel => IsExitConfirmationOpen ? Text.ExitConfirmLabel :
        IsHexDiscardConfirmation ? Text.HexEditorDiscardConfirmLabel :
        IsRetainedPageNavigation ? Text.LeaveEditorConfirmLabel : Text.NavigationClearConfirmLabel;

    public ObservableCollection<ShellNavigationEntryViewModel> NavigationTrail { get; } = [];

    public string NavigationPath => string.Join(" > ", NavigationTrail.Select(static entry => entry.Label));

    public string NavigationClearRoute => IsExitConfirmationOpen ? "NVT FW Combiner" : _pendingNavigation is { } pending
        ? $"{_bindings.PageLabel(_bindings.SelectedPage())} → {_bindings.PageLabel(pending.Target)}" : NavigationPath;

    /// <summary>A Hex discard question goes nowhere, so it has no route to show.</summary>
    public bool ShowsNavigationRoute => !IsHexDiscardConfirmation;

    public bool CanGoBack => _pageHistory.Count > 1;

    internal void RequestExitConfirmation(Action exit, bool hasFiles, bool hasSettingsDraft)
    {
        ArgumentNullException.ThrowIfNull(exit);
        if (_pendingExit is not null)
        {
            return;
        }
        // Exit replaces a pending page change with a fresh safe-focus confirmation.
        // It also answers a pending Hex discard with "keep", so only the exit question remains.
        IsNavigationClearConfirmationOpen = false;
        CompleteHexDiscard(false);
        _pendingNavigation = null;
        _pendingExit = (exit, hasFiles, hasSettingsDraft);
        RefreshConfirmation();
        IsNavigationClearConfirmationOpen = true;
    }

    /// <summary>Asks whether unsaved Hex Editor edits may be discarded; false keeps the current document.</summary>
    internal Task<bool> RequestHexDiscardConfirmationAsync()
    {
        // A question already on screen keeps its answer; the new request leaves the document alone.
        if (IsNavigationClearConfirmationOpen)
        {
            return Task.FromResult(false);
        }

        TaskCompletionSource<bool> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingHexDiscard = pending;
        RefreshConfirmation();
        IsNavigationClearConfirmationOpen = true;
        return pending.Task;
    }

    private void CompleteHexDiscard(bool discard)
    {
        TaskCompletionSource<bool>? pending = _pendingHexDiscard;
        _pendingHexDiscard = null;
        pending?.SetResult(discard);
    }

    private void RefreshConfirmation()
    {
        OnPropertyChanged(nameof(IsExitConfirmationOpen));
        OnPropertyChanged(nameof(IsRetainedPageNavigation));
        OnPropertyChanged(nameof(ConfirmationTitle));
        OnPropertyChanged(nameof(ConfirmationDetail));
        OnPropertyChanged(nameof(ConfirmationCancelLabel));
        OnPropertyChanged(nameof(ConfirmationAcceptLabel));
        OnPropertyChanged(nameof(NavigationClearRoute));
        OnPropertyChanged(nameof(ShowsNavigationRoute));
    }

    [RelayCommand]
    internal void NavigateToPage(ShellPage page)
    {
        if (_bindings.SelectedPage() == page)
        {
            _bindings.ApplySelectedPage(page);
            return;
        }

        RequestNavigation(new PendingNavigation(page, IsBack: false));
    }

    internal void UpdateState(bool textChanged = false)
    {
        RefreshNavigationTrail();
        if (textChanged)
        {
            OnPropertyChanged(nameof(Text));
            RefreshConfirmation();
        }

        OnPropertyChanged(nameof(NavigationPath));
        OnPropertyChanged(nameof(CanGoBack));
        GoBackCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsNavigationClearConfirmationOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(ConfirmationDetail));
        _bindings.BlockingSurfaceChanged();
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoBack()
    {
        if (CanGoBack)
        {
            RequestNavigation(new PendingNavigation(_pageHistory[^2], IsBack: true));
        }
    }

    private void RequestNavigation(PendingNavigation navigation)
    {
        if (IsNavigationClearConfirmationOpen)
        {
            return;
        }
        if (!_bindings.HasSelectedInputs(_bindings.SelectedPage()))
        {
            CompleteNavigation(navigation);
            return;
        }

        _bindings.InvalidateFirmwareNumberMismatch();
        _pendingNavigation = navigation;
        RefreshConfirmation();
        IsNavigationClearConfirmationOpen = true;
    }

    [RelayCommand]
    private void ConfirmNavigationAndClear()
    {
        if (_pendingExit is { } exit)
        {
            CancelNavigationClear();
            exit.Confirm();
            return;
        }
        if (IsHexDiscardConfirmation)
        {
            IsNavigationClearConfirmationOpen = false;
            CompleteHexDiscard(true);
            return;
        }

        PendingNavigation? pending = _pendingNavigation;
        _pendingNavigation = null;
        IsNavigationClearConfirmationOpen = false;
        if (pending is { } navigation)
        {
            CompleteNavigation(navigation, clearInputs: true);
        }
    }

    [RelayCommand]
    private void CancelNavigationClear()
    {
        _pendingNavigation = null;
        _pendingExit = null;
        IsNavigationClearConfirmationOpen = false;
        CompleteHexDiscard(false);
        // Re-run activation for the unchanged page: the opening click already flipped its own
        // ToggleButton locally, and only ApplySelectedPage corrects that (F-6, review of edd9a71b4).
        _bindings.ApplySelectedPage(_bindings.SelectedPage());
    }

    private void CompleteNavigation(PendingNavigation navigation, bool clearInputs = false)
    {
        ShellPage source = _bindings.SelectedPage();
        if (navigation.IsBack)
        {
            _pageHistory.RemoveAt(_pageHistory.Count - 1);
        }
        else
        {
            _pageHistory.Add(navigation.Target);
        }

        try
        {
            _bindings.ApplySelectedPage(navigation.Target);
            if (clearInputs)
            {
                _bindings.ClearSelectedInputs(source);
            }
        }
        catch
        {
            if (_bindings.SelectedPage() != source)
            {
                _bindings.ApplySelectedPage(source);
            }
            if (navigation.IsBack)
            {
                _pageHistory.Add(source);
            }
            else
            {
                _pageHistory.RemoveAt(_pageHistory.Count - 1);
            }
            UpdateState();
            throw;
        }
    }

    private void RefreshNavigationTrail()
    {
        ShellPage selectedPage = _bindings.SelectedPage();
        // Reapplying the current page after Cancel must keep the focused breadcrumb attached.
        if (NavigationTrail.Count > 0 && NavigationTrail[^1].Page == selectedPage &&
            NavigationTrail.All(entry => entry.Label == _bindings.PageLabel(entry.Page)))
        {
            return;
        }

        NavigationTrail.Clear();
        AddEntry(ShellPage.Home);
        if (selectedPage != ShellPage.Home)
        {
            AddEntry(selectedPage);
        }

        void AddEntry(ShellPage page)
        {
            NavigationTrail.Add(new(page, _bindings.PageLabel(page), NavigateToPageCommand, page != selectedPage));
        }
    }

    private readonly record struct PendingNavigation(ShellPage Target, bool IsBack);
}
