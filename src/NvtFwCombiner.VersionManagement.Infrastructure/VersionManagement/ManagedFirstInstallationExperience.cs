// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Persistence;
using S = Nvt.Core.Launcher.Setup;
using P = Nvt.Core.Launcher.Persistence;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Retains NFC's setup ports and values while Core owns first installation.</summary>
public sealed class ManagedFirstInstallationExperience : IManagedFirstInstallationExperience
{
    private readonly CoreExperienceTranslation _translation = new();
    private readonly S.ManagedFirstInstallationExperience _experience;

    /// <summary>Creates the Core flow with NFC's product adapters and existing startup port.</summary>
    public ManagedFirstInstallationExperience(
        string statePathIdentity, JsonVersionManagerStateStore stateStore,
        IManagedInstallationRootProbe rootProbe, IManagedDistributionPayloadSource payloadSource,
        IFreshInstallationCandidateSource candidateSource, IManagedFirstInstallationRootMaterializer rootMaterializer,
        IImmutableBootstrapLeaseHandoff handoff, TimeProvider? timeProvider = null)
        : this(statePathIdentity, stateStore, rootProbe, payloadSource, candidateSource, rootMaterializer,
            handoff, timeProvider, (timeout, token) => P.FileSystemVersionManagerWriteLease.TryAcquireAsync(
                statePathIdentity, timeout, token))
    {
    }

    internal ManagedFirstInstallationExperience(
        string statePathIdentity, IVersionManagerStateStore stateStore,
        IManagedInstallationRootProbe rootProbe, IManagedDistributionPayloadSource payloadSource,
        IFreshInstallationCandidateSource candidateSource, IManagedFirstInstallationRootMaterializer rootMaterializer,
        IImmutableBootstrapLeaseHandoff handoff, TimeProvider? timeProvider,
        Func<TimeSpan, CancellationToken, ValueTask<P.VersionManagerWriteLeaseResult>> acquireWriter)
    {
        _experience = new(statePathIdentity,
            new CoreExperienceDependencies.StateStore(stateStore, statePathIdentity, acquireWriter),
            new CoreExperienceDependencies.RecoveryRootProbe(rootProbe),
            new CoreExperienceDependencies.FirstInstallationPayloadSource(payloadSource),
            new CoreExperienceDependencies.FirstInstallationCandidateSource(candidateSource, _translation),
            new CoreExperienceDependencies.FirstInstallationMaterializer(rootMaterializer, _translation),
            new CoreExperienceDependencies.FirstInstallationHandoff(handoff), timeProvider);
    }

    /// <summary>Prepares the immutable user-reviewed plan through Core.</summary>
    public async ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        S.ManagedFirstInstallationPlanResult result = await _experience.PrepareAsync(
            managedRoot, cancellationToken).ConfigureAwait(false);
        return new(result.Plan is { } plan
                ? new(plan, plan.ManagedRoot, plan.StatePathIdentity,
                    ToNfc(plan.Payload), _translation.ToNfc(plan.Candidate)) : null,
            (ManagedFirstInstallationOutcome)result.Outcome);
    }

    /// <summary>Delegates revalidation, progress, lease ordering and launch results to Core.</summary>
    public async ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
        ManagedFirstInstallationPlan plan, CancellationToken cancellationToken,
        IProgress<ManagedFirstInstallationProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        S.ManagedFirstInstallationResult result = await _experience.InstallAndLaunchAsync(
            (S.ManagedFirstInstallationPlan)plan.Preparation,
            progress is null ? null : new CoreExperienceDependencies.SetupProgress(progress),
            cancellationToken).ConfigureAwait(false);
        return new((ManagedFirstInstallationOutcome)result.Outcome, result.ManagedRoot, result.Version,
            result.LaunchFailure is { } failure
                ? new((ManagedFirstInstallationLaunchStage)failure.Stage,
                    (ManagedFirstInstallationLaunchIssue)failure.Issue, failure.ExitCode)
                : null);
    }
}
