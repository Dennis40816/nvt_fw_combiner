using Nvt.Core.Launcher.Recovery;
using CoreProbe = Nvt.Core.Launcher.Recovery.FileSystemManagedSetupRecoveryProbe;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Projects Core's held marker observation through NFC's strict marker codec.</summary>
public sealed class FileSystemManagedSetupRecoveryProbe : IManagedSetupRecoveryProbe
{
    private readonly CoreProbe _probe = new(new CoreExperienceDependencies.SetupMarkerCodec(),
        ManagedSetupTransactionCodec.MaximumDocumentBytes, MaximumSetupDescriptorBytes);

    /// <inheritdoc />
    public async ValueTask<ManagedSetupRecoveryFact> ObserveAsync(
        string managedRoot, string statePathIdentity, CancellationToken cancellationToken)
    {
        return await _probe.ObserveAsync(managedRoot, statePathIdentity, cancellationToken).ConfigureAwait(false);
    }
}
