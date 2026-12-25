using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using Nvt.Core.Launcher.Activation;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Characterizes source-operation completion under the existing window publication lease.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class VersionSourceBusyCompletionTests
{
    /// <summary>Success and failure both clear source checking before version busy without replacing the outcome.</summary>
    [Theory]
    [InlineData("Refresh", false)]
    [InlineData("Confirm", false)]
    [InlineData("Check", false)]
    [InlineData("Refresh", true)]
    [InlineData("Confirm", true)]
    [InlineData("Check", true)]
    public async Task PublishableCompletionClearsFlagsInOrderAndPreservesOutcome(string action, bool fail)
    {
        var experience = new HeldSourceExperience();
        SettingsViewModel settings = CreateSettings(experience);
        Task operation = ExecuteAsync(settings, action);
        Assert.True(settings.IsSourceChecking);
        Assert.True(settings.IsVersionBusy);
        List<(string? Property, bool Checking, bool Busy)> changes = Observe(settings);

        VersionManagementSnapshot result = SourceResult(action, fail);
        experience.Result.SetResult(result);
        await operation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(result.State!.UpdateSource, settings.UpdateSourcePath);
        Assert.Equal(fail
            ? $"You do not have permission to read the update source.\nSource: {result.State.UpdateSource}.\nGet read access, then select Check now."
            : "Connected", settings.SourceStatusText);

        Assert.Equal(
            [(nameof(SettingsViewModel.IsSourceChecking), false, true),
             (nameof(SettingsViewModel.IsVersionBusy), false, false)],
            changes.Where(change => change.Property is
                nameof(SettingsViewModel.IsSourceChecking) or nameof(SettingsViewModel.IsVersionBusy)));
        Assert.False(settings.IsSourceChecking);
        Assert.False(settings.IsVersionBusy);
        Assert.Equal(action != "Confirm", settings.IsUpdateSourceEditing);
        Assert.Equal(action == "Confirm" ? result.State.UpdateSource : "candidate-source",
            settings.UpdateSourceDraft);
        Assert.All(experience.Tokens, token => Assert.Equal(CancellationToken.None, token));
        Assert.True(settings.WhenOperationsIdleAsync().IsCompletedSuccessfully);
    }

    /// <summary>Revocation drops the late result and busy notifications while a confirmed source still commits.</summary>
    [Theory]
    [InlineData("Refresh", false)]
    [InlineData("Confirm", false)]
    [InlineData("Check", false)]
    [InlineData("Refresh", true)]
    [InlineData("Confirm", true)]
    [InlineData("Check", true)]
    public async Task RevokedCompletionReturnsWithoutPublicationOrCancellingCommit(string action, bool fail)
    {
        (HeldSourceExperience experience, SettingsViewModel settings, WindowPublicationLease lease, Task operation) =
            StartSourceOperationWithLease(action);
        Assert.Null(experience.CommittedSource);
        List<(string? Property, bool Checking, bool Busy)> changes = Observe(settings);

        lease.Revoke();
        experience.Result.SetResult(SourceResult(action, fail));
        await operation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Empty(changes);
        Assert.True(settings.IsSourceChecking);
        Assert.True(settings.IsVersionBusy);
        Assert.Equal("saved-source", settings.UpdateSourcePath);
        Assert.Equal("candidate-source", settings.UpdateSourceDraft);
        Assert.Equal("The update source could not be reached.\nSource: saved-source.\nCheck the connection, then select Check now.", settings.SourceStatusText);
        Assert.Equal(action == "Confirm" ? "candidate-source" : null, experience.CommittedSource);
        Assert.All(experience.Tokens, token => Assert.Equal(CancellationToken.None, token));
        Assert.True(settings.WhenOperationsIdleAsync().IsCompletedSuccessfully);
    }

    /// <summary>Permission denial and busy completion wait for resumed publication.</summary>
    [Theory]
    [InlineData("Refresh")]
    [InlineData("Confirm")]
    [InlineData("Check")]
    public async Task SourceDenialPublishesOnlyAfterResume(string action)
    {
        (HeldSourceExperience experience, SettingsViewModel settings, WindowPublicationLease lease, Task operation) =
            StartSourceOperationWithLease(action);
        List<(string? Property, bool Checking, bool Busy)> changes = Observe(settings);

        lease.Suspend();
        experience.Result.SetResult(SourceResult(action, fail: true));
        Assert.False(operation.IsCompleted);
        Assert.Empty(changes);
        Assert.True(settings.IsSourceChecking);
        Assert.True(settings.IsVersionBusy);
        Assert.Equal("The update source could not be reached.\nSource: saved-source.\nCheck the connection, then select Check now.", settings.SourceStatusText);

        lease.Resume();
        await operation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(settings.IsSourceChecking);
        Assert.False(settings.IsVersionBusy);
        Assert.Equal(action == "Confirm" ? "candidate-source" : "saved-source", settings.UpdateSourcePath);
        Assert.Equal("candidate-source", settings.UpdateSourceDraft);
        Assert.Equal($"You do not have permission to read the update source.\nSource: {settings.UpdateSourcePath}.\nGet read access, then select Check now.", settings.SourceStatusText);
        Assert.Equal(action == "Confirm" ? "candidate-source" : null, experience.CommittedSource);
        Assert.True(settings.WhenOperationsIdleAsync().IsCompletedSuccessfully);
    }

    /// <summary>A fault while suspended or revoked remains the same fault and publishes no completion state.</summary>
    [Theory]
    [InlineData("Refresh", false)]
    [InlineData("Confirm", false)]
    [InlineData("Check", false)]
    [InlineData("Refresh", true)]
    [InlineData("Confirm", true)]
    [InlineData("Check", true)]
    public async Task ClosedPublicationPreservesFailureWithoutClearingFlags(string action, bool revoke)
    {
        (HeldSourceExperience experience, SettingsViewModel settings, WindowPublicationLease lease, Task operation) =
            StartSourceOperationWithLease(action);
        List<(string? Property, bool Checking, bool Busy)> changes = Observe(settings);
        if (revoke)
        {
            lease.Revoke();
        }
        else
        {
            lease.Suspend();
        }

        var failure = new InvalidOperationException("Injected source failure.");
        experience.Result.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => operation));

        Assert.Empty(changes);
        Assert.True(settings.IsSourceChecking);
        Assert.True(settings.IsVersionBusy);
        Assert.Equal("saved-source", settings.UpdateSourcePath);
        Assert.Equal("candidate-source", settings.UpdateSourceDraft);
        Assert.Equal("The update source could not be reached.\nSource: saved-source.\nCheck the connection, then select Check now.", settings.SourceStatusText);
        Assert.Null(experience.CommittedSource);
        Assert.True(settings.WhenOperationsIdleAsync().IsCompletedSuccessfully);
    }

    /// <summary>An unresolved recovery read returns before checking but still completes the visible busy state.</summary>
    [Theory]
    [InlineData("Refresh")]
    [InlineData("Check")]
    public async Task UnknownRecoveryEarlyReturnClearsFlagsWithoutCheckingSource(string action)
    {
        var experience = new HeldSourceExperience
        {
            Initial = Snapshot("saved-source", VersionSourceStatus.Offline) with
            {
                StateIssue = VersionManagerStateLoadIssue.Unavailable,
            },
        };
        SettingsViewModel settings = CreateSettings(experience);
        settings.MarkPendingRecoveryUnknown();

        await ExecuteAsync(settings, action).WaitAsync(TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken);

        Assert.False(settings.IsSourceChecking);
        Assert.False(settings.IsVersionBusy);
        Assert.Equal(0, experience.Checks);
        Assert.Equal(PendingActivationRecoveryStatus.Unknown, settings.PendingRecoveryStatus);
        Assert.Equal("saved-source", settings.UpdateSourcePath);
        Assert.Equal("candidate-source", settings.UpdateSourceDraft);
        Assert.Equal("Recovery required", settings.CurrentStatusLabel);
        Assert.True(settings.WhenOperationsIdleAsync().IsCompletedSuccessfully);
    }

    private static (HeldSourceExperience, SettingsViewModel, WindowPublicationLease, Task) StartSourceOperationWithLease(string action)
    {
        HeldSourceExperience experience = new HeldSourceExperience();
        SettingsViewModel settings = CreateSettings(experience);
        WindowPublicationLease lease = new WindowPublicationLease();
        settings.WindowPublication = lease;
        Task operation = ExecuteAsync(settings, action);
        Assert.True(settings.IsSourceChecking);
        Assert.True(settings.IsVersionBusy);
        return (experience, settings, lease, operation);
    }

    private static SettingsViewModel CreateSettings(HeldSourceExperience experience)
    {
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("1.2.7", experience), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(experience.Initial);
        settings.BeginEditUpdateSourceCommand.Execute(null);
        settings.UpdateSourceDraft = "candidate-source";
        return settings;
    }

    private static Task ExecuteAsync(SettingsViewModel settings, string action)
    {
        return action switch
        {
            "Refresh" => settings.RefreshVersionAsync(isAutomatic: false),
            "Confirm" => settings.ConfirmUpdateSourceCommand.ExecuteAsync(null),
            "Check" => settings.CheckNowCommand.ExecuteAsync(null),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private static List<(string? Property, bool Checking, bool Busy)> Observe(SettingsViewModel settings)
    {
        List<(string? Property, bool Checking, bool Busy)> changes = [];
        settings.PropertyChanged += (_, args) =>
            changes.Add((args.PropertyName, settings.IsSourceChecking, settings.IsVersionBusy));
        return changes;
    }

    private static VersionManagementSnapshot SourceResult(string action, bool fail)
    {
        if (!fail) { return Snapshot("returned-source", VersionSourceStatus.Connected); }
        // Confirm saves the source before checking its catalog.
        string source = action == "Confirm" ? "candidate-source" : "saved-source";
        return Snapshot(source, VersionSourceStatus.PermissionDenied) with
        {
            CatalogIssue = UpdateCatalogLoadIssue.PermissionDenied,
        };
    }

    private static VersionManagementSnapshot Snapshot(string source, VersionSourceStatus status)
    {
        return new(
            VersionManagerState.Create(source, null, null, [], null, null, retentionReviewDue: false),
            ManagedVersionInventory.Create([]), null, null, status, null, 0, false,
            VersionManagerStateLoadIssue.None);
    }

    /// <summary>A failed refresh from opening the Version section is reported and releases the busy state.</summary>
    [Fact]
    public void FailedVersionSectionRefreshIsReported()
    {
        HeldSourceExperience experience = new();
        experience.Result.SetException(new IOException("registry broke"));
        SettingsViewModel settings = CreateSettings(experience);
        List<string> reported = [];
        settings.ReportUiFailure = (_, failure) => reported.Add(failure.Message);

        settings.SelectSectionCommand.Execute(SettingsSection.Version);

        Assert.Equal(["registry broke"], reported);
        Assert.False(settings.IsVersionBusy);
    }

    private sealed class HeldSourceExperience : IVersionManagementExperience
    {
        internal VersionManagementSnapshot Initial { get; init; } = Snapshot("saved-source", VersionSourceStatus.Offline);
        internal TaskCompletionSource<VersionManagementSnapshot> Result { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal List<CancellationToken> Tokens { get; } = [];
        internal int Checks { get; private set; }
        internal string? CommittedSource { get; private set; }

        public ValueTask<VersionManagementSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false)
        {
            Tokens.Add(cancellationToken);
            return ValueTask.FromResult(Initial);
        }

        public ValueTask<VersionManagementSnapshot> CheckAsync(bool isAutomatic, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            Checks++;
            return new(Result.Task);
        }

        public async ValueTask<VersionManagementSnapshot> CommitUpdateSourceAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            VersionManagementSnapshot result = await Result.Task;
            CommittedSource = sourceRoot;
            return result;
        }

        public ValueTask<VersionManagementSnapshot> InitializeAfterManagedReadyAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> ResumeRegistryAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionEnvironmentSelfTestResult> RunEnvironmentSelfTestAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionInstallOperationResult> InstallAsync(ManagedAppVersion version, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionDeleteOperationResult> DeleteAsync(ManagedAppVersion version, bool rollbackLossConfirmed,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> AcknowledgeRetentionReviewAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagerState> PrepareActivationAsync(ManagedAppVersion version, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> CancelPendingActivationAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
