using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public string ShellVersion { get; }

    public string AppVersion { get; }

    public ShellTextResources Text { get; private set; } = ShellTextResources.For(ShellLanguage.English);

    public HexEditorWorkspaceViewModel HexEditorWorkspace =>
        _deferredState.GetHexEditorWorkspace(
            Text,
            _rawBinaryEditorFileSessions,
            HexEditorWorkspace_OnPropertyChanged);

    internal HexEditorWorkspaceViewModel? LoadedHexEditorWorkspace => _deferredState.LoadedHexEditorWorkspace;

    public PlanningCardText SettingsPreview => Text.SettingsPreview;

    public ShellPage SelectedPage { get; private set; } = ShellPage.Home;

    public bool IsHomeVisible => SelectedPage == ShellPage.Home;

    public bool IsMergeVisible => SelectedPage == ShellPage.Merge;

    public bool IsReplaceVisible => SelectedPage == ShellPage.Replace;

    public bool IsHexEditorVisible => SelectedPage == ShellPage.HexEditor;

    public IRelayCommand ShowHomeCommand { get; }

    public IRelayCommand OpenSettingsCommand { get; }

    public IRelayCommand CloseSettingsCommand { get; }

    public IRelayCommand ShowMergeCommand { get; }

    public IRelayCommand ShowReplaceCommand { get; }

    public IRelayCommand ShowHexEditorCommand { get; }

    public IRelayCommand RequestHexEditorSaveCommand { get; }

    public IRelayCommand RequestHexEditorUndoCommand { get; }

    public IRelayCommand RequestHexEditorRedoCommand { get; }

    public IRelayCommand BeginCtrlRamReplaceFromHomeCommand { get; }
    public IRelayCommand BeginGeneralReplaceFromHomeCommand { get; }
    public IRelayCommand BeginNormalMergeFromHomeCommand { get; }
    public IRelayCommand BeginAbMergeFromHomeCommand { get; }
    public IRelayCommand BeginGeneralMergeFromHomeCommand { get; }

    public IRelayCommand<string> RevealFileCommand { get; }
}
