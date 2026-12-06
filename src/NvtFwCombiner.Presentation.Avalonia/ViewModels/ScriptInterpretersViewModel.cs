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
    private bool _staleReloaded;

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
    public bool HasError => _failure is not null || Scripts.HasError;
    public bool HasNotice => !HasSettings || HasError || _staleReloaded;
    public string Notice => !HasSettings ? Text.InterpreterSettingsUnavailable
        : _failure is { } failure ? Text.Failure(failure)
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
        return IsBusy ? Task.CompletedTask : OperateAsync(LoadSettingsAsync);
    }

    private async Task LoadSettingsAsync()
    {
        Revision = null;
        if (_repository is null)
        {
            return;
        }
        UserScriptInterpreterSettingsResult result = await _repository.ReadInterpreterSettingsAsync(CancellationToken.None);
        if (result is UserScriptInterpreterSettingsResult.Ready ready)
        {
            Adopt(ready);
        }
        else
        {
            _failure = ((UserScriptInterpreterSettingsResult.Refused)result).Failure;
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task SaveAsync()
    {
        return !CanEdit ? Task.CompletedTask : OperateAsync(async () =>
        {
            UserScriptInterpreterSettingsEdit edit = new(new(
                string.IsNullOrWhiteSpace(PythonPath) ? null : PythonPath,
                string.IsNullOrWhiteSpace(PowerShellPath) ? null : PowerShellPath), Revision!.Value);
            UserScriptInterpreterSettingsResult result = await _repository!.SaveInterpreterSettingsAsync(edit, CancellationToken.None);
            if (result is UserScriptInterpreterSettingsResult.Ready ready)
            {
                Adopt(ready);
                if (Scripts.LoadCommand.ExecutionTask is { IsCompleted: false } loading)
                {
                    await loading;
                }
                if (await Scripts.ReloadCatalogAsync())
                {
                    _back();
                }
            }
            else if (result is UserScriptInterpreterSettingsResult.Refused refused)
            {
                if (refused.Failure == UserScriptStoreFailure.StaleRevision)
                {
                    await LoadSettingsAsync();
                    _staleReloaded = Revision is not null;
                }
                else
                {
                    _failure = refused.Failure;
                }
            }
        });
    }

    private void Adopt(UserScriptInterpreterSettingsResult.Ready ready)
    {
        PythonPath = ready.Settings.PythonPath ?? string.Empty;
        PowerShellPath = ready.Settings.PowerShellPath ?? string.Empty;
        Revision = ready.Revision;
    }

    private bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Cancel()
    {
        _back();
    }

    private async Task OperateAsync(Func<Task> operation)
    {
        IsBusy = true;
        _failure = null;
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
