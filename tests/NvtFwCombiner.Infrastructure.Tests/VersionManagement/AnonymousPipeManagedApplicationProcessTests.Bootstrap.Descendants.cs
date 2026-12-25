using CoreTransport = Nvt.Core.Launcher.Transport;
using System.IO.Pipes;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using IImmutableBootstrapLaunch = Nvt.Core.Launcher.Transport.IImmutableBootstrapLaunch;
using ImmutableBootstrapAdmissionOutcome = Nvt.Core.Launcher.Transport.ImmutableBootstrapAdmissionOutcome;
using ImmutableBootstrapAdmissionResult = Nvt.Core.Launcher.Transport.ImmutableBootstrapAdmissionResult;
using ImmutableBootstrapCompletionOutcome = Nvt.Core.Launcher.Transport.ImmutableBootstrapCompletionOutcome;
using ImmutableBootstrapCompletionResult = Nvt.Core.Launcher.Transport.ImmutableBootstrapCompletionResult;
using ImmutableBootstrapStartResult = Nvt.Core.Launcher.Transport.ImmutableBootstrapStartResult;
using InheritedManagedProcessLifetimeOutcome = Nvt.Core.Launcher.Transport.InheritedManagedProcessLifetimeOutcome;
using ManagedImmutableBootstrapIdentity = Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;
using static NvtFwCombiner.Infrastructure.Tests.VersionManagement.ReadyProbeProcessWaits;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class AnonymousPipeManagedApplicationProcessTests
{
    /// <summary>Exact Bootstrap authority crosses a real managed child and is ignored by a manual child.</summary>
    [Fact]
    public async Task BootstrapIdentityIsInheritedCapturedClearedAndRequiresManagedLifetime()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempWorkspace workspace = TempWorkspace.Create();
        string probeRoot = Path.Combine(AppContext.BaseDirectory, "ready-probe");
        string probe = Path.Combine(probeRoot, "NvtFwCombiner.ReadyProbe.exe");
        string bootstrap = Path.Combine(workspace.Root, "NvtFwCombiner.Bootstrap.exe");
        foreach (string source in Directory.EnumerateFiles(probeRoot))
        {
            string name = Path.GetFileName(source);
            File.Copy(
                source,
                Path.Combine(
                    workspace.Root,
                    string.Equals(name, "NvtFwCombiner.ReadyProbe.exe", StringComparison.OrdinalIgnoreCase)
                        ? "NvtFwCombiner.Bootstrap.exe"
                        : name));
        }
        byte[] bytes = await File.ReadAllBytesAsync(
            bootstrap,
            TestContext.Current.CancellationToken);
        ManagedImmutableBootstrapIdentity identity = ManagedImmutableBootstrapIdentity.Create(
            CoreExperienceTranslation.Product,
            "NvtFwCombiner.Bootstrap.exe",
            bytes.LongLength,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        string expectedContext = $"1|{identity.FileName}|{identity.Length}|{identity.Sha256}";
        string managedMarker = workspace.PathFor("identity/managed.txt");
        string manualMarker = workspace.PathFor("identity/manual.txt");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(managedMarker)!);
        string? previousBehavior = Environment.GetEnvironmentVariable(BehaviorEnvironment);
        string? previousMarker = Environment.GetEnvironmentVariable("NVT_READY_PROBE_IDENTITY_MARKER");
        try
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, "bootstrap-identity-chain-root");
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_IDENTITY_MARKER", managedMarker);
            StableLauncherHandoff handoff = new(
                workspace.Root,
                workspace.PathFor("state/version-manager.v1.json"));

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
            ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(
                StartupBudget,
                TestContext.Current.CancellationToken);

            Assert.True(started.IsStarted);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
            Assert.Equal(ImmutableBootstrapCompletionOutcome.Ready, completion.Outcome);
            string[] managed = await File.ReadAllLinesAsync(
                managedMarker,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                [
                    nameof(InheritedManagedProcessLifetimeOutcome.Captured),
                    expectedContext,
                    "<null>",
                    identity.FileName,
                    identity.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    identity.Sha256,
                ],
                managed);

            ProcessStartInfo manualInfo = new()
            {
                FileName = probe,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            manualInfo.Environment[BehaviorEnvironment] = "identity-context-child";
            manualInfo.Environment["NVT_READY_PROBE_IDENTITY_MARKER"] = manualMarker;
            manualInfo.Environment["NVT_FW_COMBINER_ROOT_BOOTSTRAP_IDENTITY"] = expectedContext;
            foreach (string key in new[]
                     {
                         "NVT_FW_COMBINER_PROCESS_LIFETIME_CONTEXT",
                         "NVT_FW_COMBINER_PROCESS_LIFETIME_HANDLE",
                         "NVT_FW_COMBINER_PROCESS_LIFETIME_JOB",
                         "NVT_FW_COMBINER_PROCESS_LIFETIME_STATE_PATH",
                         "NVT_FW_COMBINER_PROCESS_LIFETIME_KIND",
                     })
            {
                _ = manualInfo.Environment.Remove(key);
            }
            using Process manualProcess = Process.Start(manualInfo) ??
                throw new InvalidOperationException("Manual identity probe did not start.");
            await manualProcess.WaitForExitAsync(TestContext.Current.CancellationToken);

            string[] manual = await File.ReadAllLinesAsync(
                manualMarker,
                TestContext.Current.CancellationToken);
            Assert.Equal(0, manualProcess.ExitCode);
            Assert.Equal(
                [
                    nameof(InheritedManagedProcessLifetimeOutcome.NotInherited),
                    expectedContext,
                    expectedContext,
                    "<null>",
                    "<null>",
                    "<null>",
                ],
                manual);
        }
        finally
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, previousBehavior);
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_IDENTITY_MARKER", previousMarker);
        }
    }

    /// <summary>A later failed invocation cannot recapture an earlier accepted Desktop tree.</summary>
    [Fact]
    public async Task SequentialBootstrapFailurePreservesPriorAcceptedDescendant()
    {
        TempWorkspace workspace = TempWorkspace.Create();
        int acceptedChildId = 0;
        ExceptionDispatchInfo? failure = null;
        try
        {
            string acceptedMarker = workspace.PathFor("bootstrap-first-accepted/grandchild.txt");
            using (CoreTransport.ImmutableBootstrapProcessLaunch accepted = StartBootstrapTree(
                       workspace.Root,
                       acceptedMarker,
                       "tree-root-exit",
                       out AnonymousPipeClientStream acceptedClient,
                       out _))
            await using (acceptedClient)
            {
                acceptedChildId = await WaitForProcessMarkerAsync(acceptedMarker);
                await acceptedClient.WriteAsync(
                    "ADMITTED\n"u8.ToArray(),
                    TestContext.Current.CancellationToken);
                await acceptedClient.FlushAsync(TestContext.Current.CancellationToken);

                CoreTransport.ImmutableBootstrapAdmissionResult admission = await accepted.WaitForAdmissionAsync(
                    CoreStartupBudget,
                    TestContext.Current.CancellationToken);
                CoreTransport.ImmutableBootstrapCompletionResult completion = await accepted.WaitForCompletionAsync(
                    CoreStartupBudget,
                    TestContext.Current.CancellationToken);

                Assert.Equal(CoreTransport.ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
                Assert.Equal(CoreTransport.ImmutableBootstrapCompletionOutcome.Ready, completion.Outcome);
                Assert.True(IsRunning(acceptedChildId));
            }

            string failedMarker = workspace.PathFor("bootstrap-second-failed/grandchild.txt");
            using CoreTransport.ImmutableBootstrapProcessLaunch failed = StartBootstrapTree(
                workspace.Root,
                failedMarker,
                "tree-root-wait",
                out AnonymousPipeClientStream failedClient,
                out int failedRootId);
            await using (failedClient)
            {
                int failedChildId = await WaitForProcessMarkerAsync(failedMarker);
                using CancellationTokenSource cancellation = new();

                Task<CoreTransport.ImmutableBootstrapAdmissionResult> waiting = failed.WaitForAdmissionAsync(
                    CoreStartupBudget, cancellation.Token).AsTask();
                cancellation.Cancel();
                CoreTransport.ImmutableBootstrapAdmissionResult failedAdmission = await waiting;

                Assert.Equal(
                    CoreTransport.ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
                    failedAdmission.Outcome);
                Assert.False(IsRunning(failedRootId));
                Assert.False(IsRunning(failedChildId));
                Assert.True(IsRunning(acceptedChildId));
                await failed.WaitForCleanupAsync().WaitAsync(
                    ManagedLauncherEntryCoordinator.StartupHangGuard, TestContext.Current.CancellationToken);
            }
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            TerminateProcess(acceptedChildId);
        }
        DisposeWorkspaceAfter(workspace, failure);
    }

    /// <summary>A workspace cleanup failure keeps the test's own failure visible.</summary>
    [Fact]
    public void WorkspaceCleanupFailureKeepsTheEarlierTestFailure()
    {
        TempWorkspace workspace = TempWorkspace.Create();
        string lockPath = workspace.Write("held.lock", [1]);
        Xunit.Sdk.XunitException assertion = new("lease still active");
        using (new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            AggregateException reported = Assert.Throws<AggregateException>(
                () => DisposeWorkspaceAfter(workspace, ExceptionDispatchInfo.Capture(assertion)));

            Assert.Same(assertion, reported.InnerExceptions[0]);
            _ = Assert.IsType<IOException>(reported.InnerExceptions[1]);
            _ = Assert.Throws<IOException>(() => DisposeWorkspaceAfter(workspace, failure: null));
        }
        DisposeWorkspaceAfter(workspace, failure: null);
        Assert.False(Directory.Exists(workspace.Root));
    }
}
