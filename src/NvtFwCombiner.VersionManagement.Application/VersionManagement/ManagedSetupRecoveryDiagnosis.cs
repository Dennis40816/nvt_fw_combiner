using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Coordination;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>
/// Read-only state port bound to the one exact state path used by recovery diagnosis.
/// </summary>
public interface IManagedSetupRecoveryStateReader : IVersionManagerStateReader
{
    /// <summary>Gets the exact absolute state-file identity read by this adapter.</summary>
    string StatePathIdentity { get; }
}

/// <summary>Read-only observation of one managed process role's lifetime authority.</summary>
public interface IManagedProcessLifetimeProbe
{
    /// <summary>Observes one exact role without acquiring or creating lifetime authority.</summary>
    ValueTask<ManagedProcessLifetimeStatus> ObserveAsync(
        string statePath,
        ManagedProcessLifetimeKind kind,
        CancellationToken cancellationToken);
}
