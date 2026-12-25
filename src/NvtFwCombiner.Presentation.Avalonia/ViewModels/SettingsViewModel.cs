using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;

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
        new("System", ShellTextResources.Neutral.SystemThemeChoiceLabel),
        new("Light", ShellTextResources.Neutral.LightThemeChoiceLabel),
        new("Dark", ShellTextResources.Neutral.DarkThemeChoiceLabel),
    ];

    public IReadOnlyList<SettingChoiceViewModel> LanguageChoices { get; } =
    [
        new("English", ShellTextResources.Neutral.EnglishLanguageChoiceLabel),
        new("Traditional Chinese", ShellTextResources.Neutral.ChineseTraditionalLanguageChoiceLabel),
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
        string pendingValue = loading ? text.Get("SettingsLoading") : text.NotAvailableLabel;
        string pendingStatus = loading ? text.SupportMatrixCatalogStateValue(SupportMatrix.CatalogState)
            : text.Get("UnavailableLabel");

        string CatalogStatus(string status)
        {
            return published ? status : pendingStatus;
        }

        string CatalogIcValue(int count)
        {
            return published
                ? text.Format(count == 1 ? "SettingsIcCountSingle" : "SettingsIcCount", count)
                : pendingValue;
        }

        OverviewRows.ReplaceRows(
        [
            new(text.Get("SettingsAppVersion"), _appVersion,
                text.Get("SettingsAppVersionHint"),
                text.Get("CurrentLabel")),
            new(text.Get("SettingsCatalogTitle"),
                published ? $"{summary?.CatalogIcCount ?? 0}" : pendingValue,
                text.Get("SettingsCatalogHint"),
                CatalogStatus(text.Get("CatalogLabel"))),
            new(text.Get("SupportMatrixStandardMerge"), CatalogIcValue(summary?.StandardMergeProfileCount ?? 0),
                text.Get("SettingsStandardMergeHint"),
                CatalogStatus(text.Get("SettingsAuthoringAvailable"))),
        ]);
        CapabilityRows.ReplaceRows(
        [
            new(text.Get("SettingsCtrlRamAvailable"),
                CatalogIcValue(summary?.CtrlRamReplaceAvailableIcCount ?? 0),
                text.Get("SettingsCtrlRamHint"),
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

    internal Action<string, Exception> ReportUiFailure { get; set; } = static (_, _) => { };

    internal void SelectDiscoveredVersion()
    {
        SelectedSection = SettingsSection.Version;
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
                UiEvents.Run(nameof(RefreshVersionAsync), () => RefreshVersionAsync(isAutomatic: false), ReportUiFailure);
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
