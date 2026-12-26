using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using CoreHandoff = Nvt.Core.Launcher.Transport.StableLauncherHandoff;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Supplies NFC product values and inward ports to Core's stable Bootstrap handoff.</summary>
public sealed class StableLauncherHandoff :
    IStableLauncherHandoff,
    IImmutableBootstrapHandoff,
    IImmutableBootstrapLeaseHandoff
{
    private readonly CoreHandoff _handoff;
    private readonly string _statePath;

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
        _statePath = statePath ?? JsonVersionManagerStateStore.GetDefaultPath();
        _handoff = new(Product, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, MaximumBootstrapIdentityCharacters,
            InheritedManagedProcessLifetime.JobNamePrefix, managedRoot,
            _statePath,
            ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget,
            expectedIdentity);
    }

    /// <inheritdoc />
    public ValueTask<StableLauncherStartResult> TryStartLauncherAsync(CancellationToken cancellationToken)
    {
        return _handoff.TryStartLauncherAsync(cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ImmutableBootstrapStartResult> StartAsync(
        string managedRoot, ManagedImmutableBootstrapIdentity expectedIdentity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);
        return _handoff.StartAsync(managedRoot, expectedIdentity, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ImmutableBootstrapStartResult> StartAsync(
        string managedRoot, ManagedImmutableBootstrapIdentity expectedIdentity,
        IManagedExecutableLaunchLease ownedLease, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expectedIdentity);
        ArgumentNullException.ThrowIfNull(ownedLease);
        CoreHandoff handoff;
        try
        {
            handoff = new StableLauncherHandoff(managedRoot, _statePath)._handoff;
        }
        catch (ArgumentException)
        {
            // Core must consume the lease and return its typed refusal for an invalid root.
            handoff = _handoff;
        }
        return handoff.StartAsync(managedRoot, expectedIdentity, ownedLease, cancellationToken);
    }
}
