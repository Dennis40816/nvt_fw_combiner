using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

internal sealed class CompositionOutputNamingExperience : ICompositionOutputNaming
{
    private readonly ICanonicalCapabilityQuery _catalog;
    private readonly ICompositionArtifactIdentityPolicy _artifactIdentityPolicy;
    private readonly ICompositionOutputBundleDestinationValidator _bundleDestinationValidator;
    private readonly ISystemClock _clock;
    private readonly Func<ActiveSessionSnapshot, IVendorOptionsSession>? _createVendorOptions;
    private readonly Func<ActiveSessionSnapshot, CompositionOutputPreparation, (string? FileName, CompositionRefusal? Refusal)> _resolveTpFirmwareName;
    private readonly Func<ActiveSessionSnapshot, CancellationToken,
        ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)>>? _assessFormat;

    internal CompositionOutputNamingExperience(
        ICanonicalCapabilityQuery catalog,
        ISystemClock clock,
        ICompositionArtifactIdentityPolicy artifactIdentityPolicy,
        ICompositionOutputBundleDestinationValidator bundleDestinationValidator,
        Func<ActiveSessionSnapshot, CompositionOutputPreparation, (string? FileName, CompositionRefusal? Refusal)> resolveTpFirmwareName,
        Func<ActiveSessionSnapshot, CancellationToken,
            ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)>>? assessFormat = null,
        Func<ActiveSessionSnapshot, IVendorOptionsSession>? createVendorOptions = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _resolveTpFirmwareName = resolveTpFirmwareName ?? throw new ArgumentNullException(nameof(resolveTpFirmwareName));
        _artifactIdentityPolicy = artifactIdentityPolicy ??
            throw new ArgumentNullException(nameof(artifactIdentityPolicy));
        _bundleDestinationValidator = bundleDestinationValidator ??
            throw new ArgumentNullException(nameof(bundleDestinationValidator));
        _assessFormat = assessFormat;
        _createVendorOptions = createVendorOptions;
    }

    public CompositionOutputPreparation ResolveAcceptedOutput(
        ActiveSessionSnapshot acceptedSession,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null)
    {
        ArgumentNullException.ThrowIfNull(acceptedSession);
        ResolvedCapability currentCapability = RequireCurrentCapability(acceptedSession);
        TopologySelection? topology = StringComparer.Ordinal.Equals(
                acceptedSession.WorkflowId,
                ExperienceIds.AbMerge)
            ? CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(
                currentCapability)
            : null;
        DateTimeOffset resolvedAtUtc = _clock.UtcNow;
        CompositionOutputPreparation preparation = AcceptedSessionOutputNameResolver.Resolve(
            acceptedSession,
            currentCapability,
            resolvedAtUtc,
            topology,
            ctrlRamVersionEdit,
            _clock.ToLocalTime(resolvedAtUtc));
        (string? tpFirmwareFileName, CompositionRefusal? refusal) = _resolveTpFirmwareName(acceptedSession, preparation);
        return preparation with
        {
            RequiredOutputs = tpFirmwareFileName is null ? [] : [PreparedOutput.TpFirmware(tpFirmwareFileName)],
            Refusal = refusal,
        };
    }

    public (CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal) ResolveAcceptedBundleProposal(
        ActiveSessionSnapshot acceptedSession,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null)
    {
        CompositionOutputPreparation outputPreparation = ResolveAcceptedOutput(
            acceptedSession,
            ctrlRamVersionEdit);
        return outputPreparation.Refusal is { } refusal
            ? (null, refusal)
            : (CompositionOutputBundleProposer.Create(
                acceptedSession,
                outputPreparation,
                _artifactIdentityPolicy, vendorOptions: _createVendorOptions?.Invoke(acceptedSession)), null);
    }

    public CompositionOutputBundleDestinationValidation ValidateBundleDestination(
        CompositionOutputBundleIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        return _bundleDestinationValidator.Validate(intent);
    }

    public CompositionOutputBundleValidationIssue? ValidateName(string value)
    {
        return _bundleDestinationValidator.ValidateName(value);
    }

    public async ValueTask<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> PrepareBundleProposalAsync(
        ActiveSessionSnapshot acceptedSession, CancellationToken cancellationToken,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null)
    {
        (AbMergeFormatSelection? format, IReadOnlyList<CompositionIssue> formatIssues) =
            await CaptureFormatAsync(acceptedSession, cancellationToken).ConfigureAwait(false);
        if (formatIssues.Count != 0)
        {
            return (null, new CompositionRefusal(formatIssues));
        }

        CompositionOutputPreparation outputPreparation = ResolveAcceptedOutput(acceptedSession, ctrlRamVersionEdit);
        return outputPreparation.Refusal is { } refusal
            ? (null, refusal)
            : (CompositionOutputBundleProposer.Create(acceptedSession, outputPreparation, _artifactIdentityPolicy,
                (format, null), _createVendorOptions?.Invoke(acceptedSession)), null);
    }

    public async ValueTask<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> PrepareBundleProposalAsync(
        ActiveSessionSnapshot acceptedSession, CompositionOutputPreparation outputPreparation,
        CompositionIssueSnapshot issues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acceptedSession);
        ArgumentNullException.ThrowIfNull(outputPreparation);
        ArgumentNullException.ThrowIfNull(issues);
        cancellationToken.ThrowIfCancellationRequested();
        CompositionIssueSnapshotIdentity expected = new(acceptedSession.WorkflowId,
            acceptedSession.SelectedRouteId, acceptedSession.AuthoringRevision,
            acceptedSession.ResolutionToken, CompositionIssueStage.Authoring);
        if (issues.Identity != expected)
        {
            throw new ArgumentException("Confirmation issues must match the accepted authoring scope.", nameof(issues));
        }
        if (!CompositionIssueSnapshotProjector.MatchesNamingScope(expected, outputPreparation.OutputName))
        {
            throw new ArgumentException("The output preparation must match the accepted authoring scope.", nameof(outputPreparation));
        }
        HashSet<CompositionIssue> namingIssues = new(outputPreparation.OutputName.Issues, ReferenceEqualityComparer.Instance);
        IEnumerable<CompositionIssue> published = issues.Occurrences.SelectMany(static occurrence => occurrence.References)
            .Select(static reference => reference.Detail).OfType<CompositionIssueNamingDetail>()
            .Select(static detail => detail.Issue);
        if (!namingIssues.SetEquals(published))
        {
            throw new ArgumentException("Confirmation issues must retain this preparation's exact naming issues.", nameof(issues));
        }

        (AbMergeFormatSelection? format, IReadOnlyList<CompositionIssue> formatIssues) =
            await CaptureFormatAsync(acceptedSession, cancellationToken).ConfigureAwait(false);
        if (formatIssues.Count != 0)
        {
            return (null, new CompositionRefusal(formatIssues));
        }

        _ = RequireCurrentCapability(acceptedSession);
        return outputPreparation.Refusal is { } refusal
            ? (null, refusal)
            : (CompositionOutputBundleProposer.Create(acceptedSession, outputPreparation, _artifactIdentityPolicy,
                (format, issues), _createVendorOptions?.Invoke(acceptedSession)), null);
    }

    public async ValueTask<bool> IsProposalCurrentAsync(CompositionOutputBundleProposal proposal,
        CompositionIssueSnapshot currentIssues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(currentIssues);
        cancellationToken.ThrowIfCancellationRequested();
        return ReferenceEquals(proposal.Confirmation?.IssueSnapshot, currentIssues) &&
            await IsProposalCurrentAsync(proposal, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask<bool> IsProposalCurrentAsync(CompositionOutputBundleProposal proposal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        cancellationToken.ThrowIfCancellationRequested();
        if (proposal.ConfirmationSession is not { ExactCapability: { } capability } session ||
            _catalog.ResolveCurrentCompilation(capability.CompiledComposition, capability) is null) { return false; }
        if (session.WorkflowId != ExperienceIds.AbMerge) { return true; }
        if (_assessFormat is null) { return false; }
        (AbMergeFormatSelection? current, IReadOnlyList<CompositionIssue> issues) =
            await _assessFormat(session, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        CompositionOutputFormatSummary? captured = proposal.Confirmation?.Format;
        return issues.Count == 0 && (current is null ? captured is null : captured is not null &&
            current.FormatId == captured.FormatId && current.DisplayName == captured.DisplayName &&
            current.ConfigurationSourceSha256 == captured.ConfigurationSourceSha256);
    }

    private ResolvedCapability RequireCurrentCapability(ActiveSessionSnapshot acceptedSession)
    {
        ResolvedCapability acceptedCapability = acceptedSession.ExactCapability ??
            throw new InvalidOperationException(
                "Output naming requires one exact accepted capability.");
        return _catalog.ResolveCurrentCompilation(
                acceptedCapability.CompiledComposition,
                acceptedCapability) ??
            throw new InvalidOperationException(
                "Output naming requires the current accepted capability publication.");
    }

    private async ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)> CaptureFormatAsync(
        ActiveSessionSnapshot session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(session);
        if (session.WorkflowId != ExperienceIds.AbMerge) { return (null, []); }
        if (_assessFormat is null) { throw new InvalidOperationException("AB confirmation requires the canonical format assessor."); }
        (AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues) assessment =
            await _assessFormat(session, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return assessment;
    }

    public ValueTask<CompositionOutputPreparation> PrepareAutomaticOutputAsync(
        ActiveSessionSnapshot acceptedSession,
        CancellationToken cancellationToken)
    {
        return cancellationToken.IsCancellationRequested
            ? ValueTask.FromCanceled<CompositionOutputPreparation>(cancellationToken)
            : ValueTask.FromResult(ResolveAcceptedOutput(acceptedSession));
    }
}
