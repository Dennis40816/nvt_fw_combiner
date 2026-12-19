using NvtFwCombiner.Application.VersionManagement;
using ManagedProcessLifetimeStatus = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeStatus;
using CoreProbe = Nvt.Core.Launcher.Recovery.FileSystemManagedProcessLifetimeProbe;
using CoreKind = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Observes existing managed lifetime authority without creating a lease or job.</summary>
public sealed class FileSystemManagedProcessLifetimeProbe : IManagedProcessLifetimeProbe
{
    private readonly CoreProbe _probe = new(InheritedManagedProcessLifetime.ProtocolNames, InheritedManagedProcessLifetime.JobNamePrefix);

    /// <inheritdoc />
    public ValueTask<ManagedProcessLifetimeStatus> ObserveAsync(
        string statePath,
        ManagedProcessLifetimeKind kind,
        CancellationToken cancellationToken)
    {
        return _probe.ObserveAsync(statePath, (CoreKind)kind, cancellationToken);
    }
}
