using System.ComponentModel;
using System.Diagnostics;
using NvtFwCombiner.Application.VersionManagement;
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
    public async ValueTask<ManagedProcessLifetimeStatus> GetLifetimeStatusAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        return (ManagedProcessLifetimeStatus)await _process.GetLifetimeStatusAsync(
            managedRoot, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedProcessStartResult> StartUntilReadyAsync(
        string managedRoot, ManagedAppVersion version, IManagedExecutableLaunchLease executableLease,
        TimeSpan readyDeadline, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(executableLease);
#pragma warning disable CA2000 // The caller owns the lease; Core only borrows this disposable projection through startup.
        Nvt.Core.Launcher.Coordination.ManagedProcessStartResult result = await _process.StartUntilReadyAsync(
            managedRoot, CoreExperienceTranslation.ToCore(version),
            new CoreExperienceDependencies.ExecutableLease(executableLease), readyDeadline, cancellationToken)
            .ConfigureAwait(false);
#pragma warning restore CA2000
        return new((ManagedProcessStartOutcome)result.Outcome, result.ExitCode);
    }
}

internal readonly record struct ManagedProcessTerminationResult(bool IsExitConfirmed, int? ExitCode)
{
    internal static ManagedProcessTerminationResult Unconfirmed => new(false, null);
}

internal interface IManagedProcessTermination
{
    ManagedProcessTerminationResult ConfirmExited(Process process);
}

internal interface IManagedProcessTerminationOperations
{
    bool HasExited(Process process);
    void Kill(Process process);
    bool WaitForExit(Process process, TimeSpan timeout);
    int GetExitCode(Process process);
}

internal sealed class ManagedProcessTermination : IManagedProcessTermination
{
    internal static readonly TimeSpan DefaultWaitTimeout = TimeSpan.FromSeconds(5);

    private readonly IManagedProcessTerminationOperations _operations;
    private readonly TimeSpan _waitTimeout;

    internal static ManagedProcessTermination Instance { get; } = new(new ProcessTerminationOperations());

    internal ManagedProcessTermination(
        IManagedProcessTerminationOperations operations,
        TimeSpan? waitTimeout = null)
    {
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        _waitTimeout = waitTimeout ?? DefaultWaitTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(_waitTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            _waitTimeout,
            TimeSpan.FromMilliseconds(int.MaxValue));
    }

    public ManagedProcessTerminationResult ConfirmExited(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        try
        {
            if (_operations.HasExited(process))
            {
                return new(true, _operations.GetExitCode(process));
            }
        }
        catch (Exception exception) when (IsTerminationUncertainty(exception))
        {
            return ManagedProcessTerminationResult.Unconfirmed;
        }

        try
        {
            _operations.Kill(process);
        }
        catch (Exception exception) when (IsTerminationUncertainty(exception))
        {
            return ManagedProcessTerminationResult.Unconfirmed;
        }

        try
        {
            return _operations.WaitForExit(process, _waitTimeout) && _operations.HasExited(process)
                ? new(true, _operations.GetExitCode(process))
                : ManagedProcessTerminationResult.Unconfirmed;
        }
        catch (Exception exception) when (IsTerminationUncertainty(exception))
        {
            return ManagedProcessTerminationResult.Unconfirmed;
        }
    }

    private static bool IsTerminationUncertainty(Exception exception)
    {
        return exception is AggregateException or InvalidOperationException or Win32Exception;
    }

    private sealed class ProcessTerminationOperations : IManagedProcessTerminationOperations
    {
        public bool HasExited(Process process)
        {
            return process.HasExited;
        }

        public void Kill(Process process)
        {
            process.Kill(entireProcessTree: true);
        }

        public bool WaitForExit(Process process, TimeSpan timeout)
        {
            return process.WaitForExit(checked((int)Math.Ceiling(timeout.TotalMilliseconds)));
        }

        public int GetExitCode(Process process)
        {
            return process.ExitCode;
        }
    }
}

/// <summary>Consumes and clears the inherited one-use anonymous ready-pipe handle.</summary>
public sealed class InheritedPipeApplicationReadySignal : IApplicationReadySignal, IDisposable
{
    private readonly Nvt.Core.Launcher.Transport.InheritedPipeApplicationReadySignal _signal =
        new(InheritedManagedProcessLifetime.ProtocolNames);

    /// <inheritdoc />
    public async ValueTask<ApplicationReadySignalOutcome> ReportReadyAsync(
        ManagedAppVersion version,
        CancellationToken cancellationToken)
    {
        Nvt.Core.Launcher.Contracts.ManagedAppVersion expected =
            CoreExperienceTranslation.ToCore(version);
        return (ApplicationReadySignalOutcome)await _signal.ReportReadyAsync(expected, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _signal.Dispose();
    }
}
