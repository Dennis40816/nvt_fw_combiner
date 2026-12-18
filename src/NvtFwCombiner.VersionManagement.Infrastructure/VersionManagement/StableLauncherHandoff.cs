using NvtFwCombiner.Application.VersionManagement;
using CoreHandoff = Nvt.Core.Launcher.Transport.StableLauncherHandoff;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;
using IManagedExecutableLaunchLease = Nvt.Core.Launcher.Contracts.IManagedExecutableLaunchLease;
using IStableLauncherHandoff = Nvt.Core.Launcher.Transport.IStableLauncherHandoff;
using StableLauncherStartResult = Nvt.Core.Launcher.Transport.StableLauncherStartResult;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Supplies NFC product values and inward ports to Core's stable Bootstrap handoff.</summary>
public sealed class StableLauncherHandoff :
    IStableLauncherHandoff,
    IImmutableBootstrapHandoff,
    IImmutableBootstrapLeaseHandoff
{
    private readonly CoreHandoff _handoff;

    /// <summary>Creates a launcher handoff for one exact managed root.</summary>
    /// <param name="managedRoot">Stable launcher-owned root.</param>
    /// <param name="statePath">Exact custom version-state path to propagate to Bootstrap.</param>
    /// <param name="expectedIdentity">Inherited exact Bootstrap authority, or null to disable restart.</param>
    public StableLauncherHandoff(
        string managedRoot,
        string? statePath = null,
        ManagedImmutableBootstrapIdentity? expectedIdentity = null)
    {
        // Refuse a relative root before the default state path is resolved.
        if (!Path.IsPathFullyQualified(managedRoot))
        {
            throw new ArgumentException("Managed root must be an absolute path.", nameof(managedRoot));
        }
        _handoff = new(Product, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, MaximumBootstrapIdentityCharacters,
            InheritedManagedProcessLifetime.JobNamePrefix, managedRoot,
            statePath ?? JsonVersionManagerStateStore.GetDefaultPath(),
            ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget,
            expectedIdentity is null ? null : ToCore(expectedIdentity));
    }

    /// <inheritdoc />
    public ValueTask<StableLauncherStartResult> TryStartLauncherAsync(CancellationToken cancellationToken)
    {
        return _handoff.TryStartLauncherAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<ImmutableBootstrapStartResult> StartAsync(
        string managedRoot, ManagedImmutableBootstrapIdentity expectedIdentity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);
        return ToNfc(await _handoff.StartAsync(managedRoot, ToCore(expectedIdentity), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<ImmutableBootstrapStartResult> StartAsync(
        string managedRoot, ManagedImmutableBootstrapIdentity expectedIdentity,
        IManagedExecutableLaunchLease ownedLease, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);
        ArgumentNullException.ThrowIfNull(ownedLease);
#pragma warning disable CA2000 // Core's handoff takes ownership of the lease adapter.
        return ToNfc(await _handoff.StartAsync(managedRoot, ToCore(expectedIdentity),
            ownedLease, cancellationToken).ConfigureAwait(false));
#pragma warning restore CA2000
    }
}
