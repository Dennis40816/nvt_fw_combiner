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
    [NotifyPropertyChangedFor(nameof(IsOverviewSelected))]
    [NotifyPropertyChangedFor(nameof(IsPreferencesSelected))]
    [NotifyPropertyChangedFor(nameof(IsVersionSelected))]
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
        bool chinese = text.Language == ShellLanguage.ChineseTraditional;
        CapabilityCatalogSummary? summary = SupportMatrix.AuthoringSummary;
        int catalogIcCount = summary?.CatalogIcCount ?? 0;
        bool hasPublication = SupportMatrix.CatalogState is
            CanonicalSupportMatrixCatalogState.Current or
            CanonicalSupportMatrixCatalogState.LastKnownGood;
        string pendingValue = SupportMatrix.CatalogState ==
            CanonicalSupportMatrixCatalogState.Loading
                ? chinese ? "載入中…" : "Loading…"
                : text.NotAvailableLabel;
        string pendingStatus = SupportMatrix.CatalogState ==
            CanonicalSupportMatrixCatalogState.Loading
                ? chinese ? "載入中" : "Loading"
                : chinese ? "無法使用" : "Unavailable";
        string CatalogValue(int value, string unit = "")
        {
            return hasPublication ? $"{value}{unit}" : pendingValue;
        }

        string CatalogStatus(string availableStatus)
        {
            return hasPublication ? availableStatus : pendingStatus;
        }

        string CatalogIcValue(int value)
        {
            return hasPublication
                ? chinese ? $"{value} 個 IC" : $"{value} {(value == 1 ? "IC" : "ICs")}"
                : pendingValue;
        }

        OverviewRows.ReplaceRows(
            [
                new SettingSummaryViewModel(
                    chinese ? "應用程式版本" : "App version",
                    _appVersion,
                    chinese ? "目前安裝套件的應用程式版本。" : "Application version in the installed package.",
                    chinese ? "目前版本" : "Current"),
                new SettingSummaryViewModel(
                    chinese ? "IC 目錄" : "IC catalog",
                    CatalogValue(catalogIcCount),
                    chinese
                        ? "至少有一條可編輯路徑的 IC；每個工作流程仍分開判定。"
                        : "ICs with at least one authoring-available route; workflows remain independent.",
                    CatalogStatus(chinese ? "目錄" : "Catalog")),
                new SettingSummaryViewModel(
                    "Standard Merge",
                    CatalogIcValue(summary?.StandardMergeProfileCount ?? 0),
                    chinese
                        ? "至少有一條 Standard Merge 路徑可出現在一般編輯選擇器中的 IC。"
                        : "ICs with at least one Standard Merge route available to ordinary authoring selectors.",
                    CatalogStatus(chinese ? "可編輯" : "Authoring available")),
            ]);

        CapabilityRows.ReplaceRows(
            [
                new SettingSummaryViewModel(
                    chinese ? "CtrlRAM Replace 可用的 IC" : "CtrlRAM Replace available ICs",
                    CatalogIcValue(summary?.CtrlRamReplaceAvailableIcCount ?? 0),
                    chinese
                        ? "可出現在一般編輯選擇器中；執行、發布與證據狀態請見支援矩陣。"
                        : "Available to ordinary authoring selectors; see the matrix for execution, publication, and evidence.",
                    CatalogStatus(chinese ? "可用" : "Available")),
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
        if (section == SettingsSection.SupportMatrix)
        {
            SupportMatrix.Refresh(_textProvider());
        }

        if (section == SettingsSection.Version)
        {
            Task refresh = RefreshVersionAsync(isAutomatic: false);
            _ = refresh.ContinueWith(completed =>
                Trace.TraceError("Settings version refresh failed: {0}", completed.Exception),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }

        if (section == SettingsSection.EventBufferFormat)
        {
            BeginEventBufferFormatLoad();
        }
        if (section == SettingsSection.Toolchain)
        {
            BeginToolchainLoad();
        }

        // Catalog refusal must not gate the independent interpreter settings read.
        Scripts?.BeginSectionLoad(section);
        SelectedSection = section;
    }
}
