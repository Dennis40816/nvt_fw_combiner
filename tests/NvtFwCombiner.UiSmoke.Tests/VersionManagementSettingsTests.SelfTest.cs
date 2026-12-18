using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VersionManagementSettingsTests
{
    /// <summary>Potentially slow network metadata checks never begin on the UI synchronization context.</summary>
    [Fact]
    public async Task EnvironmentSelfTestRunsSlowSourceInspectionOffUiContext()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false))
        {
            SelfTestGate = gate,
            SelfTestStarted = started,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        var uiContext = new SynchronizationContext();
        SynchronizationContext? previous = SynchronizationContext.Current;
        Task checking;
        try
        {
            SynchronizationContext.SetSynchronizationContext(uiContext);
            checking = viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        await started.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.NotSame(uiContext, experience.SelfTestSynchronizationContext);
        Assert.True(viewModel.Settings.IsSourceChecking);
        Assert.True(viewModel.Settings.IsVersionSelfTestRunning);

        gate.SetResult();
        await checking;
    }

    /// <summary>Slow registry reads keep the approved loading state visible until content validation completes.</summary>
    [Fact]
    public async Task EnvironmentSelfTestKeepsLoadingStateForCompleteAsyncRead()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false))
        {
            SelfTestGate = gate,
            SelfTestStarted = started,
            SelfTestResult = new(UpdateSourceRegistryLoadIssue.InvalidManifest, []),
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);

        Task checking = viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, experience.SelfTests);
        Assert.True(viewModel.Settings.IsSourceChecking);
        Assert.True(viewModel.Settings.IsVersionSelfTestRunning);
        Assert.True(viewModel.Settings.IsVersionBusy);
        Assert.Contains("Running", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);

        gate.SetResult();
        await checking;

        Assert.False(viewModel.Settings.IsSourceChecking);
        Assert.False(viewModel.Settings.IsVersionSelfTestRunning);
        Assert.False(viewModel.Settings.IsVersionBusy);
        Assert.Contains("invalid", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The Version heading action runs one typed self-test and exposes no source path.</summary>
    [Fact]
    public async Task EnvironmentSelfTestUsesApplicationResultAndClearsBusyState()
    {
        const string privateSource = @"C:\Users\operator\private-update-root";
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false))
        {
            SelfTestResult = new(
                UpdateSourceRegistryLoadIssue.None,
                [new(
                    privateSource,
                    UpdateSourceRegistryEntryStatus.Latest,
                    UpdateCatalogLoadIssue.None,
                    ManagedVersionInstallIssue.None,
                    ManagedAppVersion.Parse("0.10.6"),
                    isVerified: true)],
                [
                    new(1, UpdateSourceRegistryLoadIssue.None, 8, IsSelected: true),
                    new(2, UpdateSourceRegistryLoadIssue.None, 7, IsSelected: false),
                ]),
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);

        await viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);

        Assert.Equal(1, experience.SelfTests);
        Assert.Contains("passed", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1/1", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.Contains("0.10.6", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.Contains("Primary", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.Contains("stale revision 7", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.DoesNotContain(privateSource, viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.False(viewModel.Settings.IsSourceChecking);
        Assert.False(viewModel.Settings.IsVersionSelfTestRunning);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }

    /// <summary>Settings renders the CLI test cases without leaking source paths or reporting false success.</summary>
    [Fact]
    public async Task EnvironmentSelfTestUsesSharedRegistryAndCandidateOutcomes()
    {
        const string missing = "Primary: the fixed Registry file is missing · ";
        const string selected = "Backup 1: revision 8 selected";
        const string unavailable = " · Latest: source folder is unavailable";

        await AssertStatusAsync(VersionSelfTestCases.MissingRegistry,
            "Self-test failed: the fixed Registry file is missing. " + missing + "Backup 1: the fixed Registry request timed out");
        await AssertStatusAsync(VersionSelfTestCases.StateUnavailable,
            "Self-test failed: the durable version state is unavailable. " + missing + selected);
        await AssertStatusAsync(VersionSelfTestCases.Rollback,
            "Self-test failed: the selected Registry revision is older than the last accepted revision. " +
            missing + "Backup 1: stale revision 7 (accepted 8)");
        await AssertStatusAsync(VersionSelfTestCases.Unverified,
            "Self-test failed: 0/1 automatic sources verified. " + missing + selected + unavailable);
        await AssertStatusAsync(VersionSelfTestCases.Partial,
            "Self-test needs attention: 1/2 automatic sources verified. " + missing + selected + unavailable +
            " · Available: version 0.10.6 verified");
        await AssertStatusAsync(VersionSelfTestCases.Partial,
            "自我測試需要注意：1/2 個自動來源驗證成功。 主要: 找不到固定 Registry 檔案 · 備援 1：已選用版本 8 · 最新：來源資料夾無法使用 · 可用：版本 0.10.6 驗證成功",
            "Traditional Chinese");
    }

    private static async Task AssertStatusAsync(
        VersionEnvironmentSelfTestResult result, string expected, string language = "English")
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false)) { SelfTestResult = result };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        viewModel.SelectedLanguage = language;
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);

        await viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);

        Assert.Equal(expected, viewModel.Settings.VersionOperationStatus);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }

    /// <summary>A missing immutable locator is reported as a typed failure without throwing.</summary>
    [Fact]
    public async Task EnvironmentSelfTestReportsMissingRegistryLocator()
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false))
        {
            SelfTestResult = new(UpdateSourceRegistryLoadIssue.NotConfigured, []),
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);

        await viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);

        Assert.Equal(1, experience.SelfTests);
        Assert.Contains("failed", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not configured", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NotConfigured", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }

    /// <summary>Authentication and timeout failures remain actionable and localized without raw enum leakage.</summary>
    [Theory]
    [InlineData(
        UpdateSourceRegistryLoadIssue.AuthenticationRequired,
        "English",
        "configured HTTPS source")]
    [InlineData(
        UpdateSourceRegistryLoadIssue.AuthenticationRequired,
        "Traditional Chinese",
        "設定的 HTTPS 來源")]
    [InlineData(
        UpdateSourceRegistryLoadIssue.RegistryTimedOut,
        "English",
        "timed out")]
    [InlineData(
        UpdateSourceRegistryLoadIssue.RegistryTimedOut,
        "Traditional Chinese",
        "請求逾時")]
    public async Task EnvironmentSelfTestLocalizesRemoteRegistryFailures(
        UpdateSourceRegistryLoadIssue issue,
        string language,
        string expected)
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false))
        {
            SelfTestResult = new(issue, []),
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.SelectedLanguage = language;

        await viewModel.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);

        Assert.Contains(expected, viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(issue.ToString(), viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.DoesNotContain("novatekcomtw", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }
}
