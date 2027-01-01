using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Projects catalog receipts; global edits never approve, execute or delete imported versions.</summary>
internal sealed partial class ScriptSettingsViewModel(
    IUserScriptCatalog catalog, Func<ShellTextResources> textProvider,
    Action<SettingsSection>? selectSection = null,
    IUserScriptInterpreterSettingsRepository? interpreterSettings = null) : ObservableObject
{
    private UserScriptCatalogSnapshot? _snapshot;
    private UserScriptStoreFailure? _failure;
    private string? _failureFileName;
    private UserScriptLanguage? _failureLanguage;
    private string? _failureTimeout;
    private bool _staleReloaded;
    // Set by a stale write: the drafts were typed against an older list, so the next adopted read drops them.
    private bool _discardDrafts;
    // The last read that started. A request refused while busy must not replace it.
    private Task<bool> _catalogRead = Task.FromResult(false);

    public ShellTextResources CommonText => textProvider();
    public ScriptTextResources Text => new(CommonText.Language);
    public long? Revision => _snapshot?.Revision;
    public bool CanEdit => !IsBusy && !NeedsReload && _snapshot is not null;
    public bool CanAdd => CanEdit && CanPickFile;
    public bool IsEmpty => _snapshot is not null && Rows.Count == 0 && !IsLoading;
    public bool HasError => _failure is not null;
    public bool CanRecoverInterpreter => _failure == UserScriptStoreFailure.InterpreterNotFound;
    public bool IsUnavailable => NeedsReload && !IsLoading;
    public ScriptInterpretersViewModel InterpreterEditor => field ??= new(interpreterSettings,
        this, textProvider, () => selectSection?.Invoke(SettingsSection.Scripts));
    public IRelayCommand OpenInterpretersCommand => field ??= new RelayCommand(() =>
    {
        BeginSectionLoad(SettingsSection.Interpreters);
        selectSection?.Invoke(SettingsSection.Interpreters);
    });
    private IReadOnlyList<string> MissingInterpreterScripts => _snapshot is { } snapshot
        ? [.. Rows.Where(row => !snapshot.Interpreters.Any(interpreter =>
            interpreter.Language == row.CatalogEntry.Language &&
            (row.Entry.Interpreter is null || row.Entry.Interpreter == interpreter.Id))).Select(static row => row.Name)]
        : [];
    private bool HasMissingInterpreter => MissingInterpreterScripts.Count > 0;
    public bool ShowsMissingInterpreter => !HasError && !_staleReloaded && HasMissingInterpreter;
    public bool ShowsInformation => !HasError && !ShowsMissingInterpreter;
    public bool HasNoInterpreters => Interpreters.Count == 0;
    public string Notice => _failure is { } failure ? Text.Failure(failure, _failureFileName, _failureTimeout, _failureLanguage)
        : _staleReloaded ? Text.StaleReloaded
        : HasMissingInterpreter ? Text.MissingInterpreterFor(string.Join(", ", MissingInterpreterScripts)) : string.Empty;
    public bool HasNotice => Notice.Length > 0;
    public IReadOnlyList<ScriptInterpreterRowViewModel> Interpreters => _snapshot is { } snapshot
        ? [.. snapshot.Interpreters.Select(item => new ScriptInterpreterRowViewModel(
            item.Name, string.IsNullOrWhiteSpace(item.Version) ? "—" : item.Version))]
        : [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    public partial bool CanPickFile { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanAdd))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(IsUnavailable))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanAdd), nameof(IsUnavailable))]
    public partial bool NeedsReload { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ScriptGlobalRowViewModel> Rows { get; private set; } = [];

    public void RefreshText()
    {
        OnPropertyChanged(nameof(CommonText));
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(ShowsMissingInterpreter));
        OnPropertyChanged(nameof(ShowsInformation));
        foreach (ScriptGlobalRowViewModel row in Rows)
        {
            row.RefreshText();
        }
    }

    public IAsyncRelayCommand LoadCommand => field ??= new AsyncRelayCommand(ReloadCatalogAsync);

    public void BeginSectionLoad(SettingsSection section)
    {
        if (section is not (SettingsSection.Scripts or SettingsSection.Interpreters)) { return; }
        _ = LoadCommand.ExecuteAsync(null);
        // Catalog refusal must not gate the independent interpreter settings read.
        if (section == SettingsSection.Interpreters) { _ = InterpreterEditor.LoadCommand.ExecuteAsync(null); }
    }

    public Task<bool> ReloadCatalogAsync()
    {
        return IsBusy ? Task.FromResult(false) : _catalogRead = OperateAsync(ReloadAsync);
    }

    /// <summary>Lets the running section load finish, then reads the catalog again.</summary>
    public async Task<bool> RefreshCatalogAsync()
    {
        _ = await _catalogRead;
        return await ReloadCatalogAsync();
    }

    private async Task<bool> ReloadAsync()
    {
        IsLoading = true;
        NeedsReload = true;
        try
        {
            return Adopt(await catalog.ReadCatalogAsync([], CancellationToken.None));
        }
        finally
        {
            IsLoading = false;
        }
    }

    private bool Adopt(UserScriptCatalogResult result)
    {
        if (result is UserScriptCatalogResult.Refused refused)
        {
            SetFailure(refused.Failure, refused.Subject, language: refused.Language);
            return false;
        }
        UserScriptCatalogSnapshot snapshot = ((UserScriptCatalogResult.Ready)result).Snapshot;
        var previous = Rows.ToDictionary(row => row.Entry.Script);
        var entries = snapshot.Entries.ToDictionary(entry => entry.Script);
        Rows = [.. snapshot.Globals.Select((entry, index) =>
        {
            ScriptGlobalRowViewModel row = new(entry, entries[entry.Script], index + 1, this);
            row.TimeoutText = !_discardDrafts && previous.TryGetValue(entry.Script, out ScriptGlobalRowViewModel? old) &&
                old.Entry.Timeout == entry.Timeout ? old.TimeoutText : row.SavedTimeout;
            return row;
        })];
        _snapshot = snapshot;
        _discardDrafts = false;
        NeedsReload = false;
        OnPropertyChanged(nameof(Revision));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(Interpreters));
        OnPropertyChanged(nameof(HasNoInterpreters));
        RefreshText();
        return true;
    }

    public Task MoveAsync(ScriptGlobalRowViewModel row, int targetIndex)
    {
        return !CanEdit || !Rows.Contains(row) || targetIndex < 0 || targetIndex >= Rows.Count || targetIndex == row.Order - 1
            ? Task.CompletedTask
            : OperateAsync(() => SaveAsync(_snapshot!.Globals.RemoveAt(row.Order - 1).Insert(targetIndex, row.Entry)));
    }

    public Task RemoveGlobalAsync(ScriptGlobalRowViewModel row)
    {
        return CanEdit && Rows.Contains(row)
            ? OperateAsync(() => SaveAsync(_snapshot!.Globals.Remove(row.Entry)))
            : Task.CompletedTask;
    }

    public Task CommitTimeoutAsync(ScriptGlobalRowViewModel row)
    {
        if (!CanEdit || !Rows.Contains(row) || row.TimeoutText == row.SavedTimeout)
        {
            return Task.CompletedTask;
        }
        if (!int.TryParse(row.TimeoutText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds))
        {
            SetFailure(UserScriptStoreFailure.InvalidTimeout, row.Name, row.TimeoutText);
            return Task.CompletedTask;
        }
        // Bounds belong to SaveGlobalsAsync. Only text-to-whole-seconds conversion lives here.
        return OperateAsync(async () =>
        {
            bool saved = await SaveAsync(_snapshot!.Globals.Replace(row.Entry,
                row.Entry with { Timeout = TimeSpan.FromSeconds(seconds) }));
            if (_failure == UserScriptStoreFailure.InvalidTimeout)
            {
                SetFailure(_failure, row.Name, row.TimeoutText);
            }
            return saved;
        });
    }

    internal void ForgetTimeoutFailure(string name)
    {
        if (_failure == UserScriptStoreFailure.InvalidTimeout && _failureFileName == name) { SetFailure(null); }
    }

    public Task ImportAsync(string name, string path)
    {
        return !CanEdit
            ? Task.CompletedTask
            : OperateAsync(async () =>
            {
                UserScriptLibraryResult imported = await catalog.ImportAsync(name, path, CancellationToken.None);
                if (imported.Failure is { } failure)
                {
                    SetFailure(failure, failure == UserScriptStoreFailure.Unavailable ? null : Path.GetFileName(name));
                    return false;
                }
                // Import changes the catalog revision; keep unrelated timeout drafts during that read.
                bool saved = await ReloadAsync() &&
                    await SaveAsync(_snapshot!.Globals.Add(new UserScriptGlobalEntry(imported.Identity!)));
                if (_failure is not null && _failureFileName is null) { SetFailure(_failure, _failure == UserScriptStoreFailure.Unavailable ? null : Path.GetFileName(name)); }
                return saved;
            });
    }

    private async Task<bool> SaveAsync(ImmutableArray<UserScriptGlobalEntry> entries)
    {
        UserScriptCatalogResult result = await catalog.SaveGlobalsAsync(new(entries, _snapshot!.Revision), CancellationToken.None);
        if (result is UserScriptCatalogResult.Refused { Failure: UserScriptStoreFailure.StaleRevision })
        {
            _discardDrafts = true;
            _staleReloaded = await ReloadAsync();
            NotifyNotice();
            return false;
        }
        return Adopt(result);
    }

    private async Task<bool> OperateAsync(Func<Task<bool>> operation)
    {
        IsBusy = true;
        SetFailure(null);
        try
        {
            return await operation();
        }
        catch (Exception)
        {
            SetFailure(UserScriptStoreFailure.Unavailable);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetFailure(UserScriptStoreFailure? failure, string? fileName = null, string? timeout = null, UserScriptLanguage? language = null)
    {
        _failure = failure;
        _failureFileName = fileName;
        _failureLanguage = language;
        _failureTimeout = timeout;
        _staleReloaded = false;
        NotifyNotice();
    }

    private void NotifyNotice()
    {
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(CanRecoverInterpreter));
        OnPropertyChanged(nameof(ShowsMissingInterpreter));
        OnPropertyChanged(nameof(ShowsInformation));
    }

    public void ReportUnavailable()
    {
        SetFailure(UserScriptStoreFailure.Unavailable);
    }
}
