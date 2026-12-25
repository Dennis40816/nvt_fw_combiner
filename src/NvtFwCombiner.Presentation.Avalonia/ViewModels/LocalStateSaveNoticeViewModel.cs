using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Local state whose best-effort save is observed independently.</summary>
internal enum LocalStateSaveTarget
{
    ReportHistory,

    Preferences,
}

/// <summary>
/// Presentation owner of the persistent status-bar notice for failed local-state reads and saves. A target stays
/// failed until a later save of that target succeeds; Retry asks each failed save's persistence owner
/// to save its latest snapshot again. The notice never blocks other work. The window that owns the
/// persistence coordinators owns this notice for its lifetime; members run on the UI thread.
/// </summary>
internal sealed class LocalStateSaveNoticeViewModel : ObservableObject
{
    private static readonly string[] PublishedPropertyNames =
    [
        nameof(IsVisible), nameof(Title), nameof(Detail), nameof(DetailToolTip), nameof(AccessibleStatus),
        nameof(RetryLabel), nameof(IsRetryAvailable),
    ];
    private readonly Func<ShellTextResources> _text;
    private readonly MessageCenterViewModel? _messageCenter;
    private readonly Dictionary<LocalStateSaveTarget, (Func<bool> Retry, string? FileName)> _retries = [];
    private readonly Dictionary<LocalStateSaveTarget, (Exception? SaveFailure, string? ReadPath, string? ReadError)> _failures = [];
    private LocalStateSaveTarget _latestFailure;
    private bool _isDetached;

    internal LocalStateSaveNoticeViewModel(Func<ShellTextResources> text, MessageCenterViewModel? messageCenter = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        _messageCenter = messageCenter;
        _messageCenter?.PropertyChanged += MessageCenterChanged;
        RetryCommand = new RelayCommand(Retry, () => IsRetryAvailable && !_isDetached);
    }

    public IRelayCommand RetryCommand { get; }

    public bool IsVisible => _failures.Count > 0;

    public bool IsRetryAvailable => IsVisible && _failures[_latestFailure].ReadPath is null && _failures.Values.Any(static failure =>
        failure.SaveFailure is { } saveFailure && !LocalFileWriteFailure.IsRedirected(saveFailure));

    public string Title => Message.Split('\n', 2)[0];

    /// <summary>The facts and next action, without raw diagnostics in either disclosure state.</summary>
    public string Detail => IsVisible ? Message.Split('\n', 2)[1] : string.Empty;

    /// <summary>Each failed state's three-line message, with raw diagnostics appended while debug activity is shown.</summary>
    public string DetailToolTip => FailureDetails(_messageCenter?.IsDebugActivityExpanded == true);

    public string AccessibleStatus => Message;

    private string Message => IsVisible
        ? DescribeFailure(_text(), _latestFailure, _failures[_latestFailure])
        : string.Empty;

    /// <summary>The Retry button's label, tooltip and accessible name.</summary>
    public string RetryLabel => _text().RetryLabel;

    /// <summary>Connects one target to the persistence owner that re-queues its latest snapshot.</summary>
    internal void Attach(LocalStateSaveTarget target, Func<bool> retry, string? savePath = null)
    {
        ArgumentNullException.ThrowIfNull(retry);
        if (!_isDetached)
        {
            _retries[target] = (retry, Path.GetFileName(savePath));
        }
    }

    /// <summary>Applies one completed save: <see langword="null"/> succeeded, otherwise the failure.</summary>
    internal void ObserveSave(LocalStateSaveTarget target, Exception? failure)
    {
        if (_isDetached)
        {
            return;
        }

        if (failure is null)
        {
            if (!_failures.Remove(target))
            {
                return;
            }
            if (target == _latestFailure)
            {
                _latestFailure = _failures.Keys.FirstOrDefault();
            }
        }
        else
        {
            _failures[target] = (failure, null, null);
            _latestFailure = target;
        }

        Publish();
    }

    /// <summary>Shows a failed read without offering a save retry; a successful read clears only a read notice.</summary>
    internal void ObserveRead(LocalStateSaveTarget target, string path, string? readError)
    {
        if (_isDetached)
        {
            return;
        }

        if (readError is not null)
        {
            _failures[target] = (null, path, readError);
            _latestFailure = target;
            Publish();
        }
        else if (_failures.TryGetValue(target, out (Exception? SaveFailure, string? ReadPath, string? ReadError) failure) && failure.ReadPath is not null)
        {
            ObserveSave(target, null);
        }
    }

    internal void ApplyLanguageChanged()
    {
        if (!_isDetached)
        {
            Publish();
        }
    }

    /// <summary>Stops presenting later save outcomes and releases the retry owners.</summary>
    internal void Detach()
    {
        if (_isDetached)
        {
            return;
        }

        _isDetached = true;
        _messageCenter?.PropertyChanged -= MessageCenterChanged;
        _retries.Clear();
        PresentationObserver.Invoke(RetryCommand.NotifyCanExecuteChanged);
    }

    private static string DescribeReason(ShellTextResources text, Exception failure)
    {
        return failure switch
        {
            _ when LocalFileWriteFailure.IsRedirected(failure) => text.LocalStateSaveRedirectedReason,
            UnauthorizedAccessException => text.LocalStateSaveAccessDeniedReason,
            _ when LocalFileWriteFailure.IsStorageFull(failure) => text.LocalStateSaveStorageFullReason,
            _ when LocalFileWriteFailure.IsFileInUse(failure) => text.LocalStateSaveFileInUseReason,
            _ => text.LocalStateSaveUnexpectedReason,
        };
    }

    private string FailureDetails(bool debug)
    {
        ShellTextResources text = _text();
        return string.Join(Environment.NewLine, _failures.OrderBy(static pair => pair.Key).Select(pair =>
            DescribeFailure(text, pair.Key, pair.Value)
                + (debug ? Environment.NewLine + (pair.Value.SaveFailure is { } failure
                    ? Diagnostic(failure) : pair.Value.ReadPath + Environment.NewLine + pair.Value.ReadError) : string.Empty)));
    }

    private string DescribeFailure(ShellTextResources text, LocalStateSaveTarget target,
        (Exception? SaveFailure, string? ReadPath, string? ReadError) failure)
    {
        if (failure.ReadPath is { } path)
        {
            return text.GetLocalStateReadFailure(target, Path.GetFileName(path));
        }

        Exception saveFailure = failure.SaveFailure!;
        if (saveFailure is ReportHistoryPersistenceException { Failure: ReportHistoryPersistenceFailure.EntryTooLargeToPersist })
        {
            return text.Format("LocalStateSaveTooLargeReason", TargetLabel(text, target));
        }
        string subject = _retries.GetValueOrDefault(target).FileName is { } fileName
            ? text.Format("MergeIssueFileFacts", text.FileLabel, fileName) : TargetLabel(text, target);
        return string.Format(CultureInfo.CurrentCulture, DescribeReason(text, saveFailure), subject);
    }

    private static string TargetLabel(ShellTextResources text, LocalStateSaveTarget target)
    {
        return target == LocalStateSaveTarget.ReportHistory
            ? text.LocalStateReportHistoryLabel
            : text.LocalStatePreferencesLabel;
    }

    private static string Diagnostic(Exception failure)
    {
        return string.IsNullOrWhiteSpace(failure.Message) ? failure.GetType().Name : failure.Message;
    }

    private void Retry()
    {
        if (_isDetached || !IsRetryAvailable)
        {
            return;
        }

        foreach (LocalStateSaveTarget target in _failures.Keys.ToArray())
        {
            if (_failures.TryGetValue(target, out (Exception? SaveFailure, string? ReadPath, string? ReadError) failure) && failure.SaveFailure is { } saveFailure &&
                !LocalFileWriteFailure.IsRedirected(saveFailure) &&
                _retries.TryGetValue(target, out (Func<bool> Retry, string? FileName) owner))
            {
                // The outcome returns through ObserveSave; the notice stays until a save succeeds.
                _ = owner.Retry();
            }
        }
    }

    private void MessageCenterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MessageCenterViewModel.IsDebugActivityExpanded))
        {
            Publish();
        }
    }

    private void Publish()
    {
        foreach (string propertyName in PublishedPropertyNames)
        {
            PresentationObserver.Invoke(() => OnPropertyChanged(propertyName));
        }

        PresentationObserver.Invoke(RetryCommand.NotifyCanExecuteChanged);
    }
}
