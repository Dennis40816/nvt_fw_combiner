using System.IO.Pipes;
using System.Diagnostics;
using System.Security.Cryptography;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class AnonymousPipeManagedApplicationProcessTests
{
    /// <summary>The desktop handoff starts only the exact stable launcher under its configured managed root.</summary>
    [Fact]
    public async Task StableLauncherHandoffRejectsMissingAndStartsExactLauncher()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe-single-file", "NvtFwCombiner.ReadyProbe.exe");
        byte[] bytes = await File.ReadAllBytesAsync(probe, TestContext.Current.CancellationToken);
        var identity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var launched = new LauncherProcessObserver();
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            expectedIdentity: identity,
            hasExited: launched.ObserveStarted);

        StableLauncherStartResult missing = await handoff.TryStartLauncherAsync(TestContext.Current.CancellationToken);
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));
        StableLauncherStartResult started = await StartLiveProbeLauncherAsync(handoff, workspace.Root, launched);

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), missing);
        Assert.Equal(new(StableLauncherStartOutcome.Started), started);
    }

    /// <summary>Cancellation at the final start gate prevents a late process launch.</summary>
    [Fact]
    public async Task StableLauncherHandoffCancelAtStartGateDoesNotLaunch()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        string launcher = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(probe, launcher);
        byte[] bytes = await File.ReadAllBytesAsync(launcher, TestContext.Current.CancellationToken);
        var identity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe", bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var cancellation = new CancellationTokenSource();
        var handoff = new StableLauncherHandoff(workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"), ManagedProcessTermination.Instance,
            beforeProcessStart: _ => cancellation.Cancel(), expectedIdentity: identity);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await handoff.TryStartLauncherAsync(cancellation.Token));
    }

    /// <summary>Cancellation inside custody verification prevents native launcher creation.</summary>
    [Fact]
    public async Task StableLauncherHandoffCancellationDuringVerificationDoesNotLaunch()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));
        using var cancellation = new CancellationTokenSource();
        bool verified = false;
        var handoff = new StableLauncherHandoff(workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"), ManagedProcessTermination.Instance,
            expectedIdentity: CreateBootstrapIdentity(workspace.Root),
            validateLauncherForStart: lease =>
            {
                cancellation.Cancel();
                verified = lease.TryValidateForStart();
                return verified;
            });

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await handoff.TryStartLauncherAsync(cancellation.Token));
        Assert.True(verified);
    }

    /// <summary>The legacy detached restart is unavailable without inherited exact authority.</summary>
    [Fact]
    public async Task StableLauncherHandoffWithoutExpectedIdentityFailsClosed()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));

        StableLauncherStartResult started = await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json"))
            .TryStartLauncherAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), started);
    }

    /// <summary>A valid PE with a different digest cannot satisfy inherited Bootstrap authority.</summary>
    [Fact]
    public async Task StableLauncherHandoffRejectsTamperedValidPortableExecutable()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(probe, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        string actualSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
        string wrongSha256 = (actualSha256[0] == 'a' ? "b" : "a") + actualSha256[1..];
        var wrongIdentity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            wrongSha256);
        var handoff = new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json"), wrongIdentity);

        StableLauncherStartResult started = await handoff.TryStartLauncherAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), started);
    }

    /// <summary>The legacy restart keeps every executable path component stable through Process.Start.</summary>
    [Fact]
    public async Task StableLauncherHandoffRetainsAncestorCustodyThroughLegacyStart()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var workspace = TempWorkspace.Create();
        string higherAncestor = Path.Combine(workspace.Root, "higher");
        string managedRoot = Path.Combine(higherAncestor, "managed");
        _ = Directory.CreateDirectory(managedRoot);
        string probe = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe-single-file",
            "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(managedRoot, "NvtFwCombiner.Bootstrap.exe"));
        int blocked = 0;
        using var launched = new LauncherProcessObserver();
        var handoff = new StableLauncherHandoff(
            managedRoot,
            workspace.PathFor("state/version-manager.v1.json"),
            termination: ManagedProcessTermination.Instance,
            beforeProcessStart: _ =>
            {
                foreach (string path in new[] { managedRoot, higherAncestor })
                {
                    try
                    {
                        Directory.Move(path, path + ".displaced");
                    }
                    catch (IOException)
                    {
                        blocked++;
                    }
                }
            },
            expectedIdentity: CreateBootstrapIdentity(managedRoot),
            hasExited: launched.ObserveStarted);

        StableLauncherStartResult started = await StartLiveProbeLauncherAsync(handoff, managedRoot, launched);

        Assert.Equal(new(StableLauncherStartOutcome.Started), started);
        Assert.Equal(2, blocked);
    }

    private static ManagedImmutableBootstrapIdentity CreateBootstrapIdentity(string managedRoot)
    {
        string executable = Path.Combine(managedRoot, "NvtFwCombiner.Bootstrap.exe");
        byte[] bytes = File.ReadAllBytes(executable);
        return new(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private sealed class LauncherProcessObserver : IDisposable
    {
        private Process? _process;

        public bool ObserveStarted(Process process)
        {
            Capture(process);
            return false;
        }

        public bool ObserveExited(Process process)
        {
            Capture(process);
            return true;
        }

        public void Capture(Process process)
        {
            try
            {
                _process = Process.GetProcessById(process.Id);
            }
            catch (ArgumentException)
            {
                // The process already exited before a second handle could be opened.
            }
        }

        public async Task WaitForExitAsync()
        {
            if (_process is not null)
            {
                using var timeout = new CancellationTokenSource(ManagedLauncherEntryCoordinator.StartupHangGuard);
                await _process.WaitForExitAsync(timeout.Token);
            }
        }

        public void Dispose()
        {
            _process?.Dispose();
        }
    }

    private static async Task<StableLauncherStartResult> StartLiveProbeLauncherAsync(
        StableLauncherHandoff handoff,
        string managedRoot,
        LauncherProcessObserver launched,
        string behavior = "tree-grandchild")
    {
        string? previousBehavior = Environment.GetEnvironmentVariable(BehaviorEnvironment);
        string? previousMarker = Environment.GetEnvironmentVariable("NVT_READY_PROBE_TREE_MARKER");
        try
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, behavior);
            string marker = Path.Combine(managedRoot, "handoff-probe-marker.txt");
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_TREE_MARKER", marker);
            StableLauncherStartResult result = await handoff.TryStartLauncherAsync(
                TestContext.Current.CancellationToken);
            if (result.IsStarted && behavior == "tree-grandchild")
            {
                using var timeout = new CancellationTokenSource(ManagedLauncherEntryCoordinator.StartupHangGuard);
                while (!File.Exists(marker))
                {
                    await Task.Delay(25, timeout.Token);
                }
            }
            return result;
        }
        finally
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, previousBehavior);
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_TREE_MARKER", previousMarker);
            await launched.WaitForExitAsync();
        }
    }

    /// <summary>An executable observed as exited immediately reports its exit code.</summary>
    [Fact]
    public async Task StableLauncherHandoffReportsImmediateExitCode()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe-single-file", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));
        using var launched = new LauncherProcessObserver();
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            expectedIdentity: CreateBootstrapIdentity(workspace.Root),
            hasExited: launched.ObserveExited,
            getExitCode: _ => 24);

        StableLauncherStartResult result = await StartLiveProbeLauncherAsync(handoff, workspace.Root, launched, "ready");

        Assert.Equal(new(StableLauncherStartOutcome.ExitedImmediately, 24), result);
    }

    /// <summary>A failed post-creation observation cannot be reported as a creation failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StableLauncherHandoffReportsPostCreationObservationFailure(bool failOnExitCode)
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe-single-file", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));
        using var launched = new LauncherProcessObserver();
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            expectedIdentity: CreateBootstrapIdentity(workspace.Root),
            hasExited: process =>
            {
                launched.Capture(process);
                return failOnExitCode ? true : throw new System.ComponentModel.Win32Exception(5);
            },
            getExitCode: _ => throw new System.ComponentModel.Win32Exception(5));

        StableLauncherStartResult result = await StartLiveProbeLauncherAsync(handoff, workspace.Root, launched, "ready");

        Assert.Equal(new(StableLauncherStartOutcome.HandoffFailed), result);
    }

    /// <summary>Launcher handoff honors caller cancellation before touching the process boundary.</summary>
    [Fact]
    public async Task StableLauncherHandoffHonorsCancellation()
    {
        using var workspace = TempWorkspace.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json")).TryStartLauncherAsync(cancellation.Token));
    }

    /// <summary>Constructor authority is never derived from a caller-relative root or state path.</summary>
    [Fact]
    public void StableLauncherHandoffRejectsRelativeAuthorityPaths()
    {
        _ = Assert.Throws<ArgumentException>(() => new StableLauncherHandoff("relative-root"));
        using var workspace = TempWorkspace.Create();
        _ = Assert.Throws<ArgumentException>(() =>
            new StableLauncherHandoff(workspace.Root, "relative-state.json"));
    }

    /// <summary>The typed Setup seam accepts its exact admitted root while legacy restart stays pinned.</summary>
    [Fact]
    public async Task ImmutableBootstrapHandoffAcceptsAdmittedCustomRootAndLegacyStaysPinned()
    {
        using var workspace = TempWorkspace.Create();
        string boundRoot = workspace.PathFor("bound");
        string otherRoot = workspace.PathFor("other");
        _ = Directory.CreateDirectory(boundRoot);
        _ = Directory.CreateDirectory(otherRoot);
        string probe = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(boundRoot, "NvtFwCombiner.Bootstrap.exe"));
        File.Copy(probe, Path.Combine(otherRoot, "NvtFwCombiner.Bootstrap.exe"));
        ManagedImmutableBootstrapIdentity identity = CreateBootstrapIdentity(otherRoot);
        string? startedPath = null;
        using var launched = new LauncherProcessObserver();
        var handoff = new StableLauncherHandoff(
            boundRoot,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            beforeProcessStart: path => startedPath = path,
            expectedIdentity: identity,
            hasExited: launched.ObserveExited,
            getExitCode: _ => 24);

        ImmutableBootstrapStartResult result = await handoff.StartAsync(
            otherRoot,
            identity,
            TestContext.Current.CancellationToken);
        Assert.True(result.IsStarted);
        using (IImmutableBootstrapLaunch launch = Assert.IsType<IImmutableBootstrapLaunch>(
                   result.Launch,
                   exactMatch: false))
        {
            ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
                StartupBudget,
                TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, admission.Outcome);
        }
        Assert.Equal(
            Path.Combine(otherRoot, "NvtFwCombiner.Bootstrap.exe"),
            startedPath);

        startedPath = null;
        StableLauncherStartResult legacyStarted = await handoff.TryStartLauncherAsync(
            TestContext.Current.CancellationToken);
        await launched.WaitForExitAsync();

        Assert.Equal(StableLauncherStartOutcome.ExitedImmediately, legacyStarted.Outcome);
        _ = Assert.NotNull(legacyStarted.ExitCode);
        Assert.Equal(
            Path.Combine(boundRoot, "NvtFwCombiner.Bootstrap.exe"),
            startedPath);
    }

    /// <summary>Cancellation after executable acquisition releases every held path before propagating.</summary>
    [Fact]
    public async Task StableLauncherHandoffCancellationAfterAcquisitionReleasesCustody()
    {
        using var workspace = TempWorkspace.Create();
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(source, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        var identity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var cancellation = new CancellationTokenSource();
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            beforeProcessStart: null,
            afterExecutableAcquired: cancellation.Cancel);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await handoff.StartAsync(workspace.Root, identity, cancellation.Token));

        string displaced = target + ".displaced";
        File.Move(target, displaced);
        Assert.True(File.Exists(displaced));
    }

    /// <summary>A process-start exception remains one typed start failure without a false exit code.</summary>
    [Fact]
    public async Task StableLauncherHandoffPreservesTypedStartFailure()
    {
        using var workspace = TempWorkspace.Create();
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(source, target);
        ManagedImmutableBootstrapIdentity identity = CreateBootstrapIdentity(workspace.Root);
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            beforeProcessStart: _ => throw new InvalidOperationException("Injected start failure."));

        ImmutableBootstrapStartResult started = await handoff.StartAsync(
            workspace.Root,
            identity,
            TestContext.Current.CancellationToken);

        using IImmutableBootstrapLaunch launch = Assert.IsType<IImmutableBootstrapLaunch>(
            started.Launch,
            exactMatch: false);
        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.LaunchFailed, admission.Outcome);
        Assert.Null(admission.ExitCode);
        Assert.Equal(ImmutableBootstrapExitIssue.StartFailed, admission.ExitIssue);
        Assert.True(admission.HasValidShape);
    }

    /// <summary>A pre-cancelled owned handoff consumes its launch lease exactly once.</summary>
    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The owned lease transfers to the handoff, whose exact disposal is asserted.")]
    public async Task StableLauncherHandoffPreCancellationDisposesOwnedLeaseExactlyOnce()
    {
        using var workspace = TempWorkspace.Create();
        string executable = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        var identity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            1,
            new string('a', 64));
        var lease = new CountingExecutableLaunchLease(executable, workspace.Root);
        using var cancellation = new CancellationTokenSource();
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
        using var workspace = TempWorkspace.Create();
        string executable = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        var identity = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            1,
            new string('a', 64));
        var lease = new CountingExecutableLaunchLease(executable, workspace.Root);

        ImmutableBootstrapStartResult result = await new StableLauncherHandoff(workspace.Root, workspace.PathFor("state/version-manager.v1.json"))
            .StartAsync(
                "relative-root",
                identity,
                lease,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapStartIssue.Damaged, result.Issue);
        Assert.Equal(1, lease.DisposeCount);
    }

    /// <summary>A residual Win32 start failure is converted to the handoff's fail-closed result.</summary>
    [Fact]
    public async Task StableLauncherHandoffReportsWin32ProcessCreationFailure()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        File.Copy(probe, Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe"));
        bool hookRan = false;
        var handoff = new StableLauncherHandoff(
            workspace.Root,
            workspace.PathFor("state/version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            beforeProcessStart: _ =>
            {
                hookRan = true;
                throw new System.ComponentModel.Win32Exception(5);
            },
            expectedIdentity: CreateBootstrapIdentity(workspace.Root));

        StableLauncherStartResult started = await handoff.TryStartLauncherAsync(TestContext.Current.CancellationToken);

        Assert.True(hookRan);
        Assert.Equal(new(StableLauncherStartOutcome.ProcessCreationFailed), started);
    }

    /// <summary>The shared handoff admits exact Bootstrap bytes once and returns a process receipt.</summary>
    [Fact]
    public async Task StableLauncherHandoffReturnsReceiptOnlyForExactBootstrapIdentity()
    {
        using var workspace = TempWorkspace.Create();
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string higherAncestor = Path.Combine(workspace.Root, "higher");
        string managedRoot = Path.Combine(higherAncestor, "managed");
        _ = Directory.CreateDirectory(managedRoot);
        string target = Path.Combine(managedRoot, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(source, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        var exact = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        var tampered = new ManagedImmutableBootstrapIdentity(
            exact.FileName,
            exact.Length,
            new string('a', 64));
        int blocked = 0;
        var handoff = new StableLauncherHandoff(
            managedRoot,
            Path.Combine(workspace.Root, "state", "version-manager.v1.json"),
            ManagedProcessTermination.Instance,
            _ =>
            {
                foreach (string path in new[] { managedRoot, higherAncestor })
                {
                    try
                    {
                        Directory.Move(path, path + ".displaced");
                    }
                    catch (IOException)
                    {
                        blocked++;
                    }
                }
            });

        ImmutableBootstrapStartResult rejected = await handoff.StartAsync(
            managedRoot,
            tampered,
            TestContext.Current.CancellationToken);
        ImmutableBootstrapStartResult started = await handoff.StartAsync(
            managedRoot,
            exact,
            TestContext.Current.CancellationToken);
        using IImmutableBootstrapLaunch launch = Assert.IsType<IImmutableBootstrapLaunch>(
            started.Launch,
            exactMatch: false);
        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapStartIssue.Damaged, rejected.Issue);
        Assert.True(started.IsStarted);
        Assert.Equal(2, blocked);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, admission.Outcome);
        Assert.NotEqual(0, admission.ExitCode);
    }

    /// <summary>A concurrent Root Bootstrap invocation is reported as typed contention.</summary>
    [Fact]
    public async Task StableLauncherHandoffReportsConcurrentBootstrapAsBusy()
    {
        using var workspace = TempWorkspace.Create();
        string source = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string target = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        File.Copy(source, target);
        byte[] bytes = await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken);
        var exact = new ManagedImmutableBootstrapIdentity(
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        var handoff = new StableLauncherHandoff(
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
    [InlineData(2, ImmutableBootstrapAdmissionOutcome.Busy, ImmutableBootstrapExitIssue.Busy)]
    [InlineData(10, ImmutableBootstrapAdmissionOutcome.RecoveryRequired, ImmutableBootstrapExitIssue.InvalidState)]
    [InlineData(11, ImmutableBootstrapAdmissionOutcome.RecoveryRequired, ImmutableBootstrapExitIssue.ManagedRootMismatch)]
    [InlineData(12, ImmutableBootstrapAdmissionOutcome.RecoveryRequired, ImmutableBootstrapExitIssue.MutationPending)]
    [InlineData(13, ImmutableBootstrapAdmissionOutcome.RecoveryRequired, ImmutableBootstrapExitIssue.DamagedLauncher)]
    [InlineData(14, ImmutableBootstrapAdmissionOutcome.RecoveryRequired, ImmutableBootstrapExitIssue.ProtocolMismatch)]
    [InlineData(15, ImmutableBootstrapAdmissionOutcome.LaunchFailed, ImmutableBootstrapExitIssue.StartFailed)]
    [InlineData(16, ImmutableBootstrapAdmissionOutcome.LaunchFailed, ImmutableBootstrapExitIssue.RollbackUnavailable)]
    [InlineData(17, ImmutableBootstrapAdmissionOutcome.LaunchFailed, ImmutableBootstrapExitIssue.StateChanged)]
    [InlineData(18, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.StateUnavailable)]
    [InlineData(19, ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, ImmutableBootstrapExitIssue.TerminationUnconfirmed)]
    [InlineData(20, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.InvalidArguments)]
    [InlineData(21, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.InvariantViolation)]
    [InlineData(22, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.InvalidInheritedContext)]
    [InlineData(23, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.StartNotAuthorized)]
    [InlineData(99, ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.UndefinedFailure)]
    public void BootstrapExitBeforeAdmissionMapsExactly(
        int exitCode,
        ImmutableBootstrapAdmissionOutcome expected,
        ImmutableBootstrapExitIssue expectedIssue)
    {
        ImmutableBootstrapAdmissionResult result = StableLauncherHandoff
            .ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(exitCode);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(expectedIssue, result.ExitIssue);
        Assert.True(result.HasValidShape);
        Assert.Equal(expectedIssue, ImmutableBootstrapExitCodeCodec.DecodeFailure(exitCode));
        Assert.Equal(exitCode, ImmutableBootstrapExitCodeCodec.EncodeFailure(expectedIssue));
    }

    /// <summary>Completion-success codes before ADMITTED are malformed admission receipts.</summary>
    [Theory]
    [InlineData(ImmutableBootstrapExitCodeCodec.Ready)]
    [InlineData(ImmutableBootstrapExitCodeCodec.RolledBack)]
    public void BootstrapSuccessExitBeforeAdmissionFailsReceiptValidation(int exitCode)
    {
        ImmutableBootstrapAdmissionResult result = StableLauncherHandoff
            .ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(exitCode);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(ImmutableBootstrapExitIssue.Unknown, result.ExitIssue);
        Assert.False(result.HasValidShape);
    }

    /// <summary>An unrecognized Bootstrap failure remains explicit and round-trippable only as unknown.</summary>
    [Fact]
    public void BootstrapExitCodecRejectsUnknownEncodingAndPreservesUnknownDecoding()
    {
        const int unknownExitCode = 42;

        ImmutableBootstrapAdmissionResult result = StableLauncherHandoff
            .ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(unknownExitCode);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.Equal(unknownExitCode, result.ExitCode);
        Assert.Equal(ImmutableBootstrapExitIssue.Unknown, result.ExitIssue);
        Assert.True(result.HasValidShape);
        Assert.Equal(
            ImmutableBootstrapExitIssue.Unknown,
            ImmutableBootstrapExitCodeCodec.DecodeFailure(unknownExitCode));
        _ = Assert.Throws<ArgumentOutOfRangeException>(
            () => ImmutableBootstrapExitCodeCodec.EncodeFailure(ImmutableBootstrapExitIssue.Unknown));
    }

    /// <summary>Admission and completion receipts reject conflicting wire facts.</summary>
    [Fact]
    public void BootstrapReceiptsValidateOutcomeExitCodeAndIssueAsOneShape()
    {
        Assert.True(new ImmutableBootstrapAdmissionResult(
            ImmutableBootstrapAdmissionOutcome.HealthUnavailable).HasValidShape);
        Assert.True(new ImmutableBootstrapCompletionResult(
            ImmutableBootstrapCompletionOutcome.Unavailable).HasValidShape);
        Assert.True(new ImmutableBootstrapAdmissionResult(
            ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed,
            ExitIssue: ImmutableBootstrapExitIssue.TerminationUnconfirmed).HasValidShape);
        Assert.True(new ImmutableBootstrapCompletionResult(
            ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed,
            ExitIssue: ImmutableBootstrapExitIssue.TerminationUnconfirmed).HasValidShape);
        Assert.False(new ImmutableBootstrapAdmissionResult(
            ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed).HasValidShape);
        Assert.False(new ImmutableBootstrapCompletionResult(
            ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed).HasValidShape);
        Assert.False(new ImmutableBootstrapAdmissionResult(
            ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
            22,
            ImmutableBootstrapExitIssue.None).HasValidShape);
        Assert.False(new ImmutableBootstrapAdmissionResult(
            ImmutableBootstrapAdmissionOutcome.Admitted,
            22,
            ImmutableBootstrapExitIssue.InvalidInheritedContext).HasValidShape);
        Assert.False(new ImmutableBootstrapCompletionResult(
            ImmutableBootstrapCompletionOutcome.Ready,
            22,
            ImmutableBootstrapExitIssue.InvalidInheritedContext).HasValidShape);
    }

    /// <summary>A real pre-admission process exit preserves code 22 and its typed reason.</summary>
    [Fact]
    public async Task BootstrapRealExitTwentyTwoPreservesInvalidInheritedContext()
    {
        using var workspace = TempWorkspace.Create();
        string marker = Path.Combine(workspace.Root, "exit-22-marker");
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            StartBootstrapTree(
                workspace.Root,
                marker,
                "bootstrap-exit-22",
                out AnonymousPipeClientStream client,
                out int processId);
        await using (client)
        {
            Assert.Equal(processId, await WaitForProcessMarkerAsync(marker));
            await WaitForProcessExitAsync(processId);
            await client.DisposeAsync();
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                StartupBudget,
                TestContext.Current.CancellationToken);

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
            Assert.Equal(22, result.ExitCode);
            Assert.Equal(ImmutableBootstrapExitIssue.InvalidInheritedContext, result.ExitIssue);
            Assert.True(result.HasValidShape);
            AssertProcessExited(processId);
        }
    }

    /// <summary>Admission-pipe EOF waits for the exact delayed Bootstrap exit reason.</summary>
    [Fact]
    public async Task BootstrapPipeEofBeforeDelayedExitPreservesStateUnavailable()
    {
        using var workspace = TempWorkspace.Create();
        string marker = Path.Combine(workspace.Root, "exit-18-marker");
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            StartBootstrapTree(
                workspace.Root,
                marker,
                "bootstrap-eof-before-exit-18",
                out AnonymousPipeClientStream client,
                out int processId);
        await using (client)
        {
            Assert.Equal(processId, await WaitForProcessMarkerAsync(marker));
            await client.DisposeAsync();
            Task<ImmutableBootstrapAdmissionResult> admission = launch.WaitForAdmissionAsync(
                    StartupBudget,
                    TestContext.Current.CancellationToken)
                .AsTask();
            await Task.Delay(100, TestContext.Current.CancellationToken);
            Assert.False(admission.IsCompleted);
            await File.WriteAllTextAsync(
                marker + ".release",
                "exit",
                TestContext.Current.CancellationToken);
            ImmutableBootstrapAdmissionResult result = await admission;

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
            Assert.Equal(18, result.ExitCode);
            Assert.Equal(ImmutableBootstrapExitIssue.StateUnavailable, result.ExitIssue);
            Assert.True(result.HasValidShape);
            AssertProcessExited(processId);
        }
    }

    /// <summary>Admission cancellation kills and confirms the already-started Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesStartedProcess()
    {
        using var workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        using CancellationTokenSource cancellation = new();

        Task<ImmutableBootstrapAdmissionResult> waiting = launch.WaitForAdmissionAsync(
            StartupBudget, cancellation.Token).AsTask();
        cancellation.Cancel();

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, (await waiting).Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>A token cancelled before the wait still aborts and confirms the started tree.</summary>
    [Fact]
    public async Task BootstrapAdmissionPreCancellationStillTerminatesStartedProcess()
    {
        using var workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            StartupBudget,
            cancellation.Token);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Completion cancellation after ADMITTED still terminates Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapCompletionCancellationTerminatesAdmittedProcess()
    {
        using var workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        int processId = process.Id;
        Assert.Equal(processId, await WaitForProcessMarkerAsync(workspace.PathFor("silent-probe")));
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
        using CancellationTokenSource cancellation = new();
        Task<ImmutableBootstrapCompletionResult> waiting = launch.WaitForCompletionAsync(
            StartupBudget, cancellation.Token).AsTask();
        cancellation.Cancel();
        ImmutableBootstrapCompletionResult completion = await waiting;

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable, completion.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Slow cleanup cannot extend a supplied admission wall-clock budget.</summary>
    [Fact]
    public async Task BootstrapAdmissionSlowCleanupReturnsTypedUncertaintyWithinTotalDeadline()
    {
        using var workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(
                process,
                pipe,
                workspace.Root,
                new SlowThenRealTermination(TimeSpan.FromSeconds(1)));
        TimeSpan operationBudget = TimeSpan.FromMilliseconds(1500);
        var admissionBudget = new ImmutableBootstrapWaitBudget(
            operationBudget,
            operationBudget + ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget);
        using var operationCutoff = new CancellationTokenSource(operationBudget);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            ImmutableBootstrapAdmissionResult result =
                await launch.WaitForAdmissionAsync(admissionBudget, operationCutoff.Token);
            stopwatch.Stop();

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.InRange(
                stopwatch.Elapsed,
                TimeSpan.FromMilliseconds(1800),
                TimeSpan.FromMilliseconds(3000));
            await WaitForProcessExitAsync(processId);
            await WaitForBootstrapLifetimeExitAsync(Path.Combine(workspace.Root, "state.json"));
        }
        finally
        {
            TerminateProcess(processId);
        }
    }

    /// <summary>Slow completion cleanup consumes only its reserved caller-visible half second.</summary>
    [Fact]
    public async Task BootstrapCompletionSlowCleanupReturnsTypedUncertaintyWithinCleanupBudget()
    {
        using var workspace = TempWorkspace.Create();
        using Process process = StartSilentProbe(workspace.Root);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(
                process,
                pipe,
                workspace.Root,
                new SlowThenRealTermination(TimeSpan.FromSeconds(1)));
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);
        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
        var completionBudget = new ImmutableBootstrapWaitBudget(
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(600));
        using var operationCutoff = new CancellationTokenSource(completionBudget.RemainingOperation);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            ImmutableBootstrapCompletionResult completion =
                await launch.WaitForCompletionAsync(completionBudget, operationCutoff.Token);
            stopwatch.Stop();

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
            Assert.Equal(ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed, completion.Outcome);
            Assert.InRange(
                stopwatch.Elapsed,
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromMilliseconds(1500));
            await WaitForProcessExitAsync(processId);
            await WaitForBootstrapLifetimeExitAsync(Path.Combine(workspace.Root, "state.json"));
        }
        finally
        {
            TerminateProcess(processId);
        }
    }

    /// <summary>An ADMITTED line wins even when Root Bootstrap exit zero is observed first.</summary>
    [Fact]
    public async Task BootstrapAdmissionWrittenBeforeImmediateExitRemainsAdmittedAndReady()
    {
        string command = Environment.GetEnvironmentVariable("ComSpec") ??
            throw new InvalidOperationException("Command processor is unavailable.");
        var startInfo = new ProcessStartInfo
        {
            FileName = command,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("exit /b 0");
        using Process process = Process.Start(startInfo) ??
            throw new InvalidOperationException("Exit probe did not start.");
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using var workspace = TempWorkspace.Create();
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Ready, completion.Outcome);
        Assert.Equal(0, completion.ExitCode);
    }

    /// <summary>An admitted Root Bootstrap exit 19 preserves typed termination uncertainty.</summary>
    [Fact]
    public async Task BootstrapAdmissionThenExitNineteenRemainsTerminationUnconfirmed()
    {
        string command = Environment.GetEnvironmentVariable("ComSpec") ??
            throw new InvalidOperationException("Command processor is unavailable.");
        var startInfo = new ProcessStartInfo
        {
            FileName = command,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("exit /b 19");
        using Process process = Process.Start(startInfo) ??
            throw new InvalidOperationException("Exit probe did not start.");
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            pipe.GetClientHandleAsString());
        using var workspace = TempWorkspace.Create();
        using StableLauncherHandoff.ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.Root);
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(
            StartupBudget,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(
            ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed,
            completion.Outcome);
        Assert.Equal(19, completion.ExitCode);
    }

}
