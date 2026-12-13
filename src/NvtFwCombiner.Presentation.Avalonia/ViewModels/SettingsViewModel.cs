using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class SettingsViewModel : ObservableObject
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    private Task<bool> WaitForWindowPublicationAsync(CancellationToken cancellationToken = default)
    {
        return WindowPublication?.WaitToPublishAsync(static () => true, cancellationToken) ?? Task.FromResult(true);
    }

    private bool MayPublishWindow => WindowPublication?.CanPublish ?? true;

    private readonly Lock _windowOperationsLock = new();
    private TaskCompletionSource _windowOperationsIdle = CompletedIdleSignal();
    private int _windowOperationsInFlight;

    internal Task WhenOperationsIdleAsync()
    {
        lock (_windowOperationsLock)
        {
            return _windowOperationsIdle.Task;
        }
    }

    private WindowOperationRegistration BeginWindowOperation()
    {
        lock (_windowOperationsLock)
        {
            if (_windowOperationsInFlight++ == 0)
            {
                _windowOperationsIdle = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
        return new WindowOperationRegistration(this);
    }

    private static TaskCompletionSource CompletedIdleSignal()
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        signal.SetResult();
        return signal;
    }

    private sealed class WindowOperationRegistration(SettingsViewModel owner) : IDisposable
    {
        private SettingsViewModel? _owner = owner;

        public void Dispose()
        {
            SettingsViewModel? owner = Interlocked.Exchange(ref _owner, null);
            if (owner is null)
            {
                return;
            }
            lock (owner._windowOperationsLock)
            {
                if (--owner._windowOperationsInFlight == 0)
                {
                    _ = owner._windowOperationsIdle.TrySetResult();
                }
            }
        }
    }

    private readonly string _appVersion;
    private readonly Func<ShellTextResources> _textProvider;
    private readonly IVersionManagementExperience? _versionManagement;
    private readonly Func<CancellationToken, Task<IEventBufferFormatConfigurationSession>>? _eventBufferFormatConfigurationSessionFactory;

    internal SettingsViewModel(
        string appVersion,
        ICanonicalSupportMatrixQuery supportMatrixQuery,
        Func<ShellTextResources> textProvider,
        IVersionManagementExperience? versionManagement = null,
        Func<CancellationToken, Task<IEventBufferFormatConfigurationSession>>? eventBufferFormatConfigurationSessionFactory = null,
        Func<CancellationToken, Task<IToolchainRuntimeConfigurationSession>>? toolchainRuntimeConfigurationSessionFactory = null,
        PresentationHostServices? hostServices = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appVersion);
        _appVersion = appVersion;
        _textProvider = textProvider ?? throw new ArgumentNullException(nameof(textProvider));
        _versionManagement = versionManagement;
        _eventBufferFormatConfigurationSessionFactory = eventBufferFormatConfigurationSessionFactory;
        _toolchainSessionFactory = toolchainRuntimeConfigurationSessionFactory;
        SupportMatrix = new SupportMatrixPresentationViewModel(supportMatrixQuery);
        Scripts = hostServices?.UserScriptCatalog is not { } userScripts ? null
            : new ScriptSettingsViewModel(userScripts, textProvider,
                section => SelectedSection = section != SettingsSection.Scripts || IsInterpretersSelected
                    ? section : SelectedSection, hostServices.UserScriptInterpreterSettings);
    }

    public ObservableCollection<SettingSummaryViewModel> OverviewRows { get; } = [];

    public ObservableCollection<SettingSummaryViewModel> CapabilityRows { get; } = [];

    public IReadOnlyList<SettingChoiceViewModel> ThemeChoices { get; } =
    [
        new("System", "System"),
        new("Light", "Light"),
        new("Dark", "Dark"),
    ];

    public IReadOnlyList<SettingChoiceViewModel> LanguageChoices { get; } =
    [
        new("English", "English"),
        new("Traditional Chinese", "Traditional Chinese"),
    ];

    /// <summary>Focused immutable Support Matrix disclosure.</summary>
    public SupportMatrixPresentationViewModel SupportMatrix { get; }
    public ScriptSettingsViewModel? Scripts { get; }
    public bool HasScripts => Scripts is not null;
    public bool IsScriptsSelected => SelectedSection == SettingsSection.Scripts;
    public bool IsInterpretersSelected => SelectedSection == SettingsSection.Interpreters;
    public bool IsScriptSectionSelected => HasScripts && (IsScriptsSelected || IsInterpretersSelected);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewSelected), nameof(IsPreferencesSelected), nameof(IsVersionSelected))]
    [NotifyPropertyChangedFor(nameof(IsEventBufferFormatSelected), nameof(IsToolchainSelected), nameof(IsConfigSelected))]
    [NotifyPropertyChangedFor(nameof(IsScriptsSelected), nameof(IsInterpretersSelected), nameof(IsScriptSectionSelected))]
    [NotifyPropertyChangedFor(nameof(IsSupportMatrixOpen))]
    public partial SettingsSection SelectedSection { get; private set; }

    public bool IsOverviewSelected => SelectedSection == SettingsSection.Overview;

    public bool IsPreferencesSelected => SelectedSection == SettingsSection.Preferences;

    public bool IsVersionSelected => SelectedSection == SettingsSection.Version;

    public bool IsEventBufferFormatSelected => SelectedSection == SettingsSection.EventBufferFormat;
    public bool IsToolchainSelected => SelectedSection == SettingsSection.Toolchain;
    public bool IsConfigSelected => IsEventBufferFormatSelected || IsToolchainSelected;

    public bool IsSupportMatrixOpen => SelectedSection == SettingsSection.SupportMatrix;

    internal void Refresh(ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ApplyChoiceLabels(text);
        RefreshVersionLabels();
        RefreshEventBufferFormatLabels();
        RefreshToolchainLabels();
        Scripts?.RefreshText();
        SupportMatrix.Refresh(text);
        CapabilityCatalogSummary? summary = SupportMatrix.AuthoringSummary;
        bool published = SupportMatrix.CatalogState is CanonicalSupportMatrixCatalogState.Current or
            CanonicalSupportMatrixCatalogState.LastKnownGood;
        bool loading = SupportMatrix.CatalogState == CanonicalSupportMatrixCatalogState.Loading;
        string pendingValue = loading ? text.SelectLanguage("Loading…", "載入中…") : text.NotAvailableLabel;
        string pendingStatus = loading ? text.SupportMatrixCatalogStateValue(SupportMatrix.CatalogState)
            : text.SelectLanguage("Unavailable", "無法使用");

        string CatalogStatus(string status)
        {
            return published ? status : pendingStatus;
        }

        string CatalogIcValue(int count)
        {
            return published
                ? text.SelectLanguage($"{count} {(count == 1 ? "IC" : "ICs")}", $"{count} 個 IC")
                : pendingValue;
        }

        OverviewRows.ReplaceRows(
        [
            new(text.SelectLanguage("App version", "應用程式版本"), _appVersion,
                text.SelectLanguage("Application version in the installed package.", "目前安裝套件的應用程式版本。"),
                text.SelectLanguage("Current", "目前版本")),
            new(text.SelectLanguage("IC catalog", "IC 目錄"),
                published ? $"{summary?.CatalogIcCount ?? 0}" : pendingValue,
                text.SelectLanguage("ICs with at least one authoring-available route; workflows remain independent.",
                    "至少有一條可編輯路徑的 IC；每個工作流程仍分開判定。"),
                CatalogStatus(text.SelectLanguage("Catalog", "目錄"))),
            new("Standard Merge", CatalogIcValue(summary?.StandardMergeProfileCount ?? 0),
                text.SelectLanguage("ICs with at least one Standard Merge route available to ordinary authoring selectors.",
                    "至少有一條 Standard Merge 路徑可出現在一般編輯選擇器中的 IC。"),
                CatalogStatus(text.SelectLanguage("Authoring available", "可編輯"))),
        ]);
        CapabilityRows.ReplaceRows(
        [
            new(text.SelectLanguage("CtrlRAM Replace available ICs", "CtrlRAM Replace 可用的 IC"),
                CatalogIcValue(summary?.CtrlRamReplaceAvailableIcCount ?? 0),
                text.SelectLanguage("Available to ordinary authoring selectors; see the matrix for execution, publication, and evidence.",
                    "可出現在一般編輯選擇器中；執行、發布與證據狀態請見支援矩陣。"),
                CatalogStatus(text.SupportMatrixAuthoringValue(CapabilityAuthoringAvailability.Available))),
        ]);
    }

    private void ApplyChoiceLabels(ShellTextResources text)
    {
        ThemeChoices[0].Label = text.SystemThemeChoiceLabel;
        ThemeChoices[1].Label = text.LightThemeChoiceLabel;
        ThemeChoices[2].Label = text.DarkThemeChoiceLabel;
        LanguageChoices[0].Label = text.EnglishLanguageChoiceLabel;
        LanguageChoices[1].Label = text.ChineseTraditionalLanguageChoiceLabel;
    }

    [RelayCommand]
    private void SelectSection(SettingsSection section)
    {
        switch (section)
        {
            case SettingsSection.SupportMatrix:
                SupportMatrix.Refresh(_textProvider());
                break;
            case SettingsSection.Version:
                _ = RefreshVersionAsync(isAutomatic: false).ContinueWith(completed =>
                    Trace.TraceError("Settings version refresh failed: {0}", completed.Exception),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                break;
            case SettingsSection.EventBufferFormat:
                BeginEventBufferFormatLoad();
                break;
            case SettingsSection.Toolchain:
                BeginToolchainLoad();
                break;
            case SettingsSection.Scripts or SettingsSection.Interpreters:
                Scripts?.BeginSectionLoad(section);
                break;
            case SettingsSection.Overview or SettingsSection.Preferences:
            default:
                break;
        }
        SelectedSection = section;
    }
}
