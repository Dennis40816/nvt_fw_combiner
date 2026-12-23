using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>
/// Immutable headless projection of prerequisite readiness and selected-artifact
/// inspection health for one compiler-owned input slot.
/// </summary>
public sealed class AuthoringInputSlotStatus
{
    private readonly CapabilityRouteIdentity _identity;
    private readonly CompiledInputArtifactInspectionAdvisory[] _inspectionAdvisories;

    internal AuthoringInputSlotStatus(
        CapabilityRouteIdentity identity,
        ResolutionToken resolutionToken,
        AuthoringRevision authoringRevision,
        string capabilityFingerprint,
        string? compilationFingerprint,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId,
        AuthoringSlotLifecycle? inspectionLifecycle,
        FileStamp? fileStamp,
        CompiledInputArtifactInspectionResult? inspection,
        string? selectedPathHint = null,
        CompiledInputArtifactObservationResult? observation = null,
        ReadOnlyMemory<byte>? acceptedBytes = null,
        (string IssueCode, CompiledInputArtifactInspectionNextAction NextAction)?
            preContentIssue = null,
        SelectedFileContentInspection? capturedSource = null,
        CapabilityActionBlocker? configurationBlocker = null,
        IEnumerable<AuthoringTpSvnObservation>? tpSvnObservations = null,
        IEnumerable<CompiledInputArtifactInspectionFinding>? preCompilationFindings = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(selectionReadiness);
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityFingerprint);
        if (inspectionLifecycle is not null && compilationFingerprint is null)
        {
            throw new ArgumentException(
                "Selected-artifact inspection health requires one exact compilation fingerprint.",
                nameof(compilationFingerprint));
        }
        _identity = identity;
        ResolutionToken = resolutionToken;
        AuthoringRevision = authoringRevision;
        CapabilityFingerprint = capabilityFingerprint;
        CompilationFingerprint = compilationFingerprint;
        SelectionReadiness = selectionReadiness;
        AddressSpaceId = addressSpaceId;
        SelectedPathHint = selectedPathHint;
        InspectionLifecycle = inspectionLifecycle;
        FileStamp = fileStamp;
        Inspection = inspection;
        AcceptedByteArray = acceptedBytes?.ToArray();
        if (capturedSource is not null &&
            (capturedSource.AcceptedBytes is null || capturedSource.FileStamp != fileStamp ||
             compilationFingerprint is not null || inspectionLifecycle is not null || acceptedBytes is not null ||
             selectionReadiness.Readiness != ResolvedChildReadiness.Blocked || string.IsNullOrWhiteSpace(selectedPathHint)))
        {
            throw new ArgumentException("A source capture requires a matching stable-read stamp and blocked non-executable declaration.", nameof(capturedSource));
        }
        CapturedSource = capturedSource;
        if (configurationBlocker is not null &&
            (configurationBlocker.Dimension != CapabilityReadinessDimension.Configuration ||
             selectionReadiness.Readiness != ResolvedChildReadiness.Blocked ||
             compilationFingerprint is not null || acceptedBytes is not null))
        {
            throw new ArgumentException("A configuration prerequisite cannot grant executable input admission.", nameof(configurationBlocker));
        }
        ConfigurationBlocker = configurationBlocker;
        Observation = observation ?? CompiledInputArtifactObservationResult.Empty;
        _inspectionAdvisories =
        [
            .. Observation.Advisories.OrderBy(
                static advisory => advisory.IssueCode,
                StringComparer.Ordinal),
        ];
        InspectionAdvisories = Array.AsReadOnly(_inspectionAdvisories);
        if (preContentIssue is { } issue &&
            (string.IsNullOrWhiteSpace(issue.IssueCode) ||
                issue.NextAction == CompiledInputArtifactInspectionNextAction.None ||
                inspectionLifecycle != AuthoringSlotLifecycle.Error ||
                    inspection is not null ||
                    fileStamp is not null ||
                    acceptedBytes is not null ||
                    string.IsNullOrWhiteSpace(selectedPathHint)))
        {
            throw new ArgumentException(
                "A typed pre-content terminal error requires Error health, one selected path, and no accepted content.",
                nameof(preContentIssue));
        }
        if (_inspectionAdvisories.Length > 0 &&
            (inspectionLifecycle != AuthoringSlotLifecycle.Warning ||
                inspection is null ||
                inspection.BlocksBuild))
        {
            throw new ArgumentException(
                "Non-blocking inspection advisories require terminal Warning health.",
                nameof(observation));
        }
        InspectionIssueCode = _inspectionAdvisories.FirstOrDefault()?.IssueCode ??
            inspection?.IssueCode ?? preContentIssue?.IssueCode ??
            (inspectionLifecycle == AuthoringSlotLifecycle.Error && fileStamp is null
                ? InputArtifactInspectionIssueCodes.SourceUnreadable
                : null);
        InspectionNextAction = preContentIssue?.NextAction ??
            (inspectionLifecycle == AuthoringSlotLifecycle.Error && inspection is null
                ? CompiledInputArtifactInspectionNextAction.SelectReadableInput
                : _inspectionAdvisories.FirstOrDefault()?.NextAction ??
                    inspection?.NextAction ?? CompiledInputArtifactInspectionNextAction.None);
        InspectionFindings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>([.. CreateInspectionFindings(), .. preCompilationFindings ?? []]);
        TpSvnObservations = Array.AsReadOnly<AuthoringTpSvnObservation>([.. tpSvnObservations ?? []]);
    }

    private CompiledInputArtifactInspectionFinding[] CreateInspectionFindings()
    {
        List<CompiledInputArtifactInspectionFinding> findings =
        [
            .. (Inspection?.Findings ?? []).Select(finding => finding with
            {
                Identity = finding.Identity with { SlotId = SlotId },
            }),
        ];
        if (Inspection is null && InspectionLifecycle == AuthoringSlotLifecycle.Error &&
            InspectionIssueCode is { } code)
        {
            findings.Add(new CompiledInputArtifactInspectionFinding(
                new CompiledInputArtifactFindingIdentity(SlotId, AddressSpaceId, code, null, SlotId),
                CompositionIssueSeverity.Error, InspectionNextAction, null));
        }
        findings.AddRange(InspectionAdvisories.Select(advisory => new CompiledInputArtifactInspectionFinding(
            new CompiledInputArtifactFindingIdentity(SlotId, AddressSpaceId, advisory.IssueCode, null, SlotId),
            CompositionIssueSeverity.Warning, advisory.NextAction, null)));
        return [.. findings];
    }

    /// <summary>Rebinds one typed result to an equivalent exact capability and revision.</summary>
    internal AuthoringInputSlotStatus RebindEquivalentCapability(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision)
    {
        ArgumentNullException.ThrowIfNull(capability);
        return InspectionLifecycle is { } lifecycle && CompilationFingerprint is not null && SelectedPathHint is not null
            ? new AuthoringInputSlotStatus(
                capability.Identity,
                capability.ResolutionToken,
                authoringRevision,
                capability.CapabilityFingerprint,
                capability.CompiledComposition.CompilationFingerprint,
                SelectionReadiness,
                AddressSpaceId,
                lifecycle,
                FileStamp,
                Inspection,
                SelectedPathHint,
                Observation,
                acceptedBytes: null,
                PreContentIssue,
                tpSvnObservations: TpSvnObservations)
            {
                AcceptedByteArray = AcceptedByteArray,
            }
            : throw new InvalidOperationException(
                "Only one terminal exact inspection may be rebound for session adoption.");
    }

    internal AuthoringInputSlotStatus WithTpSvnObservations(
        IEnumerable<AuthoringTpSvnObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        return new AuthoringInputSlotStatus(
            _identity, ResolutionToken, AuthoringRevision,
            CapabilityFingerprint, CompilationFingerprint, SelectionReadiness, AddressSpaceId,
            InspectionLifecycle, FileStamp, Inspection, SelectedPathHint, Observation,
            acceptedBytes: null, preContentIssue: PreContentIssue, capturedSource: CapturedSource,
            configurationBlocker: ConfigurationBlocker, tpSvnObservations: observations,
            preCompilationFindings: InspectionFindings.Skip(CreateInspectionFindings().Length))
        {
            AcceptedByteArray = this.AcceptedByteArray,
        };
    }

    private (string, CompiledInputArtifactInspectionNextAction)? PreContentIssue =>
        InspectionLifecycle == AuthoringSlotLifecycle.Error && Inspection is null &&
        FileStamp is null && AcceptedByteArray is null
            ? (InspectionIssueCode ?? InputArtifactInspectionIssueCodes.SourceUnreadable, InspectionNextAction)
            : null;

    /// <summary>Stable-read source retained for reinspection, not firmware admission or executable accepted bytes.</summary>
    internal SelectedFileContentInspection? CapturedSource { get; }

    /// <summary>Shared workflow prerequisite, independent of selected firmware health.</summary>
    public CapabilityActionBlocker? ConfigurationBlocker { get; }

    /// <summary>Canonical workflow owning this slot.</summary>
    public string WorkflowId => _identity.WorkflowId;

    /// <summary>Exact selected route identity.</summary>
    public string RouteId => _identity.RouteId;

    /// <summary>Catalog publication that owns this projection.</summary>
    public ResolutionToken ResolutionToken { get; }

    /// <summary>Authoring-input revision that owns this projection.</summary>
    public AuthoringRevision AuthoringRevision { get; }

    /// <summary>Reviewed capability-definition identity.</summary>
    public string CapabilityFingerprint { get; }

    /// <summary>Exact compiled-composition identity, or null while a prerequisite prevents compilation.</summary>
    public string? CompilationFingerprint { get; }

    /// <summary>Whether this status was published for the session's workflow and exact publication.</summary>
    internal bool BelongsTo(ActiveSessionSnapshot session)
    {
        return WorkflowId == session.WorkflowId && session.PublicationIdentity ==
            new CapabilityPublicationIdentity(RouteId, CapabilityFingerprint, CompilationFingerprint, ResolutionToken, AuthoringRevision);
    }

    /// <summary>Compiler-owned immutable address-space binding.</summary>
    public string AddressSpaceId { get; }

    /// <summary>Selected path hint used only to reject stale inspection publication.</summary>
    public string? SelectedPathHint { get; }

    /// <summary>Compiler-owned slot definition.</summary>
    public string SlotId => SelectionReadiness.SlotId;

    /// <summary>Complete prerequisite and selection readiness projection.</summary>
    public InputSelectionMemberReadiness SelectionReadiness { get; }

    /// <summary>Prerequisite and applicability state, independent from inspection health.</summary>
    public ResolvedChildReadiness Readiness => SelectionReadiness.Readiness;

    /// <summary>Whether an independent picker transition is currently admitted.</summary>
    public bool CanSelect => SelectionReadiness.CanSelect;

    /// <summary>Typed operator action for unresolved readiness.</summary>
    public InputSelectionNextAction? ReadinessNextAction => SelectionReadiness.NextAction;

    /// <summary>
    /// Null before inspection starts; otherwise Checking, Verified, Warning, or Error.
    /// Empty and Selected are session states and are never published here.
    /// </summary>
    public AuthoringSlotLifecycle? InspectionLifecycle { get; }

    /// <summary>Content-authoritative complete source identity after terminal inspection.</summary>
    public FileStamp? FileStamp { get; }

    /// <summary>Immutable bytes accepted by this exact inspection for subsequent execution.</summary>
    public ReadOnlyMemory<byte>? AcceptedBytes => AcceptedByteArray is null
        ? (ReadOnlyMemory<byte>?)null
        : new ReadOnlyMemory<byte>(AcceptedByteArray);

    internal byte[]? AcceptedByteArray { get; private init; }

    /// <summary>Compiler-owned terminal diagnostic, or null while absent/checking.</summary>
    public CompiledInputArtifactInspectionResult? Inspection { get; }

    /// <summary>Typed observations decoded by the same canonical inspection.</summary>
    public CompiledInputArtifactObservationResult Observation { get; }

    /// <summary>
    /// Read-only TP SVN observations from this exact capture; never slot health or Build admission.
    /// A readable Standard extension-error capture retains its display observation without accepting a file stamp or bytes.
    /// </summary>
    public IReadOnlyList<AuthoringTpSvnObservation> TpSvnObservations { get; }

    /// <summary>Stable non-blocking advisories attached to otherwise accepted input bytes.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionAdvisory> InspectionAdvisories { get; }

    /// <summary>Complete evaluated findings followed by the existing observation advisories.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionFinding> InspectionFindings { get; }

    /// <summary>Stable terminal issue code, including source-access failures.</summary>
    public string? InspectionIssueCode { get; }

    /// <summary>True when the terminal input health prevents Build.</summary>
    public bool BlocksBuild => Inspection?.BlocksBuild ??
        (InspectionLifecycle == AuthoringSlotLifecycle.Error);

    /// <summary>Typed corrective action for the terminal input diagnostic.</summary>
    public CompiledInputArtifactInspectionNextAction InspectionNextAction { get; }

    /// <summary>True only for a completed immutable artifact inspection.</summary>
    public bool IsTerminal => InspectionLifecycle is
        AuthoringSlotLifecycle.Verified or
        AuthoringSlotLifecycle.Warning or
        AuthoringSlotLifecycle.Error;
}

/// <summary>
/// Projects and inspects authoring slots without file I/O or Presentation semantics.
/// Immutable bytes are always inspected by <see cref="CompiledInputArtifactInspectionService"/>.
/// </summary>
public static class AuthoringInputSlotInspectionService
{
    /// <summary>
    /// Projects readiness from a reviewed dynamic route before prerequisites
    /// permit one exact compilation.
    /// </summary>
    public static AuthoringInputSlotStatus ProjectReadiness(
        ResolvedCapabilityRoute route,
        AuthoringRevision authoringRevision,
        InputSelectionMemberReadiness selectionReadiness,
        CompiledInputSpaceBinding discoveryBinding)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(selectionReadiness);
        ArgumentNullException.ThrowIfNull(discoveryBinding);
        _ = StringComparer.Ordinal.Equals(
                discoveryBinding.SlotId,
                selectionReadiness.SlotId)
            ? true
            : throw new ArgumentException(
                "Selection readiness must identify the compiler-owned discovery binding.",
                nameof(selectionReadiness));

        return new AuthoringInputSlotStatus(
            route.Identity,
            route.ResolutionToken,
            authoringRevision,
            route.CapabilityFingerprint,
            compilationFingerprint: null,
            selectionReadiness,
            discoveryBinding.AddressSpaceId,
            inspectionLifecycle: null,
            fileStamp: null,
            inspection: null);
    }

    /// <summary>Projects readiness without fabricating selected-artifact health.</summary>
    public static AuthoringInputSlotStatus ProjectReadiness(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(selectionReadiness);
        ValidateBinding(capability, selectionReadiness, addressSpaceId);
        return Create(
            capability, authoringRevision, selectionReadiness, addressSpaceId,
            inspectionLifecycle: null, fileStamp: null, inspection: null);
    }

    /// <summary>Inspects immutable bytes, or publishes terminal Error when the selected source is unreadable.</summary>
    public static AuthoringInputSlotStatus Inspect(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId,
        ReadOnlyMemory<byte>? sourceBytes,
        string? selectedPathHint = null)
    {
        return Inspect(capability, authoringRevision, selectionReadiness, addressSpaceId, sourceBytes, selectedPathHint, null);
    }

    private static AuthoringInputSlotStatus Inspect(
        ResolvedCapability capability, AuthoringRevision authoringRevision,
        InputSelectionMemberReadiness selectionReadiness, string addressSpaceId,
        ReadOnlyMemory<byte>? sourceBytes, string? selectedPathHint,
        TpPairInspection? pair, InputVendorFooter? footer = null)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(selectionReadiness);
        ValidateInspectable(capability, selectionReadiness, addressSpaceId);
        if (selectedPathHint is not null &&
            !CompiledInputArtifactInspectionService.AcceptsOriginalFileName(
                capability.CompiledComposition,
                addressSpaceId,
                selectedPathHint))
        {
            return Create(
                capability,
                authoringRevision,
                selectionReadiness,
                addressSpaceId,
                AuthoringSlotLifecycle.Error,
                fileStamp: null,
                inspection: null,
                selectedPathHint,
                preContentIssue: (
                    InputArtifactInspectionIssueCodes.ExtensionNotAccepted,
                    CompiledInputArtifactInspectionNextAction.SelectCompatibleInput));
        }

        if (sourceBytes is null)
        {
            CompiledInputArtifactObservationResult unreadableObservation =
                CompiledInputArtifactObservationService.Observe(
                    capability.CompiledComposition,
                    addressSpaceId,
                    sourceBytes: null,
                    inspection: null);
            return Create(
                capability, authoringRevision, selectionReadiness, addressSpaceId,
                AuthoringSlotLifecycle.Error, fileStamp: null, inspection: null,
                selectedPathHint, unreadableObservation);
        }

        ReadOnlyMemory<byte> inspectedBytes = footer is null
            ? sourceBytes.Value : sourceBytes.Value[..^VendorFooterReader.Length];
        CompiledInputArtifactInspectionResult inspection =
            CompiledInputArtifactInspectionService.Inspect(
                capability.CompiledComposition,
                addressSpaceId,
                inspectedBytes, pair);
        if (footer is not null)
        {
            inspection = inspection.ForSource(footer.SourceStamp) with
            {
                ReferenceFooter = footer.Intent,
                FooterFields = footer.Fields,
            };
            if (footer.Issue is { } issue && !inspection.BlocksBuild)
            {
                inspection = CompiledInputArtifactInspectionService.PublishSummary(inspection with
                {
                    Severity = CompiledInputArtifactInspectionSeverity.Blocking,
                    IssueCode = issue.Code,
                    AdmissionIssue = issue,
                    IssueOperationId = addressSpaceId,
                    BlocksBuild = true,
                    NextAction = CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
                });
            }
        }
        var fileStamp = new FileStamp(
            inspection.ActualLength,
            inspection.ActualSha256);
        CompiledInputArtifactObservationResult observation =
            CompiledInputArtifactObservationService.Observe(
                capability.CompiledComposition,
                addressSpaceId,
                sourceBytes,
                inspection);
        AuthoringSlotLifecycle lifecycle = observation.Advisories.Count > 0
            ? AuthoringSlotLifecycle.Warning
            : MapLifecycle(inspection.Severity);
        return Create(
            capability, authoringRevision, selectionReadiness, addressSpaceId,
            lifecycle, fileStamp, inspection, selectedPathHint, observation,
            lifecycle is AuthoringSlotLifecycle.Verified or AuthoringSlotLifecycle.Warning &&
                !inspection.BlocksBuild
                    ? sourceBytes
                    : null);
    }

    /// <summary>Inspects one coherent selected-input batch under one exact compilation identity.</summary>
    public static IReadOnlyDictionary<string, AuthoringInputSlotStatus> InspectBatch(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision,
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>?> sourceBytesByAddressSpaceId,
        IReadOnlyDictionary<string, string>? selectedPathsByAddressSpaceId = null,
        IReadOnlyCollection<string>? selectedSlotIds = null)
    {
        return InspectBatch(capability, authoringRevision, sourceBytesByAddressSpaceId, selectedPathsByAddressSpaceId,
            selectedSlotIds, null);
    }

    internal static IReadOnlyDictionary<string, AuthoringInputSlotStatus> InspectBatch(
        ResolvedCapability capability, AuthoringRevision authoringRevision,
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>?> sourceBytesByAddressSpaceId,
        IReadOnlyDictionary<string, string>? selectedPathsByAddressSpaceId, IReadOnlyCollection<string>? selectedSlotIds,
        TpPairInspection? pair, Func<string, InputVendorFooter?>? footerFor = null)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(sourceBytesByAddressSpaceId);
        CompiledInputContract contract = capability.CompiledComposition.V2Details.InputContract;
        var groupMemberIds = contract.SelectionGroups
            .SelectMany(static group => group.MemberSlotIds)
            .ToHashSet(StringComparer.Ordinal);
        InputSelectionReadinessSnapshot readiness = InputSelectionReadinessResolver.Resolve(
            authoringRevision,
            contract.SelectionGroups,
            selectedSlotIds is null
                ? contract.SelectionGroups.SelectMany(static group => group.SelectedSlotIds)
                : selectedSlotIds.Where(groupMemberIds.Contains));
        IReadOnlyDictionary<string, InputSelectionMemberReadiness> members = readiness.Groups
            .SelectMany(static group => group.Members).ToDictionary(static member => member.SlotId);
        Dictionary<string, AuthoringInputSlotStatus> statuses = new(StringComparer.Ordinal);
        foreach ((string addressSpaceId, ReadOnlyMemory<byte>? sourceBytes) in sourceBytesByAddressSpaceId)
        {
            CompiledInputSpaceBinding binding = contract.SpaceBindings.Single(candidate =>
                StringComparer.Ordinal.Equals(candidate.AddressSpaceId, addressSpaceId));
            InputSelectionMemberReadiness member = members.GetValueOrDefault(binding.SlotId) ??
                new InputSelectionMemberReadiness(
                    binding.SlotId, true, ResolvedChildReadiness.Ready, true, null, null);
            if (binding.InstancePolicy == CompiledInputInstancePolicy.PerBinding)
            {
                member = member with { SlotId = binding.AddressSpaceId };
            }
            statuses.Add(
                addressSpaceId,
                member.IsSelected && member.Readiness == ResolvedChildReadiness.Ready
                    ? Inspect(
                        capability, authoringRevision, member, addressSpaceId, sourceBytes,
                        selectedPathsByAddressSpaceId?.GetValueOrDefault(addressSpaceId), pair,
                        sourceBytes is null ? null : footerFor?.Invoke(addressSpaceId))
                    : ProjectReadiness(capability, authoringRevision, member, addressSpaceId));
        }

        return statuses;
    }

    /// <summary>Projects a selected input blocked before one exact compilation exists.</summary>
    public static AuthoringInputSlotStatus BlockBeforeCompilation(
        ResolvedCapability discoveryCapability, AuthoringRevision authoringRevision,
        CompiledInputSpaceBinding discoveryBinding, string issueCode, string reason)
    {
        ArgumentNullException.ThrowIfNull(discoveryCapability);
        ArgumentNullException.ThrowIfNull(discoveryBinding);
        ArgumentException.ThrowIfNullOrWhiteSpace(issueCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var readiness = new InputSelectionMemberReadiness(
            discoveryBinding.SlotId, true, ResolvedChildReadiness.Blocked, false, reason,
            new InputSelectionNextAction(InputSelectionNextActionKind.CorrectSelection, discoveryBinding.SlotId),
            issueCode);
        return new AuthoringInputSlotStatus(discoveryCapability.Identity, discoveryCapability.ResolutionToken, authoringRevision,
            discoveryCapability.CapabilityFingerprint, compilationFingerprint: null, readiness, discoveryBinding.AddressSpaceId,
            inspectionLifecycle: null, fileStamp: null, inspection: null);
    }

    /// <summary>Projects an explicitly identified selected input rejected before exact compilation.</summary>
    public static AuthoringInputSlotStatus BlockBeforeCompilation(
        ResolvedCapability discoveryCapability,
        AuthoringRevision authoringRevision,
        string slotId,
        string addressSpaceId,
        string issueCode,
        string reason,
        FileStamp? fileStamp,
        string selectedPathHint)
    {
        ArgumentNullException.ThrowIfNull(discoveryCapability);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(issueCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPathHint);
        var readiness = new InputSelectionMemberReadiness(
            slotId,
            IsSelected: true,
            ResolvedChildReadiness.Blocked,
            CanSelect: false,
            reason,
            new InputSelectionNextAction(
                InputSelectionNextActionKind.CorrectSelection,
                slotId),
            issueCode);
        return new AuthoringInputSlotStatus(
            discoveryCapability.Identity,
            discoveryCapability.ResolutionToken,
            authoringRevision,
            discoveryCapability.CapabilityFingerprint,
            compilationFingerprint: null,
            readiness,
            addressSpaceId,
            inspectionLifecycle: null,
            fileStamp,
            inspection: null,
            selectedPathHint);
    }

    /// <summary>Retains selected-source identity on a blocked, non-executable dynamic declaration.</summary>
    public static AuthoringInputSlotStatus BlockBeforeCompilation(
        ResolvedCapabilityRoute route, AuthoringRevision authoringRevision,
        string slotId, string addressSpaceId, string issueCode, string reason,
        FileStamp? fileStamp, string selectedPathHint, SelectedFileContentInspection? capturedSource = null,
        CapabilityActionBlocker? configurationBlocker = null,
        IEnumerable<CompiledInputArtifactInspectionFinding>? findings = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(issueCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPathHint);
        var readiness = new InputSelectionMemberReadiness(slotId, true, ResolvedChildReadiness.Blocked,
            false, reason, new InputSelectionNextAction(InputSelectionNextActionKind.CorrectSelection, slotId), issueCode);
        return new AuthoringInputSlotStatus(route.Identity, route.ResolutionToken, authoringRevision, route.CapabilityFingerprint,
            compilationFingerprint: null, readiness, addressSpaceId, inspectionLifecycle: null, fileStamp,
            inspection: null, selectedPathHint, capturedSource: capturedSource, configurationBlocker: configurationBlocker,
            preCompilationFindings: findings);
    }

    private static AuthoringInputSlotStatus Create(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId,
        AuthoringSlotLifecycle? inspectionLifecycle,
        FileStamp? fileStamp,
        CompiledInputArtifactInspectionResult? inspection,
        string? selectedPathHint = null,
        CompiledInputArtifactObservationResult? observation = null,
        ReadOnlyMemory<byte>? acceptedBytes = null,
        (string IssueCode, CompiledInputArtifactInspectionNextAction NextAction)?
            preContentIssue = null)
    {
        return new AuthoringInputSlotStatus(
            capability.Identity, capability.ResolutionToken, authoringRevision,
            capability.CapabilityFingerprint, capability.CompiledComposition.CompilationFingerprint,
            selectionReadiness, addressSpaceId, inspectionLifecycle, fileStamp, inspection,
            selectedPathHint, observation, acceptedBytes, preContentIssue);
    }

    private static void ValidateInspectable(
        ResolvedCapability capability,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId)
    {
        ValidateBinding(capability, selectionReadiness, addressSpaceId);
        if (!selectionReadiness.IsSelected ||
            selectionReadiness.Readiness != ResolvedChildReadiness.Ready)
        {
            throw new ArgumentException(
                "Artifact inspection requires one selected, dependency-ready slot.",
                nameof(selectionReadiness));
        }
    }

    private static void ValidateBinding(
        ResolvedCapability capability,
        InputSelectionMemberReadiness selectionReadiness,
        string addressSpaceId)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(selectionReadiness);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        CompiledInputSpaceBinding? binding = capability.CompiledComposition.V2Details
            .InputContract.SpaceBindings.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.AddressSpaceId, addressSpaceId));
        string? expectedSlotId = binding?.InstancePolicy == CompiledInputInstancePolicy.PerBinding
            ? binding.AddressSpaceId
            : binding?.SlotId;
        if (!StringComparer.Ordinal.Equals(expectedSlotId, selectionReadiness.SlotId))
        {
            throw new ArgumentException(
                "Selection readiness must identify the compiler-owned slot for the requested address space.",
                nameof(selectionReadiness));
        }
    }

    private static AuthoringSlotLifecycle MapLifecycle(
        CompiledInputArtifactInspectionSeverity severity)
    {
        return severity switch
        {
            CompiledInputArtifactInspectionSeverity.Valid => AuthoringSlotLifecycle.Verified,
            CompiledInputArtifactInspectionSeverity.Warning => AuthoringSlotLifecycle.Warning,
            CompiledInputArtifactInspectionSeverity.Blocking => AuthoringSlotLifecycle.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
        };
    }

}
