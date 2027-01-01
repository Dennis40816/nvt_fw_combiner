using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Independent path drafts and settings receipts; only a Ready catalog completes recovery.</summary>
internal sealed partial class ScriptInterpretersViewModel : ObservableObject
{
    private readonly IUserScriptInterpreterSettingsRepository? _repository;
    private readonly Func<ShellTextResources> _textProvider;
    private readonly Action _back;
    private UserScriptStoreFailure? _failure;
    private UserScriptInterpreterSettingsResult.Refused? _refusal;
    private bool _staleReloaded;
    // The paths of the last adopted receipt; boxes that differ from it hold an unsaved draft.
    private (string Python, string PowerShell) _saved = (string.Empty, string.Empty);

    public ScriptInterpretersViewModel(IUserScriptInterpreterSettingsRepository? repository,
        ScriptSettingsViewModel scripts, Func<ShellTextResources> textProvider, Action back)
    {
        _repository = repository;
        Scripts = scripts;
        _textProvider = textProvider;
        _back = back;
        scripts.PropertyChanged += (_, _) => RefreshText();
    }

    public ScriptSettingsViewModel Scripts { get; }
    public ScriptTextResources Text => new(_textProvider().Language);
    public bool HasSettings => _repository is not null;
    public bool CanEdit => !IsBusy && Revision is not null;
    // Without a receipt (failed read) there is nothing to edit against, so the next load replaces the boxes.
    private bool HasUnsavedDraft => Revision is not null && (PythonPath, PowerShellPath) != _saved;
    public bool HasError => _failure is not null || Scripts.HasError;
    public bool HasNotice => !HasSettings || HasError || _staleReloaded;
    public string Notice => !HasSettings ? Text.InterpreterSettingsUnavailable
        : _failure is { } failure ? Text.Failure(failure, _refusal?.Path, language: _refusal?.Language)
        : _staleReloaded ? Text.InterpreterSettingsReloaded : Scripts.Notice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial long? Revision { get; private set; }

    [ObservableProperty]
    public partial string PythonPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PowerShellPath { get; set; } = string.Empty;

    [RelayCommand]
    private Task LoadAsync()
    {
        return IsBusy ? Task.CompletedTask : OperateAsync(HasUnsavedDraft ? RefreshDraftRevisionAsync : LoadSettingsAsync);
    }

    // The draft stays in the boxes. The revision is shared with the script list, so it moves on only while the
    // saved paths are still the ones the draft was typed against; newer saved paths keep Save stale.
    private async Task RefreshDraftRevisionAsync()
    {
        UserScriptInterpreterSettingsResult result = await _repository!.ReadInterpreterSettingsAsync(CancellationToken.None);
        if (result is not UserScriptInterpreterSettingsResult.Ready ready)
        {
            _ = Adopt(result);
        }
        else if (Boxes(ready.Settings) == _saved)
        {
            Revision = ready.Revision;
        }
    }

    private async Task LoadSettingsAsync()
    {
        Revision = null;
        if (_repository is not null)
        {
            _ = Adopt(await _repository.ReadInterpreterSettingsAsync(CancellationToken.None));
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task SaveAsync()
    {
        return CanEdit ? OperateAsync(SaveSettingsAsync) : Task.CompletedTask;
    }

    private async Task SaveSettingsAsync()
    {
        UserScriptInterpreterSettingsResult result = await SaveDraftAsync();
        if (result is UserScriptInterpreterSettingsResult.Refused { Failure: UserScriptStoreFailure.StaleRevision })
        {
            // A script import moves the shared revision too; the draft is lost only when the saved paths changed.
            UserScriptInterpreterSettingsResult latest = await _repository!.ReadInterpreterSettingsAsync(CancellationToken.None);
            if (latest is not UserScriptInterpreterSettingsResult.Ready ready || Boxes(ready.Settings) != _saved)
            {
                Revision = null;
                _ = Adopt(latest);
                _staleReloaded = Revision is not null;
                return;
            }
            Revision = ready.Revision;
            result = await SaveDraftAsync();
        }

        if (!Adopt(result)) { return; }
        if (await Scripts.RefreshCatalogAsync()) { _back(); }
    }

    private ValueTask<UserScriptInterpreterSettingsResult> SaveDraftAsync()
    {
        UserScriptInterpreterSettingsEdit edit = new(new(
            string.IsNullOrWhiteSpace(PythonPath) ? null : PythonPath,
            string.IsNullOrWhiteSpace(PowerShellPath) ? null : PowerShellPath), Revision!.Value);
        return _repository!.SaveInterpreterSettingsAsync(edit, CancellationToken.None);
    }

    private bool Adopt(UserScriptInterpreterSettingsResult result)
    {
        if (result is UserScriptInterpreterSettingsResult.Ready ready)
        {
            (PythonPath, PowerShellPath) = _saved = Boxes(ready.Settings);
            Revision = ready.Revision;
            return true;
        }
        _refusal = (UserScriptInterpreterSettingsResult.Refused)result;
        _failure = _refusal.Failure;
        return false;
    }

    private static (string Python, string PowerShell) Boxes(UserScriptInterpreterSettings settings)
    {
        return (settings.PythonPath ?? string.Empty, settings.PowerShellPath ?? string.Empty);
    }

    private bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Cancel()
    {
        (PythonPath, PowerShellPath) = _saved;
        _back();
    }

    private async Task OperateAsync(Func<Task> operation)
    {
        IsBusy = true;
        _failure = null;
        _refusal = null;
        _staleReloaded = false;
        RefreshText();
        try
        {
            await operation();
        }
        catch (Exception)
        {
            _failure = UserScriptStoreFailure.Unavailable;
        }
        finally
        {
            IsBusy = false;
            RefreshText();
        }
    }

    public void ReportUnavailable()
    {
        _failure = UserScriptStoreFailure.Unavailable;
        _refusal = null;
        RefreshText();
    }

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(HasError));
    }
}
