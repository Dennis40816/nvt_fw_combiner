// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Transport;
using S = Nvt.Core.Launcher.Setup;
using P = Nvt.Core.Launcher.Persistence;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Retains NFC's setup boundary while forwarding Core's first-install contracts.</summary>
public sealed class ManagedFirstInstallationExperience : IManagedFirstInstallationExperience
{
    private readonly S.ManagedFirstInstallationExperience _experience;

    /// <summary>Creates the Core flow with NFC's product adapters and existing startup port.</summary>
    public ManagedFirstInstallationExperience(
        string statePathIdentity, JsonVersionManagerStateStore stateStore,
        S.IManagedInstallationRootProbe rootProbe, S.IManagedDistributionPayloadSource payloadSource,
        IFreshInstallationCandidateSource candidateSource, IManagedFirstInstallationRootMaterializer rootMaterializer,
        IImmutableBootstrapLeaseHandoff handoff, TimeProvider? timeProvider = null)
        : this(statePathIdentity, stateStore, rootProbe, payloadSource, candidateSource, rootMaterializer,
            handoff, timeProvider, (timeout, token) => P.FileSystemVersionManagerWriteLease.TryAcquireAsync(
                statePathIdentity, timeout, token))
    {
    }

    internal ManagedFirstInstallationExperience(
        string statePathIdentity, IVersionManagerStateStore stateStore,
        S.IManagedInstallationRootProbe rootProbe, S.IManagedDistributionPayloadSource payloadSource,
        IFreshInstallationCandidateSource candidateSource, IManagedFirstInstallationRootMaterializer rootMaterializer,
        IImmutableBootstrapLeaseHandoff handoff, TimeProvider? timeProvider,
        Func<TimeSpan, CancellationToken, ValueTask<P.VersionManagerWriteLeaseResult>> acquireWriter)
    {
        _experience = new(statePathIdentity,
            new CoreExperienceDependencies.StateStore(stateStore, statePathIdentity, acquireWriter),
            rootProbe, payloadSource,
            candidateSource, rootMaterializer,
            handoff, timeProvider);
    }

    /// <summary>Prepares the immutable user-reviewed plan through Core.</summary>
    public ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        return _experience.PrepareAsync(managedRoot, cancellationToken);
    }

    /// <summary>Delegates revalidation, progress, lease ordering and launch results to Core.</summary>
    public ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
        ManagedFirstInstallationPlan plan, CancellationToken cancellationToken,
        IProgress<ManagedFirstInstallationProgress>? progress = null)
    {
        return _experience.InstallAndLaunchAsync(plan, progress, cancellationToken);
    }
}
