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
    private bool _staleReloaded;
    // Set by a stale write: the drafts were typed against an older list, so the next adopted read drops them.
    private bool _discardDrafts;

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
    private bool HasMissingInterpreter => _snapshot is { } snapshot && Rows.Any(row =>
        !snapshot.Interpreters.Any(interpreter => interpreter.Language == row.CatalogEntry.Language &&
            (row.Entry.Interpreter is null || row.Entry.Interpreter == interpreter.Id)));
    public bool ShowsMissingInterpreter => !HasError && !_staleReloaded && HasMissingInterpreter;
    public bool ShowsInformation => !HasError && !ShowsMissingInterpreter;
    public bool HasNoInterpreters => Interpreters.Count == 0;
    public string Notice => _failure is { } failure ? Text.Failure(failure)
        : _staleReloaded ? Text.StaleReloaded
        : HasMissingInterpreter ? Text.MissingInterpreter : Text.ExecutionDisabled;
    public IReadOnlyList<ScriptInterpreterRowViewModel> Interpreters => _snapshot is { } snapshot
        ? [.. snapshot.Interpreters.Select(item => new ScriptInterpreterRowViewModel(
            item.Name, string.IsNullOrWhiteSpace(item.Version) ? "—" : item.Version))]
        : [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    public partial bool CanPickFile { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(IsUnavailable))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    [NotifyPropertyChangedFor(nameof(IsUnavailable))]
    public partial bool NeedsReload { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ScriptGlobalRowViewModel> Rows { get; private set; } = [];

    public void RefreshText()
    {
        OnPropertyChanged(nameof(CommonText));
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(ShowsMissingInterpreter));
        OnPropertyChanged(nameof(ShowsInformation));
        foreach (ScriptGlobalRowViewModel row in Rows)
        {
            row.RefreshText();
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        _ = await ReloadCatalogAsync();
    }

    public void BeginSectionLoad(SettingsSection section)
    {
        if (section is SettingsSection.Scripts or SettingsSection.Interpreters)
        {
            _ = LoadCommand.ExecuteAsync(null);
        }
        if (section == SettingsSection.Interpreters)
        {
            _ = InterpreterEditor.LoadCommand.ExecuteAsync(null);
        }
    }

    public async Task<bool> ReloadCatalogAsync()
    {
        if (IsBusy)
        {
            return false;
        }
        bool ready = false;
        await OperateAsync(async () => ready = await ReloadAsync());
        return ready;
    }

    private async Task<bool> ReloadAsync()
    {
        IsLoading = true;
        NeedsReload = true;
        try
        {
            UserScriptCatalogResult result = await catalog.ReadCatalogAsync([], CancellationToken.None);
            if (result is UserScriptCatalogResult.Ready ready)
            {
                Adopt(ready.Snapshot, preserveDrafts: !_discardDrafts);
                return true;
            }
            SetFailure(((UserScriptCatalogResult.Refused)result).Failure);
            return false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Adopt(UserScriptCatalogSnapshot snapshot, bool preserveDrafts)
    {
        Dictionary<UserScriptIdentity, ScriptGlobalRowViewModel> previous = Rows.ToDictionary(row => row.Entry.Script);
        Dictionary<UserScriptIdentity, UserScriptCatalogEntry> entries = snapshot.Entries.ToDictionary(entry => entry.Script);
        Rows = [.. snapshot.Globals.Select((entry, index) =>
        {
            ScriptGlobalRowViewModel row = new(entry, entries[entry.Script], index + 1, this);
            if (preserveDrafts && previous.TryGetValue(entry.Script, out ScriptGlobalRowViewModel? old) &&
                old.Entry.Timeout == entry.Timeout)
            {
                row.TimeoutText = old.TimeoutText;
            }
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
            SetFailure(UserScriptStoreFailure.InvalidTimeout);
            return Task.CompletedTask;
        }
        // Bounds belong to SaveGlobalsAsync. Only text-to-whole-seconds conversion lives here.
        return OperateAsync(() => SaveAsync(_snapshot!.Globals.Replace(row.Entry,
            row.Entry with { Timeout = TimeSpan.FromSeconds(seconds) })));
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
                    SetFailure(failure);
                    return;
                }
                // Import changes the catalog revision; keep unrelated timeout drafts during that read.
                if (await ReloadAsync())
                {
                    await SaveAsync(_snapshot!.Globals.Add(new UserScriptGlobalEntry(imported.Identity!)));
                }
            });
    }

    private async Task SaveAsync(ImmutableArray<UserScriptGlobalEntry> entries)
    {
        UserScriptCatalogResult result = await catalog.SaveGlobalsAsync(new(entries, _snapshot!.Revision), CancellationToken.None);
        if (result is UserScriptCatalogResult.Ready ready)
        {
            Adopt(ready.Snapshot, preserveDrafts: true);
        }
        else if (result is UserScriptCatalogResult.Refused refused)
        {
            if (refused.Failure == UserScriptStoreFailure.StaleRevision)
            {
                _discardDrafts = true;
                _staleReloaded = await ReloadAsync();
                NotifyNotice();
            }
            else
            {
                SetFailure(refused.Failure);
            }
        }
    }

    private async Task OperateAsync(Func<Task> operation)
    {
        IsBusy = true;
        SetFailure(null);
        try
        {
            await operation();
        }
        catch (Exception)
        {
            SetFailure(UserScriptStoreFailure.Unavailable);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetFailure(UserScriptStoreFailure? failure)
    {
        _failure = failure;
        _staleReloaded = false;
        NotifyNotice();
    }

    private void NotifyNotice()
    {
        OnPropertyChanged(nameof(Notice));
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
