using System.Text.Json;
using Nvt.Core.Processes;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.Tests.ExternalTools;

/// <summary>Candidate inspection joins exact PE compatibility and correlated trust evidence.</summary>
public sealed class ToolchainRuntimeCandidateInspectorTests
{
    /// <summary>The bundled package is described from its approved bytes without pretending user verification.</summary>
    [Fact]
    public async Task BundledRuntimeUsesApprovedToolCompatibility()
    {
        ToolchainRuntimeCandidateInspector inspector = CreateInspector(new CorrelatedRunner());

        ToolchainRuntimeCandidateInspection result = await inspector.InspectBundledAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ToolchainRuntimeCandidateVerification.Unknown, result.Verification);
        Assert.NotNull(result.Identity);
        Assert.EndsWith("vcruntime140.dll", result.Identity.Path, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(result.Issues);
    }

    /// <summary>Import inspection cannot consume executable bytes that differ from the manifest pin.</summary>
    [Fact]
    public void ChangedToolSnapshotRejectsBeforeCompatibilityParsing()
    {
        byte[] changed = [0x4D, 0x5A, 0x01];
        Assert.Equal("runtime.tool.identity-changed",
            ToolchainRuntimeCandidateInspector.CheckToolSnapshot(changed, new string('a', 64), [0x4D, 0x5A]));
    }

    /// <summary>A missing executable snapshot is an argument error, not empty content with its own digest.</summary>
    [Fact]
    public void MissingToolSnapshotIsAnArgumentError()
    {
        _ = Assert.Throws<ArgumentNullException>(
            () => ToolchainRuntimeCandidateInspector.CheckToolSnapshot(null!, new string('a', 64), []));
    }

    /// <summary>A system candidate is admitted only after a matching response from the isolated trust process.</summary>
    [Fact]
    public async Task UserRuntimeRequiresCorrelatedProbeSuccess()
    {
        if (!OperatingSystem.IsWindows()) { return; }
        var runner = new CorrelatedRunner();
        ToolchainRuntimeCandidateInspector inspector = CreateInspector(runner, ["trusted-entry.dll"]);
        string path = Path.Combine(Environment.SystemDirectory, "vcruntime140.dll");

        ToolchainRuntimeCandidateInspection result = await inspector.InspectAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(ToolchainRuntimeCandidateVerification.Verified, result.Verification);
        Assert.NotNull(result.Identity);
        Assert.Equal(Path.GetFullPath(path), result.Identity.Path);
        Assert.Equal(1, runner.Calls);
    }

    /// <summary>Mismatched trust correlation rejects the candidate instead of trusting child output.</summary>
    [Fact]
    public async Task MismatchedProbeResponseRejectsCandidate()
    {
        if (!OperatingSystem.IsWindows()) { return; }
        ToolchainRuntimeCandidateInspector inspector = CreateInspector(new CorrelatedRunner(mismatch: true));

        ToolchainRuntimeCandidateInspection result = await inspector.InspectAsync(
            Path.Combine(Environment.SystemDirectory, "vcruntime140.dll"), TestContext.Current.CancellationToken);

        Assert.Equal(ToolchainRuntimeCandidateVerification.Rejected, result.Verification);
        Assert.Contains(result.Issues, static issue => issue.Code == "runtime.trust.protocol-invalid");
    }

    /// <summary>F-11: a capacity refusal during trust probing surfaces the restart guidance in the inspection result.</summary>
    [Fact]
    public async Task CapacityRefusalDuringProbeReportsRestartGuidance()
    {
        if (!OperatingSystem.IsWindows()) { return; }
        ToolchainRuntimeCandidateInspector inspector = CreateInspector(
            new ThrowingRunner(new ExternalProcessCleanupCapacityException(8, 8)));

        ToolchainRuntimeCandidateInspection result = await inspector.InspectAsync(
            Path.Combine(Environment.SystemDirectory, "vcruntime140.dll"), TestContext.Current.CancellationToken);

        Assert.Equal(ToolchainRuntimeCandidateVerification.Rejected, result.Verification);
        ToolchainRuntimeConfigurationIssue issue = Assert.Single(result.Issues);
        Assert.Equal("runtime.trust.probe-failed", issue.Code);
        Assert.Contains("Restart", issue.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Windows could not verify", issue.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Every child-process terminal failure maps to one stable fail-closed trust issue.</summary>
    [Theory]
    [InlineData(0, true, "", "runtime.trust.timeout")]
    [InlineData(7, false, "", "runtime.trust.probe-failed")]
    [InlineData(0, false, "{}", "runtime.trust.protocol-invalid")]
    [InlineData(0, false, "not-json", "runtime.trust.protocol-invalid")]
    public async Task ProbeTerminalFailureReturnsStableIssue(
        int exitCode,
        bool timedOut,
        string standardOutput,
        string expectedIssue)
    {
        var probe = new RuntimeTrustProbeProcess(
            new FixedRunner(new ExternalProcessResult(exitCode, timedOut, standardOutput, string.Empty)),
            TrustedHostPath(),
            []);

        RuntimeTrustProbeVerdict? verdict = await probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedIssue, verdict?.IssueCode);
    }

    /// <summary>A probe whose process cleanup is incomplete never has its captured output trusted.</summary>
    [Theory]
    [InlineData(ExternalProcessCleanup.TerminationUnconfirmed)]
    [InlineData(ExternalProcessCleanup.OutputStreamHeldOpen)]
    [InlineData(ExternalProcessCleanup.OutputReadFailed)]
    public async Task ProbeWithIncompleteCleanupFailsClosed(ExternalProcessCleanup cleanup)
    {
        var probe = new RuntimeTrustProbeProcess(
            new FixedRunner(new ExternalProcessResult(0, false, "{}", string.Empty) { Cleanup = cleanup }),
            TrustedHostPath(),
            []);

        RuntimeTrustProbeVerdict? verdict = await probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            TestContext.Current.CancellationToken);

        Assert.Equal("runtime.trust.probe-failed", verdict?.IssueCode);
    }

    /// <summary>F-3: a timed-out probe stays runtime.trust.timeout even when its cleanup is also incomplete.</summary>
    [Fact]
    public async Task ProbeTimeoutKeepsPriorityOverIncompleteCleanup()
    {
        var probe = new RuntimeTrustProbeProcess(
            new FixedRunner(new ExternalProcessResult(-1, true, string.Empty, string.Empty)
            {
                Cleanup = ExternalProcessCleanup.OutputStreamHeldOpen,
            }),
            TrustedHostPath(),
            []);

        RuntimeTrustProbeVerdict? verdict = await probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            TestContext.Current.CancellationToken);

        Assert.Equal("runtime.trust.timeout", verdict?.IssueCode);
    }

    /// <summary>F-11: a capacity refusal keeps the stable issue code but carries the restart guidance to the caller.</summary>
    [Fact]
    public async Task ProbeCleanupCapacityRefusalCarriesRestartGuidance()
    {
        var probe = new RuntimeTrustProbeProcess(
            new ThrowingRunner(new ExternalProcessCleanupCapacityException(8, 8)),
            TrustedHostPath(),
            []);

        RuntimeTrustProbeVerdict? verdict = await probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            TestContext.Current.CancellationToken);

        Assert.NotNull(verdict);
        Assert.Equal("runtime.trust.probe-failed", verdict.IssueCode);
        Assert.NotNull(verdict.UserMessage);
        Assert.Contains("Restart", verdict.UserMessage, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A typed operating-system start failure becomes a stable trust-probe rejection.</summary>
    [Fact]
    public async Task ProbeStartFailureReturnsStableIssue()
    {
        var probe = new RuntimeTrustProbeProcess(
            new ThrowingRunner(new ExternalProcessStartFailedException(new System.ComponentModel.Win32Exception(5))),
            TrustedHostPath(),
            []);

        RuntimeTrustProbeVerdict? verdict = await probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            TestContext.Current.CancellationToken);

        Assert.Equal("runtime.trust.probe-failed", verdict?.IssueCode);
    }

    /// <summary>Caller cancellation is never converted into a candidate rejection or fallback.</summary>
    [Fact]
    public async Task ProbeCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var probe = new RuntimeTrustProbeProcess(
            new FixedRunner(new ExternalProcessResult(0, false, string.Empty, string.Empty)),
            TrustedHostPath(),
            []);

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => probe.VerifyAsync(
            Path.Combine(AppContext.BaseDirectory, "candidate.dll"),
            new string('a', 64),
            cancellation.Token).AsTask());
    }

    private sealed class CorrelatedRunner(bool mismatch = false) : IExternalProcessRunner
    {
        internal int Calls { get; private set; }

        public ValueTask<ExternalProcessResult> RunAsync(ExternalProcessStartInfo startInfo, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            string requestId = mismatch ? Guid.NewGuid().ToString("D") : startInfo.Arguments[^1];
            string sha256 = startInfo.Arguments[^2];
            string json = JsonSerializer.Serialize(new
            {
                ProtocolVersion = 1,
                RequestId = requestId,
                Sha256 = sha256,
                IssueCode = (string?)null,
            });
            return ValueTask.FromResult(new ExternalProcessResult(0, false, json, string.Empty));
        }
    }

    private sealed class FixedRunner(ExternalProcessResult result) : IExternalProcessRunner
    {
        public ValueTask<ExternalProcessResult> RunAsync(
            ExternalProcessStartInfo startInfo,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ThrowingRunner(Exception exception) : IExternalProcessRunner
    {
        public ValueTask<ExternalProcessResult> RunAsync(
            ExternalProcessStartInfo startInfo,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw exception;
        }
    }

    private static string TrustedHostPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "trusted-host.exe");
    }

    private static ToolchainRuntimeCandidateInspector CreateInspector(
        IExternalProcessRunner runner,
        IReadOnlyList<string>? imports = null)
    {
        return new ToolchainRuntimeCandidateInspector(
            new LocalFileStore(),
            new RuntimeTrustProbeProcess(runner, TrustedHostPath(), imports ?? []));
    }
}
