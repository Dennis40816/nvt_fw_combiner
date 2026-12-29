using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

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
            SelfTestResult = await VersionSelfTestCases.FailureAsync(UpdateSourceRegistryLoadIssue.InvalidManifest),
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
            SelfTestResult = await VersionSelfTestCases.VerifiedAsync(privateSource, "0.10.6"),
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
        Assert.Contains("update source list version 7 is older", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.DoesNotContain(privateSource, viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.False(viewModel.Settings.IsSourceChecking);
        Assert.False(viewModel.Settings.IsVersionSelfTestRunning);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }

    /// <summary>Settings renders the CLI test cases without leaking source paths or reporting false success.</summary>
    [Fact]
    public async Task EnvironmentSelfTestUsesSharedRegistryAndCandidateOutcomes()
    {
        const string missing = "Primary: the update source list file is missing · ";
        const string selected = "Backup 1: update source list version 8 selected";
        const string unavailable = " · Latest: source folder is unavailable";

        await AssertStatusAsync(await VersionSelfTestCases.MissingRegistry,
            "The update environment self-test failed.\nCause: the update source list file is missing · " + missing + "Backup 1: the update source list request timed out\nCheck the reported cause, then select Run self-test.");
        await AssertStatusAsync(await VersionSelfTestCases.StateUnavailable,
            "The update environment self-test failed.\nCause: saved version information cannot be read · " + missing + selected + "\nCheck the reported cause, then select Run self-test.");
        await AssertStatusAsync(await VersionSelfTestCases.Rollback,
            "The update environment self-test failed.\nCause: the update source list is older than the one already accepted · " +
            missing + "Backup 1: update source list version 7 is older than the accepted version 8\nCheck the reported cause, then select Run self-test.");
        await AssertStatusAsync(await VersionSelfTestCases.Unverified,
            "Self-test failed.\nVerified automatic sources: 0/1; " + missing + selected + unavailable + "\nCheck the reported sources, then select Run self-test.");
        await AssertStatusAsync(await VersionSelfTestCases.Partial,
            "Self-test needs attention.\nVerified automatic sources: 1/2; " + missing + selected + unavailable +
            " · Available: version 0.10.6 verified\nCheck the reported sources, then select Run self-test.");
        await AssertStatusAsync(await VersionSelfTestCases.Partial,
            "自我測試需要注意。\n已驗證的自動來源：1/2；主要: 找不到更新來源清單檔案 · 備援 1：已選用更新來源清單版本 8 · 最新：來源資料夾無法使用 · 可用：版本 0.10.6 驗證成功\n請檢查列出的來源後按「執行自我測試」。",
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
            SelfTestResult = await VersionSelfTestCases.FailureAsync(UpdateSourceRegistryLoadIssue.NotConfigured),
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
        "sign-in to the configured HTTPS source is required to read the update source list")]
    [InlineData(
        UpdateSourceRegistryLoadIssue.AuthenticationRequired,
        "Traditional Chinese",
        "需要登入設定的 HTTPS 來源才能讀取更新來源清單")]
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
            SelfTestResult = await VersionSelfTestCases.FailureAsync(issue),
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
