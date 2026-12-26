using CoreTransport = Nvt.Core.Launcher.Transport;
using CoreContracts = Nvt.Core.Launcher.Contracts;
using System.IO.Pipes;
using System.Diagnostics;
using System.Security.Cryptography;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using ManagedImmutableBootstrapIdentity = Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity;
using IImmutableBootstrapLaunch = Nvt.Core.Launcher.Transport.IImmutableBootstrapLaunch;
using ImmutableBootstrapStartIssue = Nvt.Core.Launcher.Transport.ImmutableBootstrapStartIssue;
using ImmutableBootstrapStartResult = Nvt.Core.Launcher.Transport.ImmutableBootstrapStartResult;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;
using static NvtFwCombiner.Infrastructure.Tests.VersionManagement.ReadyProbeProcessWaits;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class AnonymousPipeManagedApplicationProcessTests
{
    private static ManagedImmutableBootstrapIdentity CreateBootstrapIdentity(string managedRoot)
    {
        string executable = Path.Combine(managedRoot, "NvtFwCombiner.Bootstrap.exe");
        byte[] bytes = File.ReadAllBytes(executable);
        return ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    /// <summary>Launcher handoff honors caller cancellation before touching the process boundary.</summary>
    [Fact]
    public async Task StableLauncherHandoffHonorsCancellation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json")).TryStartLauncherAsync(cancellation.Token));
    }

    /// <summary>Constructor authority is never derived from a caller-relative root or state path.</summary>
    [Fact]
    public void StableLauncherHandoffRejectsRelativeAuthorityPaths()
    {
        _ = Assert.Throws<ArgumentException>(() => new StableLauncherHandoff("relative-root"));
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = Assert.Throws<ArgumentException>(() =>
            new StableLauncherHandoff(workspace.Root, "relative-state.json"));
    }

    /// <summary>The typed Setup seam accepts its exact admitted root while legacy restart stays pinned.</summary>
    [Fact]
    public async Task ImmutableBootstrapHandoffAcceptsAdmittedCustomRootAndLegacyStaysPinned()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string boundRoot = workspace.PathFor("bound");
        string otherRoot = workspace.PathFor("other");
        _ = Directory.CreateDirectory(boundRoot);
        _ = Directory.CreateDirectory(otherRoot);
        string probe = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe-single-file",
            "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(boundRoot, "NvtFwCombiner.Bootstrap.exe"));
        File.Copy(probe, Path.Combine(otherRoot, "NvtFwCombiner.Bootstrap.exe"));
        CoreContracts.ManagedImmutableBootstrapIdentity identity = CreateBootstrapIdentity(otherRoot);
        string? startedPath = null;
        using LauncherProcessObserver launched = new();
        CoreTransport.StableLauncherHandoff handoff = new(
            CoreExperienceTranslation.Product, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, 128,
            InheritedManagedProcessLifetime.JobNamePrefix,
            boundRoot,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget,
            CoreTransport.ManagedProcessTermination.Instance,
            beforeProcessStart: path => startedPath = path,
            expectedIdentity: identity,
            hasExited: launched.ObserveExited,
            getExitCode: _ => 24);

        CoreTransport.ImmutableBootstrapStartResult result = await handoff.StartAsync(
            otherRoot,
            identity,
            TestContext.Current.CancellationToken);
        Assert.True(result.IsStarted);
        using (CoreTransport.IImmutableBootstrapLaunch launch = Assert.IsType<CoreTransport.IImmutableBootstrapLaunch>(
                   result.Launch,
                   exactMatch: false))
        {
            CoreTransport.ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
                CoreStartupBudget,
                TestContext.Current.CancellationToken);
            Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, admission.Outcome);
            Assert.Equal(CoreTransport.ImmutableBootstrapExitIssue.StateUnavailable, admission.ExitIssue);
            Assert.Equal(
                CoreTransport.ImmutableBootstrapExitCodeCodec.EncodeFailure(CoreTransport.ImmutableBootstrapExitIssue.StateUnavailable),
                admission.ExitCode);
        }
        Assert.Equal(
            Path.Combine(otherRoot, "NvtFwCombiner.Bootstrap.exe"),
            startedPath);

        startedPath = null;
        CoreTransport.StableLauncherStartResult legacyStarted = await handoff.TryStartLauncherAsync(
            TestContext.Current.CancellationToken);
        await launched.WaitForExitAsync();

        Assert.Equal(CoreTransport.StableLauncherStartOutcome.ExitedImmediately, legacyStarted.Outcome);
        _ = Assert.NotNull(legacyStarted.ExitCode);
        Assert.Equal(
            Path.Combine(boundRoot, "NvtFwCombiner.Bootstrap.exe"),
            startedPath);
    }

    /// <summary>A pre-cancelled owned handoff consumes its launch lease exactly once.</summary>
    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The owned lease transfers to the handoff, whose exact disposal is asserted.")]
    public async Task StableLauncherHandoffPreCancellationDisposesOwnedLeaseExactlyOnce()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string executable = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        ManagedImmutableBootstrapIdentity identity = ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            1,
            new string('a', 64));
        CountingExecutableLaunchLease lease = new(executable, workspace.Root);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json")).StartAsync(
                workspace.Root,
                identity,
                lease,
                cancellation.Token));

        Assert.Equal(1, lease.DisposeCount);
    }

    /// <summary>An invalid owned handoff root consumes its launch lease exactly once.</summary>
    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The owned lease transfers to the handoff, whose exact disposal is asserted.")]
    public async Task StableLauncherHandoffInvalidRootDisposesOwnedLeaseExactlyOnce()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string executable = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        ManagedImmutableBootstrapIdentity identity = ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            1,
            new string('a', 64));
        CountingExecutableLaunchLease lease = new(executable, workspace.Root);

        ImmutableBootstrapStartResult result = await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json"))
            .StartAsync(
                "relative-root",
                identity,
                lease,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapStartIssue.Damaged, result.Issue);
        Assert.Equal(1, lease.DisposeCount);
    }

    /// <summary>A concurrent Root Bootstrap invocation is reported as typed contention.</summary>
    [Fact]
    public async Task StableLauncherHandoffReportsConcurrentBootstrapAsBusy()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(source, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        ManagedImmutableBootstrapIdentity exact = ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        StableLauncherHandoff handoff = new(
            workspace.Root,
            Path.Combine(workspace.Root, "state", "version-manager.v1.json"));

        ImmutableBootstrapStartResult first = await handoff.StartAsync(
            workspace.Root,
            exact,
            TestContext.Current.CancellationToken);
        using IImmutableBootstrapLaunch launch = Assert.IsType<IImmutableBootstrapLaunch>(
            first.Launch,
            exactMatch: false);
        ImmutableBootstrapStartResult second = await handoff.StartAsync(
            workspace.Root,
            exact,
            TestContext.Current.CancellationToken);

        Assert.True(first.IsStarted);
        Assert.Equal(ImmutableBootstrapStartIssue.Busy, second.Issue);

        _ = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Every Root Bootstrap exit before ADMITTED keeps its stable entry classification.</summary>
    [Theory]
    [InlineData(2, CoreTransport.ImmutableBootstrapAdmissionOutcome.Busy, CoreTransport.ImmutableBootstrapExitIssue.Busy)]
    [InlineData(10, CoreTransport.ImmutableBootstrapAdmissionOutcome.RecoveryRequired, CoreTransport.ImmutableBootstrapExitIssue.InvalidState)]
    [InlineData(11, CoreTransport.ImmutableBootstrapAdmissionOutcome.RecoveryRequired, CoreTransport.ImmutableBootstrapExitIssue.ManagedRootMismatch)]
    [InlineData(12, CoreTransport.ImmutableBootstrapAdmissionOutcome.RecoveryRequired, CoreTransport.ImmutableBootstrapExitIssue.MutationPending)]
    [InlineData(13, CoreTransport.ImmutableBootstrapAdmissionOutcome.RecoveryRequired, CoreTransport.ImmutableBootstrapExitIssue.DamagedLauncher)]
    [InlineData(14, CoreTransport.ImmutableBootstrapAdmissionOutcome.RecoveryRequired, CoreTransport.ImmutableBootstrapExitIssue.ProtocolMismatch)]
    [InlineData(15, CoreTransport.ImmutableBootstrapAdmissionOutcome.LaunchFailed, CoreTransport.ImmutableBootstrapExitIssue.StartFailed)]
    [InlineData(16, CoreTransport.ImmutableBootstrapAdmissionOutcome.LaunchFailed, CoreTransport.ImmutableBootstrapExitIssue.RollbackUnavailable)]
    [InlineData(17, CoreTransport.ImmutableBootstrapAdmissionOutcome.LaunchFailed, CoreTransport.ImmutableBootstrapExitIssue.StateChanged)]
    [InlineData(18, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.StateUnavailable)]
    [InlineData(19, CoreTransport.ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, CoreTransport.ImmutableBootstrapExitIssue.TerminationUnconfirmed)]
    [InlineData(20, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.InvalidArguments)]
    [InlineData(21, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.InvariantViolation)]
    [InlineData(22, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.InvalidInheritedContext)]
    [InlineData(23, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.StartNotAuthorized)]
    [InlineData(99, CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, CoreTransport.ImmutableBootstrapExitIssue.UndefinedFailure)]
    public void BootstrapExitBeforeAdmissionMapsExactly(
        int exitCode,
        CoreTransport.ImmutableBootstrapAdmissionOutcome expected,
        CoreTransport.ImmutableBootstrapExitIssue expectedIssue)
    {
        CoreTransport.ImmutableBootstrapAdmissionResult result = CoreTransport.ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(exitCode);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(expectedIssue, result.ExitIssue);
        Assert.True(result.HasValidShape);
        Assert.Equal(expectedIssue, CoreTransport.ImmutableBootstrapExitCodeCodec.DecodeFailure(exitCode));
        Assert.Equal(exitCode, CoreTransport.ImmutableBootstrapExitCodeCodec.EncodeFailure(expectedIssue));
    }

    /// <summary>Completion-success codes before ADMITTED are malformed admission receipts.</summary>
    [Theory]
    [InlineData(CoreTransport.ImmutableBootstrapExitCodeCodec.Ready)]
    [InlineData(CoreTransport.ImmutableBootstrapExitCodeCodec.RolledBack)]
    public void BootstrapSuccessExitBeforeAdmissionFailsReceiptValidation(int exitCode)
    {
        CoreTransport.ImmutableBootstrapAdmissionResult result = CoreTransport.ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(exitCode);

        Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(CoreTransport.ImmutableBootstrapExitIssue.Unknown, result.ExitIssue);
        Assert.False(result.HasValidShape);
    }

    /// <summary>An unrecognized Bootstrap failure remains explicit and round-trippable only as unknown.</summary>
    [Fact]
    public void BootstrapExitCodecRejectsUnknownEncodingAndPreservesUnknownDecoding()
    {
        const int unknownExitCode = 42;

        CoreTransport.ImmutableBootstrapAdmissionResult result = CoreTransport.ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(unknownExitCode);

        Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.Equal(unknownExitCode, result.ExitCode);
        Assert.Equal(CoreTransport.ImmutableBootstrapExitIssue.Unknown, result.ExitIssue);
        Assert.True(result.HasValidShape);
        Assert.Equal(
            CoreTransport.ImmutableBootstrapExitIssue.Unknown,
            CoreTransport.ImmutableBootstrapExitCodeCodec.DecodeFailure(unknownExitCode));
        _ = Assert.Throws<ArgumentOutOfRangeException>(
            () => CoreTransport.ImmutableBootstrapExitCodeCodec.EncodeFailure(CoreTransport.ImmutableBootstrapExitIssue.Unknown));
    }

    /// <summary>Admission and completion receipts reject conflicting wire facts.</summary>
    [Fact]
    public void BootstrapReceiptsValidateOutcomeExitCodeAndIssueAsOneShape()
    {
        Assert.True(new CoreTransport.ImmutableBootstrapAdmissionResult(
            CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable).HasValidShape);
        Assert.True(new CoreTransport.ImmutableBootstrapCompletionResult(
            CoreTransport.ImmutableBootstrapCompletionOutcome.Unavailable).HasValidShape);
        Assert.True(new CoreTransport.ImmutableBootstrapAdmissionResult(
            CoreTransport.ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed,
            ExitIssue: CoreTransport.ImmutableBootstrapExitIssue.TerminationUnconfirmed).HasValidShape);
        Assert.True(new CoreTransport.ImmutableBootstrapCompletionResult(
            CoreTransport.ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed,
            ExitIssue: CoreTransport.ImmutableBootstrapExitIssue.TerminationUnconfirmed).HasValidShape);
        Assert.False(new CoreTransport.ImmutableBootstrapAdmissionResult(
            CoreTransport.ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed).HasValidShape);
        Assert.False(new CoreTransport.ImmutableBootstrapCompletionResult(
            CoreTransport.ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed).HasValidShape);
        Assert.False(new CoreTransport.ImmutableBootstrapAdmissionResult(
            CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
            22,
            CoreTransport.ImmutableBootstrapExitIssue.None).HasValidShape);
        Assert.False(new CoreTransport.ImmutableBootstrapAdmissionResult(
            CoreTransport.ImmutableBootstrapAdmissionOutcome.Admitted,
            22,
            CoreTransport.ImmutableBootstrapExitIssue.InvalidInheritedContext).HasValidShape);
        Assert.False(new CoreTransport.ImmutableBootstrapCompletionResult(
            CoreTransport.ImmutableBootstrapCompletionOutcome.Ready,
            22,
            CoreTransport.ImmutableBootstrapExitIssue.InvalidInheritedContext).HasValidShape);
    }

    /// <summary>Admission cancellation kills and confirms the already-started Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesStartedProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        using StreamWriter keepAlive = process.StandardInput;
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using AnonymousPipeServerStream pipe = new(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using AnonymousPipeClientStream client = new(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using CoreTransport.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        using CancellationTokenSource cancellation = new();

        Task<CoreTransport.ImmutableBootstrapAdmissionResult> waiting = launch.WaitForAdmissionAsync(
            CoreStartupBudget, cancellation.Token).AsTask();
        cancellation.Cancel();

        Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, (await waiting).Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>A token cancelled before the wait still aborts and confirms the started tree.</summary>
    [Fact]
    public async Task BootstrapAdmissionPreCancellationStillTerminatesStartedProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        using StreamWriter keepAlive = process.StandardInput;
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using AnonymousPipeServerStream pipe = new(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using AnonymousPipeClientStream client = new(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using CoreTransport.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        CoreTransport.ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            CoreStartupBudget,
            cancellation.Token);

        Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Completion cancellation after ADMITTED still terminates Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapCompletionCancellationTerminatesAdmittedProcess()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        using StreamWriter keepAlive = process.StandardInput;
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using AnonymousPipeServerStream pipe = new(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using AnonymousPipeClientStream client = new(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using CoreTransport.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);

        CoreTransport.ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            CoreStartupBudget,
            TestContext.Current.CancellationToken);
        using CancellationTokenSource cancellation = new();
        Task<CoreTransport.ImmutableBootstrapCompletionResult> waiting = launch.WaitForCompletionAsync(
            CoreStartupBudget, cancellation.Token).AsTask();
        cancellation.Cancel();
        CoreTransport.ImmutableBootstrapCompletionResult completion = await waiting;

        Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(CoreTransport.ImmutableBootstrapCompletionOutcome.Unavailable, completion.Outcome);
        AssertProcessExited(processId);
    }

}
