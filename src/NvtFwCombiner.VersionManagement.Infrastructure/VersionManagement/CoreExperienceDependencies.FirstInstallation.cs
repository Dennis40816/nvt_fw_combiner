// Copyright (c) 2026 Dennis Liu. All rights reserved.

using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using S = Nvt.Core.Launcher.Setup;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal static partial class CoreExperienceDependencies
{
    internal sealed class FirstInstallationCandidateSource(A.IFreshInstallationCandidateSource source, CoreExperienceTranslation translation)
        : S.IFreshInstallationCandidateSource
    {
        public async ValueTask<S.FreshInstallationCandidateResult> InspectFreshInstallationAsync(CancellationToken cancellationToken)
        {
            A.FreshInstallationCandidateResult result = await source.InspectFreshInstallationAsync(cancellationToken).ConfigureAwait(false);
            return new(result.Candidate is { } candidate ? translation.ToCore(candidate) : null, (S.FreshInstallationCandidateIssue)result.Issue);
        }

        public async ValueTask<S.FreshInstallationCandidateResult> ReverifyFreshInstallationAsync(
            S.FreshInstallationCandidate expected, CancellationToken cancellationToken)
        {
            A.FreshInstallationCandidateResult result = await source.ReverifyFreshInstallationAsync(
                translation.ToNfc(expected), cancellationToken).ConfigureAwait(false);
            return new(result.Candidate is { } candidate ? translation.ToCore(candidate) : null, (S.FreshInstallationCandidateIssue)result.Issue);
        }
    }

    internal sealed class FirstInstallationMaterializer(A.IManagedFirstInstallationRootMaterializer source, CoreExperienceTranslation translation)
        : S.IManagedFirstInstallationRootMaterializer
    {
        public async ValueTask<S.ManagedFirstInstallationMaterializationIssue> AdmitDestinationAsync(
            string managedRoot, CancellationToken cancellationToken)
        {
            return (S.ManagedFirstInstallationMaterializationIssue)await source.AdmitDestinationAsync(managedRoot, cancellationToken).ConfigureAwait(false);
        }

        public ValueTask<S.ManagedFirstInstallationMaterializationResult> MaterializeAsync(
            string managedRoot, string statePathIdentity, S.IManagedDistributionPayloadCapture payload,
            S.FreshInstallationCandidate candidate, M.VersionManagerState seed, CancellationToken cancellationToken)
        {
            return MaterializeAsync(managedRoot, statePathIdentity, payload, candidate, seed, null, cancellationToken);
        }

        public async ValueTask<S.ManagedFirstInstallationMaterializationResult> MaterializeAsync(
            string managedRoot, string statePathIdentity, S.IManagedDistributionPayloadCapture payload,
            S.FreshInstallationCandidate candidate, M.VersionManagerState seed,
            IProgress<S.ManagedFirstInstallationProgress>? progress, CancellationToken cancellationToken)
        {
            A.ManagedFirstInstallationMaterializationResult result = await source.MaterializeAsync(
                managedRoot, statePathIdentity, payload,
                translation.ToNfc(candidate), seed,
                progress is null ? null : new FirstInstallationProgress(progress), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned typed result transfers custody to Core.
            return new(result.Installation is { } installation ? new FirstInstallationPromoted(installation) : null,
                (S.ManagedFirstInstallationMaterializationIssue)result.Issue);
#pragma warning restore CA2000
        }
    }

    internal sealed class FirstInstallationProgress(IProgress<S.ManagedFirstInstallationProgress> source)
        : IProgress<A.ManagedFirstInstallationProgress>
    {
        public void Report(A.ManagedFirstInstallationProgress value)
        {
            source.Report(new((S.ManagedFirstInstallationProgressStage)value.Stage, value.CompletedWork, value.TotalWork));
        }
    }

    internal sealed class FirstInstallationPromoted(A.IManagedPromotedFirstInstallation source)
        : S.IManagedPromotedFirstInstallation
    {
        public string ManagedRoot => source.ManagedRoot;
        public C.ManagedVersionAdmission Admission => source.Admission;

        public async ValueTask<S.ManagedFirstInstallationTransactionIssue> RecordBootstrapLaunchAsync(CancellationToken cancellationToken)
        {
            return (S.ManagedFirstInstallationTransactionIssue)await source.RecordBootstrapLaunchAsync(cancellationToken).ConfigureAwait(false);
        }

        public ValueTask<C.ManagedExecutableLaunchLeaseResult> AcquireBootstrapLaunchLeaseAsync(
            C.ManagedImmutableBootstrapIdentity expectedIdentity, CancellationToken cancellationToken)
        {
            return source.AcquireBootstrapLaunchLeaseAsync(expectedIdentity, cancellationToken);
        }

        public async ValueTask<S.ManagedFirstInstallationTransactionIssue> CompleteAsync(CancellationToken cancellationToken)
        {
            return (S.ManagedFirstInstallationTransactionIssue)await source.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }
}
