using NvtFwCombiner.Application.VersionManagement;
using CoreProbe = Nvt.Core.Launcher.Recovery.FileSystemManagedProcessLifetimeProbe;
using CoreKind = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Observes existing managed lifetime authority without creating a lease or job.</summary>
public sealed class FileSystemManagedProcessLifetimeProbe : IManagedProcessLifetimeProbe
{
    private readonly CoreProbe _probe = new(InheritedManagedProcessLifetime.ProtocolNames, InheritedManagedProcessLifetime.JobNamePrefix);

    /// <inheritdoc />
    public async ValueTask<ManagedProcessLifetimeStatus> ObserveAsync(
        string statePath,
        ManagedProcessLifetimeKind kind,
        CancellationToken cancellationToken)
    {
        return (ManagedProcessLifetimeStatus)await _probe.ObserveAsync(statePath, (CoreKind)kind, cancellationToken)
            .ConfigureAwait(false);
    }
}
