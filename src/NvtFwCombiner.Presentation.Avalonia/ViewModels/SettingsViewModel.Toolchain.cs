using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Configuration;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class SettingsViewModel
{
    private readonly Func<CancellationToken, Task<IToolchainRuntimeConfigurationSession>>? _toolchainSessionFactory;
    private IToolchainRuntimeConfigurationSession? _toolchainSession;
    private ToolchainRuntimeSelection? _toolchainBaseline;
    private ToolchainRuntimeSelection? _toolchainDraft;
    private ToolchainRuntimeCandidateInspection? _toolchainInspection;
    private IReadOnlyList<ToolchainRuntimeConfigurationIssue> _toolchainIssues = [];
    private bool _toolchainLoadStarted;
    internal Func<CancellationToken, Task>? ToolchainAppliedAsync { get; set; }
    internal event EventHandler? ToolchainBrowseRequested;
    internal Task ToolchainLoadTask { get; private set; } = Task.CompletedTask;
    internal long ToolchainOperationGeneration { get; private set; }

    public ObservableCollection<ToolchainRuntimeCandidateInspection> ToolchainCandidates { get; } = [];

    [ObservableProperty]
    public partial bool IsToolchainBusy { get; private set; }

    [ObservableProperty]
    public partial bool IsToolchainCloseConfirmationOpen { get; private set; }

    [ObservableProperty]
    public partial string ToolchainOperationStatus { get; private set; } = string.Empty;

    /// <summary>The hover disclosure of the status line; any new status drops the earlier codes.</summary>
    [ObservableProperty]
    public partial string? ToolchainOperationStatusCodes { get; private set; }

    partial void OnToolchainOperationStatusChanged(string value) => ToolchainOperationStatusCodes = null;

    public bool IsBundledToolchainSelected => _toolchainDraft?.Source == ToolchainRuntimeSource.Bundled;
    public bool IsUserToolchainSelected => _toolchainDraft?.Source == ToolchainRuntimeSource.User;
    public bool HasToolchainUnsavedChanges => _toolchainDraft != _toolchainBaseline;
    public bool CanEditToolchain => _toolchainSession is not null && !IsToolchainBusy && !IsToolchainCloseConfirmationOpen;
    public bool CanSaveToolchain => CanEditToolchain && HasToolchainUnsavedChanges &&
        (IsBundledToolchainSelected || _toolchainInspection is { Verification: ToolchainRuntimeCandidateVerification.Verified, Identity: not null });
    public bool CanDiscardToolchain => CanEditToolchain && HasToolchainUnsavedChanges;
    public bool HasToolchainIssues => _toolchainIssues.Count > 0 || _toolchainInspection?.Verification == ToolchainRuntimeCandidateVerification.Rejected;
    private IEnumerable<(ToolchainRuntimeConfigurationIssue Issue, string? Path)> ToolchainIssues =>
        _toolchainIssues.Select(issue => (issue, issue.Code.StartsWith("toolchain-runtime.configuration.", StringComparison.Ordinal)
            ? null : _toolchainDraft?.Path ?? _toolchainInspection?.Identity?.Path));
    private string ToolchainMessage => _textProvider().FormatToolchainIssues(ToolchainIssues);
    public string ToolchainIssueTitle => ToolchainMessage.Split('\n', 2)[0];
    public string ToolchainIssueText => string.Join("\n", ToolchainMessage.Split('\n').Skip(1));
    // Raw codes and producer diagnostics remain in the existing hover disclosure.
    public string ToolchainIssueCodes => FormatToolchainCodes(ToolchainIssues);
    private static string FormatToolchainCodes(IEnumerable<(ToolchainRuntimeConfigurationIssue Issue, string? Path)> issues)
    {
        return string.Join("\n", issues.Select(static item =>
            (item.Path is null ? string.Empty : item.Path + "\n") + $"{item.Issue.Code}: {item.Issue.Message}").Distinct(StringComparer.Ordinal));
    }
    public string ToolchainRuntime => _toolchainInspection?.Identity is { } identity ? Path.GetFileName(identity.Path) : "—";
    public string ToolchainVersion => _toolchainInspection?.Identity?.FileVersion ?? "—";
    public string ToolchainArchitecture => _toolchainInspection?.Identity?.Architecture ?? "—";
    public string ToolchainSource => IsBundledToolchainSelected ? _textProvider().ToolchainIncludedLabel : _toolchainDraft?.Path ?? "—";
    public string ToolchainVerification => HasToolchainIssues ? _textProvider().ToolchainFailedLabel :
        _toolchainInspection?.Verification == ToolchainRuntimeCandidateVerification.Verified ? _textProvider().ToolchainVerifiedLabel :
        IsBundledToolchainSelected && _toolchainInspection?.Identity is not null ? _textProvider().ToolchainIncludedLabel : _textProvider().ToolchainUnknownLabel;
    public string ToolchainDraftStatus => IsToolchainBusy ? _textProvider().EventBufferFormatLoadingLabel :
        HasToolchainUnsavedChanges ? _textProvider().EventBufferFormatUnsavedChangesLabel : _textProvider().EventBufferFormatNoUnsavedChangesLabel;

    private void BeginToolchainLoad()
    {
        if (_toolchainLoadStarted || HasToolchainUnsavedChanges || _toolchainSessionFactory is null) { return; }
        _toolchainLoadStarted = true;
        ToolchainLoadTask = RunToolchainAsync(LoadToolchainAsync, "ToolchainLoadFailed", loading: true);
    }

    private async Task RunToolchainAsync(Func<long, Task> work, string failureKey, bool loading = false)
    {
        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        long operation = ++ToolchainOperationGeneration;
        IsToolchainBusy = true;
        try
        {
            await work(operation);
        }
        catch (Exception)
        {
            if (await WaitForWindowPublicationAsync() && operation == ToolchainOperationGeneration)
            {
                ToolchainOperationStatus = _textProvider().FormatToolchainFailure(failureKey, _toolchainDraft?.Path);
                if (loading) { _toolchainLoadStarted = false; }
            }
        }
        finally
        {
            if (MayPublishWindow && operation == ToolchainOperationGeneration) { IsToolchainBusy = false; }
        }
    }

    private async Task LoadToolchainAsync(long operation)
    {
        _toolchainSession ??= await _toolchainSessionFactory!(CancellationToken.None);
        ToolchainRuntimeConfigurationSnapshot snapshot = _toolchainSession.Current;
        ToolchainRuntimeConfigurationOperationResult result = snapshot.Status == ToolchainRuntimeConfigurationStatus.NotLoaded
            ? await _toolchainSession.ReloadAsync(CancellationToken.None)
            : new(snapshot, true, snapshot.Issues);
        if (!await WaitForWindowPublicationAsync() || operation != ToolchainOperationGeneration) { return; }
        _toolchainBaseline = _toolchainDraft = result.Snapshot.RequestedSelection;
        _toolchainIssues = result.Issues;
        await InspectToolchainDraftAsync(operation, result.Snapshot.Generation);
    }

    private async Task InspectToolchainDraftAsync(long operation, long generation)
    {
        ToolchainRuntimeCandidateInspection? inspection = _toolchainDraft switch
        {
            { Source: ToolchainRuntimeSource.Bundled } => await _toolchainSession!.InspectBundledAsync(CancellationToken.None),
            { Source: ToolchainRuntimeSource.User, Path: { } path } => await _toolchainSession!.InspectAsync(path, CancellationToken.None),
            _ => null,
        };
        if (!await WaitForWindowPublicationAsync() || !IsCurrentToolchain(operation, generation)) { return; }
        _toolchainInspection = inspection;
        _toolchainIssues = [.. _toolchainIssues, .. inspection?.Issues ?? []];
        RefreshToolchainLabels();
    }

    [RelayCommand(CanExecute = nameof(CanEditToolchain))]
    private Task SelectBundledToolchainAsync()
    {
        if (!CanEditToolchain) { return Task.CompletedTask; }
        SetToolchainDraft(new(ToolchainRuntimeSource.Bundled), []);
        return RunToolchainAsync(operation => InspectToolchainDraftAsync(operation, _toolchainSession!.Current.Generation),
            "ToolchainInspectFailed");
    }

    [RelayCommand(CanExecute = nameof(CanEditToolchain))]
    private void SelectUserToolchain()
    {
        if (!CanEditToolchain || IsUserToolchainSelected) { return; }
        ++ToolchainOperationGeneration;
        SetToolchainDraft(new(ToolchainRuntimeSource.User), []);
        RefreshToolchainLabels();
    }

    private void SetToolchainDraft(ToolchainRuntimeSelection? draft, IReadOnlyList<ToolchainRuntimeConfigurationIssue> issues)
    {
        _toolchainDraft = draft;
        _toolchainInspection = null;
        _toolchainIssues = issues;
        ToolchainOperationStatus = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanEditToolchain))]
    private void BrowseToolchain()
    {
        if (CanEditToolchain) { ToolchainBrowseRequested?.Invoke(this, EventArgs.Empty); }
    }

    internal Task InspectToolchainPathAsync(string path)
    {
        if (!CanEditToolchain) { return Task.CompletedTask; }
        long generation = _toolchainSession!.Current.Generation;
        SetToolchainDraft(new(ToolchainRuntimeSource.User, path), []);
        return RunToolchainAsync(async operation =>
        {
            ToolchainRuntimeCandidateInspection inspection = await _toolchainSession.InspectAsync(path, CancellationToken.None);
            if (!await WaitForWindowPublicationAsync() || !IsCurrentToolchain(operation, generation)) { return; }
            ApplyToolchainCandidate(inspection, path);
        }, "ToolchainInspectFailed");
    }

    private bool IsCurrentToolchain(long operation, long generation)
    {
        return operation == ToolchainOperationGeneration && generation == _toolchainSession!.Current.Generation;
    }

    [RelayCommand(CanExecute = nameof(CanEditToolchain))]
    private Task DetectToolchainAsync()
    {
        if (!CanEditToolchain) { return Task.CompletedTask; }
        long generation = _toolchainSession!.Current.Generation;
        return RunToolchainAsync(async operation =>
        {
            ToolchainOperationStatus = string.Empty;
            IReadOnlyList<ToolchainRuntimeCandidateInspection> candidates = await _toolchainSession.DetectAsync(CancellationToken.None);
            if (!await WaitForWindowPublicationAsync() || !IsCurrentToolchain(operation, generation)) { return; }
            ToolchainCandidates.ReplaceRows(candidates.Where(static candidate =>
                candidate is { Identity: not null, Verification: ToolchainRuntimeCandidateVerification.Verified }));
            (ToolchainRuntimeConfigurationIssue Issue, string? Path)[] rejected =
                [.. candidates.SelectMany(candidate => candidate.Issues.Select(issue => (issue, candidate.Identity?.Path)))];
            if (rejected.Length > 0)
            {
                ToolchainOperationStatus = _textProvider().FormatToolchainIssues(rejected);
                ToolchainOperationStatusCodes = FormatToolchainCodes(rejected);
            }
            else if (ToolchainCandidates.Count == 0)
            {
                ToolchainOperationStatus = _textProvider().ToolchainNoCandidatesLabel;
            }
        }, "ToolchainDetectFailed");
    }

    [RelayCommand(CanExecute = nameof(CanEditToolchain))]
    private void SelectToolchainCandidate(ToolchainRuntimeCandidateInspection candidate)
    {
        if (!CanEditToolchain) { return; }
        ++ToolchainOperationGeneration;
        ApplyToolchainCandidate(candidate, candidate.Identity?.Path);
    }

    private void ApplyToolchainCandidate(ToolchainRuntimeCandidateInspection candidate, string? path)
    {
        _toolchainDraft = new(ToolchainRuntimeSource.User, candidate.Identity?.Path ?? path,
            candidate.Verification == ToolchainRuntimeCandidateVerification.Verified ? candidate.Identity?.Sha256 : null);
        _toolchainInspection = candidate;
        _toolchainIssues = candidate.Issues;
        RefreshToolchainLabels();
    }

    [RelayCommand(CanExecute = nameof(CanSaveToolchain))]
    private Task SaveToolchainAsync()
    {
        return CanSaveToolchain ? RunToolchainAsync(SaveSelectionAsync, "ToolchainSaveFailed") : Task.CompletedTask;

        async Task SaveSelectionAsync(long operation)
        {
            ToolchainRuntimeConfigurationOperationResult result = await _toolchainSession!.SaveAsync(_toolchainDraft!, CancellationToken.None);
            if (!await WaitForWindowPublicationAsync() || operation != ToolchainOperationGeneration) { return; }
            _toolchainIssues = result.Issues;
            if (!result.Succeeded) { return; }

            _toolchainBaseline = _toolchainDraft = result.Snapshot.RequestedSelection;
            ToolchainOperationStatus = string.Empty;
            if (ToolchainAppliedAsync is null) { return; }
            try
            {
                await ToolchainAppliedAsync(CancellationToken.None);
            }
            catch (Exception)
            {
                if (await WaitForWindowPublicationAsync() && operation == ToolchainOperationGeneration)
                {
                    ToolchainOperationStatus = _textProvider().ToolchainRefreshFailedLabel;
                }
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanDiscardToolchain))]
    private Task DiscardToolchainChangesAsync()
    {
        if (!CanDiscardToolchain) { return Task.CompletedTask; }
        SetToolchainDraft(_toolchainBaseline, _toolchainSession!.Current.Issues);
        return RunToolchainAsync(operation => InspectToolchainDraftAsync(operation, _toolchainSession.Current.Generation),
            "ToolchainInspectFailed");
    }

    [RelayCommand]
    private void CancelToolchainClose()
    {
        IsToolchainCloseConfirmationOpen = false;
    }

    [RelayCommand]
    private async Task ConfirmToolchainCloseAsync()
    {
        if (!IsToolchainCloseConfirmationOpen || IsToolchainBusy) { return; }
        IsToolchainCloseConfirmationOpen = false;
        await DiscardToolchainChangesAsync();
        if (RequestSettingsClose()) { EventBufferFormatCloseAccepted?.Invoke(this, EventArgs.Empty); }
    }

    internal void InvalidateToolchainOperations()
    {
        ++ToolchainOperationGeneration;
        _toolchainLoadStarted = false;
        IsToolchainBusy = false;
    }

    internal void ReportToolchainBrowseFailure()
    {
        ToolchainOperationStatus = _textProvider().ToolchainOperationFailedLabel;
    }

    partial void OnIsToolchainBusyChanged(bool value) => RefreshToolchainLabels();
    partial void OnIsToolchainCloseConfirmationOpenChanged(bool value) => RefreshToolchainLabels();

    private void RefreshToolchainLabels()
    {
        foreach (string property in new[] { nameof(IsBundledToolchainSelected), nameof(IsUserToolchainSelected), nameof(HasToolchainUnsavedChanges),
            nameof(CanEditToolchain), nameof(CanSaveToolchain), nameof(CanDiscardToolchain), nameof(HasToolchainIssues), nameof(ToolchainIssueTitle), nameof(ToolchainIssueText), nameof(ToolchainIssueCodes),
            nameof(ToolchainRuntime), nameof(ToolchainVersion), nameof(ToolchainArchitecture), nameof(ToolchainSource), nameof(ToolchainVerification), nameof(ToolchainDraftStatus) })
        { OnPropertyChanged(property); }
        SelectBundledToolchainCommand.NotifyCanExecuteChanged();
        SelectUserToolchainCommand.NotifyCanExecuteChanged();
        BrowseToolchainCommand.NotifyCanExecuteChanged();
        DetectToolchainCommand.NotifyCanExecuteChanged();
        SelectToolchainCandidateCommand.NotifyCanExecuteChanged();
        SaveToolchainCommand.NotifyCanExecuteChanged();
        DiscardToolchainChangesCommand.NotifyCanExecuteChanged();
    }
}
