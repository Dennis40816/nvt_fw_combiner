using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using ManagedApplicationStartupResult = Nvt.Core.Launcher.Coordination.ManagedApplicationStartupResult;
using ManagedApplicationStartupCoordinator = Nvt.Core.Launcher.Coordination.ManagedApplicationStartupCoordinator;
using NvtFwCombiner.TestSupport;
using VersionManagerState = Nvt.Core.Launcher.Activation.VersionManagerState;
using VersionManagerStateLoadIssue = Nvt.Core.Launcher.Activation.VersionManagerStateLoadIssue;
using VersionManagerStateLoadResult = Nvt.Core.Launcher.Activation.VersionManagerStateLoadResult;
using ApplicationReadySignalOutcome = Nvt.Core.Launcher.Coordination.ApplicationReadySignalOutcome;
using IApplicationReadySignal = Nvt.Core.Launcher.Coordination.IApplicationReadySignal;
using IVersionManagerStateStore = Nvt.Core.Launcher.Persistence.IVersionManagerStateStore;
using VersionManagerWriteLeaseIssue = Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseIssue;
using VersionManagerWriteLeaseResult = Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult;
using IManagedVersionRepository = Nvt.Core.Launcher.Activation.IManagedVersionRepository;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedPackageVerificationResult = Nvt.Core.Launcher.Contracts.ManagedPackageVerificationResult;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using ManagedVersionDeleteIssue = Nvt.Core.Launcher.Activation.ManagedVersionDeleteIssue;
using ManagedVersionInstallResult = Nvt.Core.Launcher.Contracts.ManagedVersionInstallResult;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using ManagedVersionInventoryReadIssue = Nvt.Core.Launcher.Activation.ManagedVersionInventoryReadIssue;
using ManagedVersionInventoryReadResult = Nvt.Core.Launcher.Activation.ManagedVersionInventoryReadResult;
using UpdateCatalogLoadResult = Nvt.Core.Launcher.Integration.UpdateCatalogLoadResult;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Guards managed-child startup qualification and state reload behavior.</summary>
public sealed class ManagedApplicationStartupCoordinatorTests
{
    /// <summary>Only an accepted exact inherited READY write selects the bounded startup lease wait.</summary>
    [Theory]
    [InlineData(ApplicationReadySignalOutcome.NotInherited)]
    [InlineData(ApplicationReadySignalOutcome.InvalidInheritedContext)]
    [InlineData(ApplicationReadySignalOutcome.WriteFailed)]
    [InlineData(ApplicationReadySignalOutcome.Reported)]
    public async Task OnlyReportedReadyUsesBoundedManagedStartupInitialization(
        ApplicationReadySignalOutcome outcome)
    {
        ManagedAppVersion version = ManagedAppVersion.Parse("0.10.6");
        var signal = new FixedReadySignal(outcome);
        var experience = new RecordingExperience(Snapshot("durable"));
        var coordinator = new ManagedApplicationStartupCoordinator(version, signal, experience);

        ManagedApplicationStartupResult result = await coordinator.CompleteStartupAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(version, signal.ReportedVersion);
        Assert.Equal(outcome, result.ReadySignalOutcome);
        Assert.Equal("durable", result.Snapshot.State!.UpdateSource);
        Assert.Equal(0, experience.ReadOnlyInitializations);
        if (outcome == ApplicationReadySignalOutcome.Reported)
        {
            Assert.Equal(0, experience.ImmediateInitializations);
            Assert.True(experience.ManagedReadyInitialization);
        }
        else
        {
            Assert.Equal(1, experience.ImmediateInitializations);
            Assert.False(experience.ManagedReadyInitialization);
        }
    }

    /// <summary>Capture reports READY for every outcome, then reads without selecting either writer initialization.</summary>
    [Theory]
    [InlineData(ApplicationReadySignalOutcome.NotInherited)]
    [InlineData(ApplicationReadySignalOutcome.InvalidInheritedContext)]
    [InlineData(ApplicationReadySignalOutcome.WriteFailed)]
    [InlineData(ApplicationReadySignalOutcome.Reported)]
    public async Task ReadOnlyStartupPreservesReadySignalWithoutWriterInitialization(ApplicationReadySignalOutcome outcome)
    {
        ManagedAppVersion version = ManagedAppVersion.Parse("0.10.6");
        VersionManagementSnapshot snapshot = Snapshot("durable");
        var signal = new FixedReadySignal(outcome);
        var experience = new RecordingExperience(snapshot);
        var coordinator = new ManagedApplicationStartupCoordinator(version, signal, experience);

        ManagedApplicationStartupResult result = await coordinator.CompleteStartupAsync(
            TestContext.Current.CancellationToken, isReadOnly: true);

        Assert.Equal(version, signal.ReportedVersion);
        Assert.Equal(1, signal.ReportCount);
        Assert.Equal(new ManagedApplicationStartupResult(outcome, snapshot), result);
        Assert.Equal(1, experience.ReadOnlyInitializations);
        Assert.Equal(0, experience.ImmediateInitializations);
        Assert.False(experience.ManagedReadyInitialization);
    }

    /// <summary>The managed READY path waits on the existing lease owner and reloads state committed before release.</summary>
    [Fact]
    public async Task ManagedReadyInitializationWaitsThenReloadsDurableState()
    {
        var store = new DelayedLeaseStateStore(State("before-ready"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.6"),
            "managed",
            store,
            new EmptyCatalogSource(),
            new EmptyRepository());
        VersionManagementSnapshot initial = await experience.InitializeAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("before-ready", initial.State!.UpdateSource);
        IDisposable launcherLease = store.HoldExternalWriter();
        store.ReplaceDurableState(State("launcher-committed"));

        Task<VersionManagementSnapshot> waiting = experience.InitializeAfterManagedReadyAsync(
            TestContext.Current.CancellationToken).AsTask();
        await store.WaitObserved.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(waiting.IsCompleted);
        Assert.Equal(Timeout.InfiniteTimeSpan, store.LastWaitTimeout);
        launcherLease.Dispose();
        VersionManagementSnapshot reloaded = await waiting;

        Assert.Equal("launcher-committed", reloaded.State!.UpdateSource);
    }

    /// <summary>Ordinary initialization never waits behind a managed writer.</summary>
    [Fact]
    public async Task OrdinaryInitializationKeepsZeroWaitContentionBehavior()
    {
        var store = new DelayedLeaseStateStore(State("durable"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.6"),
            "managed",
            store,
            new EmptyCatalogSource(),
            new EmptyRepository());
        using IDisposable launcherLease = store.HoldExternalWriter();

        VersionManagementSnapshot result = await experience.InitializeAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.Zero, store.LastWaitTimeout);
        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, result.StateIssue);
    }

    /// <summary>Managed startup publishes an unavailable inventory snapshot instead of throwing.</summary>
    [Fact]
    public async Task ManagedStartupReturnsTypedInventoryUnavailableSnapshot()
    {
        ManagedAppVersion version = ManagedAppVersion.Parse("0.10.6");
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            version,
            "managed",
            new DelayedLeaseStateStore(State("durable")),
            new EmptyCatalogSource(),
            new EmptyRepository(inventoryUnavailable: true));
        var coordinator = new ManagedApplicationStartupCoordinator(
            version,
            new FixedReadySignal(ApplicationReadySignalOutcome.Reported),
            experience);

        ManagedApplicationStartupResult result = await coordinator.CompleteStartupAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(ApplicationReadySignalOutcome.Reported, result.ReadySignalOutcome);
        Assert.Equal(VersionManagerStateLoadIssue.None, result.Snapshot.StateIssue);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, result.Snapshot.InventoryIssue);
        Assert.Empty(result.Snapshot.Inventory.Versions);
        Assert.Equal("durable", result.Snapshot.State!.UpdateSource);
    }

    private static VersionManagementSnapshot Snapshot(string updateSource)
    {
        return new(
            State(updateSource),
            ManagedVersionInventory.Create([]),
            Catalog: null,
            VerifiedCandidate: null,
            VersionSourceStatus.Offline,
            CatalogIssue: null,
            Generation: 0,
            ShouldPromptForUpdate: false,
            VersionManagerStateLoadIssue.None);
    }

    private static VersionManagerState State(string updateSource)
    {
        return VersionManagerState.Create(
            updateSource,
            activeVersion: null,
            lastKnownGoodVersion: null,
            admissions: [],
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue: false,
            managedRootIdentity: "managed");
    }

    private sealed class FixedReadySignal(ApplicationReadySignalOutcome outcome)
        : IApplicationReadySignal
    {
        internal ManagedAppVersion? ReportedVersion { get; private set; }
        internal int ReportCount { get; private set; }

        public ValueTask<ApplicationReadySignalOutcome> ReportReadyAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportedVersion = version;
            ReportCount++;
            return ValueTask.FromResult(outcome);
        }
    }

    private sealed class RecordingExperience(VersionManagementSnapshot snapshot)
        : IVersionManagementExperience
    {
        internal int ImmediateInitializations { get; private set; }
        internal int ReadOnlyInitializations { get; private set; }

        internal bool ManagedReadyInitialization { get; private set; }

        public ValueTask<VersionManagementSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (isReadOnly) { ReadOnlyInitializations++; }
            else { ImmediateInitializations++; }
            return ValueTask.FromResult(snapshot);
        }

        public ValueTask<VersionManagementSnapshot> InitializeAfterManagedReadyAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ManagedReadyInitialization = true;
            return ValueTask.FromResult(snapshot);
        }

        public ValueTask<VersionManagementSnapshot> CheckAsync(
            bool isAutomatic,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> CommitUpdateSourceAsync(
            string sourceRoot,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> ResumeRegistryAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionEnvironmentSelfTestResult> RunEnvironmentSelfTestAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionInstallOperationResult> InstallAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionDeleteOperationResult> DeleteAsync(
            ManagedAppVersion version,
            bool rollbackLossConfirmed,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> AcknowledgeRetentionReviewAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagerState> PrepareActivationAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagementSnapshot> CancelPendingActivationAsync(
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class DelayedLeaseStateStore(VersionManagerState state) : IVersionManagerStateStore
    {
        private int _writerOwned;
        private VersionManagerState _state = state;

        internal TimeSpan? LastWaitTimeout { get; private set; }

        internal Task WaitObserved { get; private set; } = Task.CompletedTask;

        internal IDisposable HoldExternalWriter()
        {
            Assert.Equal(0, Interlocked.Exchange(ref _writerOwned, 1));
            var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            WaitObserved = observed.Task;
            _waitObserved = observed;
            return new ReleaseExternalWriter(this);
        }

        private TaskCompletionSource? _waitObserved;

        internal void ReplaceDurableState(VersionManagerState replacement)
        {
            _state = replacement;
        }

        public async ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout,
            CancellationToken cancellationToken)
        {
            LastWaitTimeout = waitTimeout;
            if (Interlocked.CompareExchange(ref _writerOwned, 1, 0) == 0)
            {
                return Acquired();
            }
            _ = _waitObserved?.TrySetResult();
            if (waitTimeout == TimeSpan.Zero)
            {
                return VersionManagerWriteLeaseTestSupport.Busy();
            }
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(waitTimeout);
            try
            {
                while (Interlocked.CompareExchange(ref _writerOwned, 1, 0) != 0)
                {
                    await Task.Delay(5, deadline.Token);
                }
                return Acquired();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return VersionManagerWriteLeaseTestSupport.Busy();
            }
        }

        public ValueTask<VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new VersionManagerStateLoadResult(
                _state,
                VersionManagerStateLoadIssue.None));
        }

        public ValueTask SaveAsync(VersionManagerState stateToSave, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _state = stateToSave;
            return ValueTask.CompletedTask;
        }

        private VersionManagerWriteLeaseResult Acquired()
        {
#pragma warning disable CA2000 // Ownership transfers to VersionManagerWriteLeaseResult.
            return new VersionManagerWriteLeaseResult(
                VersionManagerWriteLeaseIssue.None,
                new ReleaseOwnedWriter(this));
#pragma warning restore CA2000
        }

        private sealed class ReleaseExternalWriter(DelayedLeaseStateStore owner) : IDisposable
        {
            public void Dispose()
            {
                _ = Interlocked.Exchange(ref owner._writerOwned, 0);
            }
        }

        private sealed class ReleaseOwnedWriter(DelayedLeaseStateStore owner) : IDisposable
        {
            public void Dispose()
            {
                _ = Interlocked.Exchange(ref owner._writerOwned, 0);
            }
        }
    }

    private sealed class EmptyCatalogSource : IRootCatalogSourceTestDouble
    {
        public ValueTask<UpdateCatalogLoadResult> LoadAsync(
            string sourceRoot,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class EmptyRepository(bool inventoryUnavailable = false) : IManagedVersionRepository
    {
        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<ManagedVersionInstallResult> InstallAsync(
            string managedRoot,
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
            string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions,
            ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion,
            ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(inventoryUnavailable
                ? ManagedVersionInventoryReadResult.Unavailable()
                : ManagedVersionInventoryReadResult.Success(ManagedVersionInventory.Create([])));
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
            string managedRoot,
            ManagedVersionAdmission admission,
            ManagedAppVersion? activeVersion,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
