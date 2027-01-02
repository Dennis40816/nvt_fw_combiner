using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using CoreProcess = Nvt.Core.Launcher.Transport.AnonymousPipeManagedApplicationProcess;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Supplies NFC protocol values to Core's managed application process owner.</summary>
public sealed class AnonymousPipeManagedApplicationProcess : IManagedApplicationProcess
{
    /// <summary>Environment key carrying the inherited client handle.</summary>
    public const string ReadyPipeHandleEnvironment = "NVT_FW_COMBINER_READY_PIPE_HANDLE";

    /// <summary>Environment key carrying the expected non-secret version.</summary>
    public const string ExpectedVersionEnvironment = "NVT_FW_COMBINER_EXPECTED_VERSION";

    private readonly CoreProcess _process;

    /// <summary>Creates a process adapter, optionally propagating an exact custom version-state path.</summary>
    public AnonymousPipeManagedApplicationProcess(string? statePath = null)
    {
        _process = new(CoreExperienceTranslation.Product, 128,
            Path.GetFullPath(statePath ?? JsonVersionManagerStateStore.GetDefaultPath()),
            InheritedManagedProcessLifetime.JobNamePrefix);
    }

    /// <inheritdoc />
    public ValueTask<ManagedProcessLifetimeStatus> GetLifetimeStatusAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        return _process.GetLifetimeStatusAsync(managedRoot, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedProcessStartResult> StartUntilReadyAsync(
        string managedRoot, ManagedAppVersion version, IManagedExecutableLaunchLease executableLease,
        TimeSpan readyDeadline, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(executableLease);
        return _process.StartUntilReadyAsync(managedRoot, version, executableLease, readyDeadline, cancellationToken);
    }
}

/// <summary>Consumes and clears the inherited one-use anonymous ready-pipe handle.</summary>
public sealed class InheritedPipeApplicationReadySignal : IApplicationReadySignal, IDisposable
{
    private readonly Nvt.Core.Launcher.Transport.InheritedPipeApplicationReadySignal _signal =
        new(InheritedManagedProcessLifetime.ProtocolNames);

    /// <inheritdoc />
    public ValueTask<ApplicationReadySignalOutcome> ReportReadyAsync(
        ManagedAppVersion version,
        CancellationToken cancellationToken)
    {
        return _signal.ReportReadyAsync(version, cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _signal.Dispose();
    }
}
