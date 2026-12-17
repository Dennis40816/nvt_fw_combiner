// Copyright (c) 2026 Dennis Liu. All rights reserved.

using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using S = Nvt.Core.Launcher.Setup;
using T = Nvt.Core.Launcher.Transport;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

internal static partial class CoreExperienceDependencies
{
    internal sealed class FirstInstallationPayloadSource(A.IManagedDistributionPayloadSource source)
        : S.IManagedDistributionPayloadSource
    {
        public async ValueTask<S.ManagedDistributionPayloadEntryAdmissionResult> AdmitEntryAsync(CancellationToken cancellationToken)
        {
            A.ManagedDistributionPayloadEntryAdmissionResult result = await source.AdmitEntryAsync(cancellationToken).ConfigureAwait(false);
            return new(ToCore(result.LauncherVersion), result.Bootstrap is { } bootstrap ? ToCore(bootstrap) : null,
                (S.ManagedDistributionPayloadIssue)result.Issue);
        }

        public async ValueTask<S.ManagedDistributionPayloadInspectionResult> InspectAsync(CancellationToken cancellationToken)
        {
            A.ManagedDistributionPayloadInspectionResult result = await source.InspectAsync(cancellationToken).ConfigureAwait(false);
            return new(result.Identity is { } identity ? ToCore(identity) : null, (S.ManagedDistributionPayloadIssue)result.Issue);
        }

        public async ValueTask<S.ManagedDistributionPayloadCaptureResult> CaptureExactAsync(
            S.ManagedDistributionPayloadIdentity expected, CancellationToken cancellationToken)
        {
            A.ManagedDistributionPayloadCaptureResult result = await source.CaptureExactAsync(ToNfc(expected), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned typed result transfers custody to Core.
            return new(result.Capture is { } capture ? new FirstInstallationPayloadCapture(capture) : null,
                (S.ManagedDistributionPayloadIssue)result.Issue);
#pragma warning restore CA2000
        }
    }

    internal sealed class FirstInstallationPayloadCapture(A.IManagedDistributionPayloadCapture source)
        : S.IManagedDistributionPayloadCapture
    {
        internal A.IManagedDistributionPayloadCapture Source { get; } = source;
        public S.ManagedDistributionPayloadIdentity Identity => ToCore(Source.Identity);

        public void Dispose()
        {
            Source.Dispose();
        }
    }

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
                managedRoot, statePathIdentity, ((FirstInstallationPayloadCapture)payload).Source,
                translation.ToNfc(candidate), translation.ToNfc(seed),
                progress is null ? null : new FirstInstallationProgress(progress), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned typed result transfers custody to Core.
            return new(result.Installation is { } installation ? new FirstInstallationPromoted(installation, translation) : null,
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

    internal sealed class FirstInstallationPromoted(A.IManagedPromotedFirstInstallation source, CoreExperienceTranslation translation)
        : S.IManagedPromotedFirstInstallation
    {
        public string ManagedRoot => source.ManagedRoot;
        public C.ManagedVersionAdmission Admission => translation.ToCore(source.Admission);

        public async ValueTask<S.ManagedFirstInstallationTransactionIssue> RecordBootstrapLaunchAsync(CancellationToken cancellationToken)
        {
            return (S.ManagedFirstInstallationTransactionIssue)await source.RecordBootstrapLaunchAsync(cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask<C.ManagedExecutableLaunchLeaseResult> AcquireBootstrapLaunchLeaseAsync(
            C.ManagedImmutableBootstrapIdentity expectedIdentity, CancellationToken cancellationToken)
        {
            A.ManagedExecutableLaunchLeaseResult result = await source.AcquireBootstrapLaunchLeaseAsync(
                ToNfc(expectedIdentity), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned typed result transfers custody to Core.
            return new(result.Lease is { } lease ? new ExecutableLease(lease) : null, (C.ManagedExecutableLaunchIssue)result.Issue);
#pragma warning restore CA2000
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

    internal sealed class FirstInstallationHandoff(A.IImmutableBootstrapLeaseHandoff source) : T.IImmutableBootstrapLeaseHandoff
    {
        public async ValueTask<T.ImmutableBootstrapStartResult> StartAsync(
            string managedRoot, C.ManagedImmutableBootstrapIdentity expectedIdentity,
            C.IManagedExecutableLaunchLease ownedLease, CancellationToken cancellationToken)
        {
            A.ImmutableBootstrapStartResult result = await source.StartAsync(managedRoot, ToNfc(expectedIdentity),
                ((ExecutableLease)ownedLease).Source, cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned typed result transfers custody to Core.
            return new(result.Launch is { } launch ? new FirstInstallationLaunch(launch) : null, (T.ImmutableBootstrapStartIssue)result.Issue);
#pragma warning restore CA2000
        }
    }

    internal sealed class FirstInstallationLaunch(A.IImmutableBootstrapLaunch source) : T.IImmutableBootstrapLaunch
    {
        public async ValueTask<T.ImmutableBootstrapAdmissionResult> WaitForAdmissionAsync(
            T.ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
        {
            A.ImmutableBootstrapAdmissionResult result = await source.WaitForAdmissionAsync(
                new(budget.RemainingOperation, budget.RemainingTotal), cancellationToken).ConfigureAwait(false);
            return new((T.ImmutableBootstrapAdmissionOutcome)result.Outcome, result.ExitCode, (T.ImmutableBootstrapExitIssue)result.ExitIssue);
        }

        public async ValueTask<T.ImmutableBootstrapCompletionResult> WaitForCompletionAsync(
            T.ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
        {
            A.ImmutableBootstrapCompletionResult result = await source.WaitForCompletionAsync(
                new(budget.RemainingOperation, budget.RemainingTotal), cancellationToken).ConfigureAwait(false);
            return new((T.ImmutableBootstrapCompletionOutcome)result.Outcome, result.ExitCode, (T.ImmutableBootstrapExitIssue)result.ExitIssue);
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }
}
