using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class IcFileEditorViewModel : ObservableObject
{
    private readonly IIcFileStateSession _session;
    private readonly IIcFileEditor _editor;
    private IcFileEditDocument? _document;
    private string? _requestedIcId;
    private CancellationTokenSource? _validation;
    private CancellationTokenSource? _lifetime;
    private long _revision;
    private bool _adopting;
    private bool _validated;
    private string? SaveBlock { get; set; }
    private Func<Task>? _confirmedAction;
    private IcFileStateSnapshot _snapshot;

    internal IcFileEditorViewModel(IIcFileStateSession session, IIcFileEditor editor, IcEditorText text)
    {
        _session = session;
        _editor = editor;
        Text = text;
        _snapshot = session.Current;
        FilterFiles();
    }

    public IcEditorText Text { get; private set; }
    public bool HasRootFields => RootFields.Count > 0;
    public bool HasTabs => Tabs.Count > 0;
    internal Task PendingValidation { get; private set; } = Task.CompletedTask;
    public IReadOnlyDictionary<string, IcEditorField> Fields { get; private set; } = new Dictionary<string, IcEditorField>();
    private bool HasFieldEdits => Fields.Values.Any(static item => item.IsChanged);
    public bool HasEdits => HasFieldEdits || !string.IsNullOrWhiteSpace(Reason);
    public bool CanSave => _document is not null && HasFieldEdits && _validated && !CanReload && !IsBusy && !IsValidating &&
        Issues.Count == 0 && !string.IsNullOrWhiteSpace(Reason);
    public string SaveLabel => IsBusy ? Text.Working : IsValidating ? Text.Validating : Issues.Count > 0
        ? Text.Errors(Issues.Count) : !HasFieldEdits ? Text.NoEdits : string.IsNullOrWhiteSpace(Reason) ? Text.MissingReason
        : CanReload ? Text.SaveBlocked("BaseChanged") : !_validated ? SaveBlock ?? Text.SaveBlocked("Unavailable") : Text.Save;

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }
    [ObservableProperty]
    public partial bool IsValidating { get; private set; }
    [ObservableProperty]
    public partial bool CanReload { get; private set; }
    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;
    [ObservableProperty]
    public partial string Reason { get; set; } = string.Empty;
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;
    [ObservableProperty]
    public partial string LoadStatus { get; private set; } = string.Empty;
    [ObservableProperty]
    public partial IReadOnlyList<IcEditorFile> Files { get; private set; } = [];
    [ObservableProperty]
    public partial IReadOnlyList<IcEditorField> RootFields { get; private set; } = [];
    [ObservableProperty]
    public partial IReadOnlyList<IcEditorTab> Tabs { get; private set; } = [];
    [ObservableProperty]
    public partial IcEditorTab? SelectedTab { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial IReadOnlyList<IcEditorIssue> Issues { get; private set; } = [];
    public bool HasIssues => Issues.Count > 0;
    [ObservableProperty]
    public partial bool IsConfirmationOpen { get; private set; }
    [ObservableProperty]
    public partial string Confirmation { get; private set; } = string.Empty;
    [ObservableProperty]
    public partial bool IsRestoreConfirmation { get; private set; }
    [ObservableProperty]
    public partial string? OpenedIcId { get; private set; }

    internal event EventHandler<string>? FocusFieldRequested;

    internal void Activate()
    {
        if (_lifetime is not null)
        {
            return;
        }
        _lifetime = new CancellationTokenSource();
        _session.Changed += SessionChanged;
        AdoptSnapshot(_session.Current);
    }

    internal void Deactivate()
    {
        _session.Changed -= SessionChanged;
        CancelValidation();
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
        IsBusy = false;
    }

    private void SessionChanged(object? sender, IcFileStateSnapshot snapshot)
    {
        CancellationTokenSource? lifetime = _lifetime;
        Dispatcher.UIThread.Post(() =>
        {
            if (lifetime is not null && ReferenceEquals(lifetime, _lifetime) && ReferenceEquals(snapshot, _session.Current))
            {
                AdoptSnapshot(snapshot);
            }
        });
    }

    private void AdoptSnapshot(IcFileStateSnapshot snapshot)
    {
        if (_document is not null && !_snapshot.Files.Where(file => file.IcId == OpenedIcId)
                .SequenceEqual(snapshot.Files.Where(file => file.IcId == OpenedIcId), ReferenceEqualityComparer.Instance))
        {
            MarkStale();
        }
        _snapshot = snapshot;
        FilterFiles();
        HashSet<string> modified = [.. snapshot.Files.Where(file => file.IcId == OpenedIcId)
            .SelectMany(static file => file.Changes).Select(static change => change.FieldId)];
        foreach (IcEditorField field in Fields.Values)
        {
            field.StoredModified = modified.Contains(field.Id);
        }
        LoadStatus = string.Join(Environment.NewLine, snapshot.Problems.Select(problem =>
            problem.Location.File + " · " + Text.Message(problem.Message)));
    }

    private void FilterFiles()
    {
        Files = [.. _snapshot.Files.Where(file => file.IcId.Contains(Search, StringComparison.OrdinalIgnoreCase))
            .Select(file => new IcEditorFile(file, Text.Modified))];
    }

    partial void OnSearchChanged(string value)
    {
        FilterFiles();
    }

    partial void OnReasonChanged(string value)
    {
        Edited();
    }

    [RelayCommand]
    private void Open()
    {
        IsOpen = true;
    }

    [RelayCommand]
    private void Close()
    {
        if (!IsBusy)
        {
            _ = AskToDiscard(() =>
            {
                Discard();
                IsOpen = false;
                return Task.CompletedTask;
            });
        }
    }

    internal Task SelectFileAsync(string id)
    {
        return IsBusy || id == OpenedIcId ? Task.CompletedTask : AskToDiscard(() => OpenDocumentAsync(id));
    }

    private Task AskToDiscard(Func<Task> action)
    {
        if (!HasEdits)
        {
            return action();
        }
        Confirmation = Text.DiscardQuestion;
        IsRestoreConfirmation = false;
        _confirmedAction = action;
        IsConfirmationOpen = true;
        return Task.CompletedTask;
    }

    private async Task OpenDocumentAsync(string id, bool reload = false)
    {
        if (_lifetime is null)
        {
            return;
        }
        CancelValidation();
        _requestedIcId = id;
        CancellationToken token = _lifetime.Token;
        IsBusy = true;
        RefreshActions();
        try
        {
            if (reload)
            {
                IcFileStateSnapshot snapshot = await _session.ReloadAsync(token);
                if (token.IsCancellationRequested)
                {
                    return;
                }
                AdoptSnapshot(snapshot);
                if (snapshot.Problems.Any(static problem => problem.Kind == IcFileLoadProblemKind.Refusal))
                {
                    CanReload = true;
                    Status = LoadStatus;
                    Edited();
                    return;
                }
            }
            IcFileEditResult result = await _editor.OpenAsync(id, token);
            if (!token.IsCancellationRequested)
            {
                ApplyResult(result);
                if (result is not IcFileEditResult.Opened)
                {
                    Edited();
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The modal owner has detached.
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                IsBusy = false;
                RefreshActions();
            }
        }
    }

    private void AdoptDocument(IcFileEditDocument document, bool preserveStale = false)
    {
        AdoptSnapshot(_session.Current);
        // Read after adoption: a publication whose posted callback has not run yet also makes the document stale.
        bool stale = preserveStale && CanReload;
        _adopting = true;
        try
        {
            _document = document;
            OpenedIcId = document.IcId;
            HashSet<string> modified = [.. _snapshot.Files.Where(file => file.IcId == document.IcId)
                .SelectMany(static file => file.Changes).Select(static change => change.FieldId)];
            Fields = IcEditorTree.Leaves(document.Fields).ToDictionary(static field => field.Id,
                field => new IcEditorField(field, Text, Edited, modified.Contains(field.Id)), StringComparer.Ordinal);
            RootFields = [.. document.Fields.Where(static field => field.Kind != IcFileFieldKind.Group)
                .Select(field => Fields[field.Id])];
            for (int index = 0; index < RootFields.Count; index++)
            {
                RootFields[index].HeaderWidth = index == 0 ? 130 : index == 1 ? 210 : 150;
            }
            string? tab = SelectedTab?.Label;
            Tabs = IcEditorTree.Tabs(document, Fields, Text);
            SelectedTab = Tabs.FirstOrDefault(item => item.Label == tab) ?? (Tabs.Count > 0 ? Tabs[0] : null);
            Reason = string.Empty;
            Issues = [];
            Status = string.Empty;
            CanReload = false;
            _validated = false;
            SaveBlock = null;
            OnPropertyChanged(nameof(Fields));
            OnPropertyChanged(nameof(HasRootFields));
            OnPropertyChanged(nameof(HasTabs));
        }
        finally
        {
            _adopting = false;
        }
        if (stale)
        {
            MarkStale();
        }
        RefreshActions();
    }

    [RelayCommand]
    private void Discard()
    {
        if (!IsBusy)
        {
            CancelValidation();
            if (_document is not null)
            {
                AdoptDocument(_document, preserveStale: true);
            }
            else
            {
                Reason = string.Empty;
            }
        }
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        string? id = _requestedIcId ?? _document?.IcId;
        if (id is not null && !IsBusy)
        {
            await AskToDiscard(() => OpenDocumentAsync(id, reload: true));
        }
    }

    [RelayCommand]
    private void CancelConfirmation()
    {
        _confirmedAction = null;
        IsConfirmationOpen = false;
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        Func<Task>? action = _confirmedAction;
        CancelConfirmation();
        if (action is not null)
        {
            await action();
        }
    }

    [RelayCommand]
    private void FocusIssue(IcEditorIssue? issue)
    {
        if (issue is not null && Fields.ContainsKey(issue.FieldId))
        {
            SelectedTab = Tabs.FirstOrDefault(tab => tab.Rows.Any(row => row.Fields.Any(field => field.Id == issue.FieldId))) ?? SelectedTab;
            FocusFieldRequested?.Invoke(this, issue.FieldId);
        }
    }

    private void RefreshActions()
    {
        OnPropertyChanged(nameof(HasEdits));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(SaveLabel));
        SaveCommand.NotifyCanExecuteChanged();
    }
}

internal sealed record IcEditorFile(IcFileState State, string ModifiedLabel)
{
    public string Id => State.IcId;
    public bool IsModified => State.IsUserModified;
}

internal sealed record IcEditorIssue(string FieldId, string Message);
