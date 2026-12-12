using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Configuration;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>The composition root shares one Toolchain session with UI and environment loading.</summary>
public sealed class ToolchainConfigurationHostTests
{
    /// <summary>Reload preserves a malformed user pin and reports selection failure before inspecting the file.</summary>
    [Fact]
    public async Task ReloadBlocksInvalidPinBeforeRuntimeInspection()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.PathFor("runtime.dll");
        string pin = new string('A', 63) + "G";
        var storage = new ToolchainRuntimeConfigurationStorage(new LocalFileStore(), workspace.PathFor("toolchain-runtime.v1.json"));
        await storage.WriteAsync(new(1, "user", path, pin), TestContext.Current.CancellationToken);

        IToolchainRuntimeConfigurationSession session = await CompositionHostServices.Create(workspace.Root)
            .GetToolchainRuntimeConfigurationAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new ToolchainRuntimeSelection(ToolchainRuntimeSource.User, path, pin), session.Current.RequestedSelection);
        Assert.Null(session.Current.Selection);
        Assert.Equal(new ToolchainRuntimeConfigurationIssue("toolchain-runtime.selection.invalid",
            "User runtime selection requires an absolute path and a SHA-256 pin."), Assert.Single(session.Current.Issues));
    }

    /// <summary>Repeated consumers receive the same loaded session instead of independent configuration state.</summary>
    [Fact]
    public async Task HostPublishesOneSharedToolchainSession()
    {
        var session = new StubSession();
        CompositionHostServices host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(static (_, _) =>
                ValueTask.FromResult(new ExternalProcessorRuntimeEnvironment(
                    null, new StubReadiness(), 0))),
            loadPolicy: null,
            localStateDirectory: IsolatedLocalState.CreateDirectory(),
            toolchainConfiguration: session);

        IToolchainRuntimeConfigurationSession first = await host.GetToolchainRuntimeConfigurationAsync(
            TestContext.Current.CancellationToken);
        IToolchainRuntimeConfigurationSession second = await host.GetToolchainRuntimeConfigurationAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(session, first);
        Assert.Same(first, second);
        Assert.Equal(1, session.ReloadCount);
    }

    private sealed class StubSession : IToolchainRuntimeConfigurationSession
    {
        public ToolchainRuntimeConfigurationSnapshot Current { get; private set; } = new(
            0, ToolchainRuntimeConfigurationStatus.NotLoaded, null, null, []);
        internal int ReloadCount { get; private set; }
        public ValueTask<ToolchainRuntimeConfigurationOperationResult> ReloadAsync(CancellationToken cancellationToken)
        {
            ReloadCount++;
            var selection = new ToolchainRuntimeSelection(ToolchainRuntimeSource.Bundled);
            Current = new(1, ToolchainRuntimeConfigurationStatus.Current, selection, selection, []);
            return ValueTask.FromResult(new ToolchainRuntimeConfigurationOperationResult(Current, true, []));
        }
        public ValueTask<ToolchainRuntimeConfigurationOperationResult> SaveAsync(ToolchainRuntimeSelection selection, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
        public ValueTask<ToolchainRuntimeCandidateInspection> InspectAsync(string path, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
        public ValueTask<ToolchainRuntimeCandidateInspection> InspectBundledAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
        public ValueTask<IReadOnlyList<ToolchainRuntimeCandidateInspection>> DetectAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class StubReadiness : IRuntimeDependencyReadinessProvider
    {
        public ValueTask<RuntimeDependencyReadinessSnapshot> RefreshAsync(
            RuntimeDependencyReadinessRequest request,
            long generation,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
