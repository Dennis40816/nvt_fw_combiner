using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Authoring;

internal sealed class StandardMergeAuthoringExperience :
    IStandardMergeAuthoring,
    ICompiledInputSlotInspector<FirmwareInspectionStatusBatch>
{
    private readonly CanonicalCapabilityCompilerAdapter _compiler;
    private readonly ICanonicalCapabilityQuery _catalog;
    private readonly CanonicalCapabilityExperience _projection;

    internal StandardMergeAuthoringExperience(
        CanonicalCapabilityCompilerAdapter compiler,
        ICanonicalCapabilityQuery catalog,
        CanonicalCapabilityExperience projection)
    {
        _compiler = compiler ?? throw new ArgumentNullException(nameof(compiler));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _projection = projection ?? throw new ArgumentNullException(nameof(projection));
    }

    /// <summary>Returns true when the selected IC has a canonical Standard Merge route.</summary>
    public bool IsSupported(string icId)
    {
        return _catalog.HasAuthorableCapability(
            IcIdentifier.Normalize(icId),
            ExperienceIds.StandardMerge);
    }

    /// <summary>Gets the canonical Standard Merge profile id for the selected IC, if any.</summary>
    public string? GetProfileId(string icId)
    {
        return _projection.FindStandardMergeProfileSummary(icId)?.ProfileId;
    }

    /// <summary>Gets required Standard Merge input spaces for the selected IC.</summary>
    public IReadOnlyList<string> GetRequiredAddressSpaces(string icId)
    {
        return _projection
            .FindStandardMergeProfileSummary(icId)?
            .RequiredInputAddressSpaceIds ?? [];
    }

    /// <summary>Gets all fixed input spaces exposed by canonical Standard Merge authoring.</summary>
    public IReadOnlyList<string> GetInputAddressSpaces(string icId)
    {
        IReadOnlyList<string> required = GetRequiredAddressSpaces(icId);
        return Array.AsReadOnly(
        [
            .. required
                .Concat(_compiler.GetPublishedDynamicSelectionGroupMemberSlotIds(
                    icId,
                    ExperienceIds.StandardMerge,
                    "selector-free"))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ]);
    }

    /// <summary>Projects canonical Standard Merge picker readiness from accepted content identities.</summary>
    public CompiledAuthoringSelectionSnapshot GetAuthoringSnapshot(
        string icId,
        IReadOnlyCollection<string> selectedSlotIds,
        IReadOnlyDictionary<string, FileStamp> acceptedFileStamps,
        AuthoringRevision authoringRevision,
        ActiveSessionSnapshot? retainedSession = null)
    {
        return CreateAuthoringService()
            .ProjectSelection(
            icId,
            authoringRevision,
            selectedSlotIds,
            acceptedFileStamps,
            retainedSession);
    }

    /// <summary>Resolves one exact picker contract after a host captures the DP bytes.</summary>
    public CompiledAuthoringSelectionSnapshot ResolveCapturedDpSelection(
        string icId,
        ReadOnlyMemory<byte> dpBytes,
        IReadOnlyCollection<string> selectedSlotIds,
        AuthoringRevision authoringRevision)
    {
        return CreateAuthoringService().ProjectCapturedSelection(icId, authoringRevision, selectedSlotIds,
            SplitFooter(icId, new(GetCapturedSelectionSlotId(icId), "captured", dpBytes)).Bytes!.Value);
    }

    /// <summary>Gets the input slot whose captured bytes select the exact route: the declared map-selection prerequisite, otherwise DP.</summary>
    public string GetCapturedSelectionSlotId(string icId)
    {
        return _compiler.GetStandardMapSelectionPrerequisite(icId)?.SlotId ?? CompositionAddressSpaceIds.DpInput;
    }

    /// <summary>Atomically prepares one exact Standard Merge session from immutable inputs.</summary>
    public CompiledAuthoringSessionPreparation PrepareSession(
        AuthoringSessionState session,
        string icId,
        IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs)
    {
        return CreateAuthoringService(session.OutputFillByte)
            .PrepareExactSession(icId, session, [.. inputs.Select(input => SplitFooter(icId, input))]);
    }

    private CompiledAuthoringSelectedInput SplitFooter(string icId, CompiledAuthoringSelectedInput input)
    {
        return input.SplitVendorFooter(_compiler.DynamicCompiler.Value, icId, ExperienceIds.StandardMerge);
    }

    internal static AuthoringInputSlotStatus RetainStandardTpSvn(
        ResolvedCapability capability, AuthoringInputSlotStatus status, ReadOnlyMemory<byte>? capturedBytes)
    {
        return status.AddressSpaceId == CompositionAddressSpaceIds.TpInput &&
            capturedBytes is { } capture && TpSvnMetadataProjector.Read(
                capability.MetadataPlan, status.AddressSpaceId, capture) is { } tpSvn
            ? status.WithTpSvnObservations([new AuthoringTpSvnObservation(null, tpSvn)])
            : status;
    }

    public FirmwareInspectionStatusBatch InspectInputSlots(
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs,
        Func<string, byte[]?> readFirmwareImage)
    {
        FirmwareInspectionSnapshotInput[] selected =
        [
            .. inputs.Where(static input => input.StandardMergeAddressSpaceId is not null),
        ];
        if (selected.Length == 0)
        {
            return FirmwareInspectionStatusBatch.Empty;
        }

        AuthoringRevision authoringRevision = new(
            selected.Select(static input => input.AuthoringRevision).Distinct().Single());
        ResolvedCapability? exactCapability = selected[0].ExactCapability;
        if (selected.Any(input => !ReferenceEquals(input.ExactCapability, exactCapability)))
        {
            throw new InvalidOperationException("Standard Merge inspection leases disagree on the exact compilation.");
        }
        CompiledAuthoringInspectionBatch batch = CreateAuthoringService()
            .InspectBatch(
            icId,
            authoringRevision,
            [
                .. selected.Select(input => SplitFooter(icId, new CompiledAuthoringSelectedInput(
                    input.StandardMergeAddressSpaceId!,
                    input.Path,
                    readFirmwareImage(input.Path) is { } image
                        ? new ReadOnlyMemory<byte>(image) : (ReadOnlyMemory<byte>?)null))),
            ],
            exactCapability);
        return new FirmwareInspectionStatusBatch(
            batch.Catalog,
            selected.Where(input => batch.Statuses.ContainsKey(input.StandardMergeAddressSpaceId!))
                .ToDictionary(
                static input => input.InspectionId,
                input => batch.Statuses[input.StandardMergeAddressSpaceId!],
                StringComparer.Ordinal),
            batch.Issues)
        {
            LdcVersion = LdcVersionMetadataProjector.Read(batch.MetadataInspection),
        };
    }

    private CompiledAuthoringWorkflowService CreateAuthoringService(byte? outputFillByte = null)
    {
        return new CompiledAuthoringWorkflowService(
            new StandardMergeAuthoringResolver(this, outputFillByte));
    }

    private sealed class StandardMergeAuthoringResolver(
        StandardMergeAuthoringExperience owner, byte? outputFillByte)
        : ICompiledAuthoringWorkflowResolver
    {
        public string WorkflowId => ExperienceIds.StandardMerge;

        public AuthoringInputSlotStatus RetainInputObservations(
            ResolvedCapability capability, AuthoringInputSlotStatus status, ReadOnlyMemory<byte>? capturedBytes)
        {
            return RetainStandardTpSvn(capability, status, capturedBytes);
        }

        public CompiledAuthoringWorkflowDiscovery Discover(string icId)
        {
            if (owner._compiler.TryGetPublishedStandardVersionRoute(icId,
                out ResolvedCapabilityRoute? versionRoute, out CanonicalMapSelectionPrerequisite? prerequisite,
                out IReadOnlyList<CompositionIssue> versionIssues))
            {
                ResolvedCapabilityRoute route = versionRoute ?? throw new InvalidOperationException(
                    string.Join(" | ", versionIssues.Select(static issue => issue.Message)));
                CanonicalCapabilityCatalogSnapshot publication = owner._catalog.GetCurrentSnapshot();
                string[] slots = [.. owner.GetInputAddressSpaces(icId)];
                return new CompiledAuthoringWorkflowDiscovery(null, slots, prerequisite!.SlotId,
                    publication.ResolveReviewedDiscoveryTransition(route, prerequisite.SlotId),
                    [.. slots.Select(static slot => new CompiledAuthoringInputBinding(slot, slot))], route,
                    InputSelectionPrerequisiteReason.CommonFirmwareVersion);
            }
            bool sourceEnvelope = owner._compiler.TryGetPublishedStandardSourceEnvelopeRoute(
                icId, out ResolvedCapabilityRoute? declarationRoute,
                out IReadOnlyList<CompositionIssue> declarationIssues);
            if (sourceEnvelope)
            {
                ResolvedCapabilityRoute route = declarationRoute ??
                    throw new InvalidOperationException(
                        declarationIssues.Count == 0
                            ? $"No published Standard source-envelope route exists for '{icId}'."
                            : string.Join(" | ", declarationIssues.Select(static issue => issue.Message)));
                CanonicalCapabilityCatalogSnapshot publication = owner._catalog.GetCurrentSnapshot();
                string[] slots = [.. owner.GetInputAddressSpaces(icId)];
                return new CompiledAuthoringWorkflowDiscovery(
                    DiscoveryCapability: null,
                    slots,
                    CompositionAddressSpaceIds.DpInput,
                    publication.ResolveReviewedDiscoveryTransition(
                        route, CompositionAddressSpaceIds.DpInput),
                    [.. slots.Select(static slot => new CompiledAuthoringInputBinding(slot, slot))],
                    route);
            }

            bool compiled = owner._compiler.TryCompileStandardMerge(
                icId,
                dpInputLength: null,
                selectedInputSlotIds: [],
                out _,
                out ResolvedCapability? capability,
                out IReadOnlyList<CompositionIssue> issues);
            IReadOnlyList<long> capacities = owner._compiler.GetDynamicMapCapacities(
                icId,
                ExperienceIds.StandardMerge,
                out IReadOnlyList<CompositionIssue> capacityIssues);
            if (!compiled && capacityIssues.Count == 0 && capacities.Count > 1)
            {
                compiled = owner._compiler.TryCompileStandardMerge(
                    icId,
                    capacities[^1],
                    selectedInputSlotIds: [],
                    out _,
                    out capability,
                    out issues);
                if (!compiled && issues.Count == 0)
                {
                    issues = capacityIssues;
                }
            }

            ResolvedCapability resolvedCapability = compiled && capability is not null
                ? capability
                : throw new InvalidOperationException(
                    issues.Count == 0
                        ? $"No reviewed Standard Merge authoring route exists for '{icId}'."
                        : string.Join(" | ", issues.Select(static issue => issue.Message)));

            string? prerequisiteSlotId =
                capacityIssues.Count == 0 && capacities.Count > 1
                ? CompositionAddressSpaceIds.DpInput
                : null;
            ReviewedDiscoveryTransition? discoveryTransition = prerequisiteSlotId is null
                ? null
                : owner._catalog.GetCurrentSnapshot()
                    .ResolveReviewedDiscoveryTransition(
                    resolvedCapability,
                    prerequisiteSlotId);
            return new CompiledAuthoringWorkflowDiscovery(
                resolvedCapability,
                owner.GetInputAddressSpaces(icId),
                prerequisiteSlotId,
                discoveryTransition);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            long? prerequisiteLength,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            bool compiled = owner._compiler.TryCompileStandardMerge(
                icId,
                prerequisiteLength,
                selectedSlotIds,
                out _,
                out ResolvedCapability? capability,
                out IReadOnlyList<CompositionIssue> issues, outputFillByte: outputFillByte);
            return new CompiledAuthoringWorkflowResolution(
                compiled ? capability : null,
                issues);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            ReadOnlyMemory<byte> capturedPrerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            bool compiled = owner._compiler.TryCompileStandardMerge(
                icId, capturedPrerequisite, selectedSlotIds,
                out _, out ResolvedCapability? capability,
                out IReadOnlyList<CompositionIssue> issues, outputFillByte: outputFillByte);
            return new CompiledAuthoringWorkflowResolution(
                compiled ? capability : null, issues);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            ReadOnlyMemory<byte> capturedPrerequisite,
            IReadOnlyCollection<string> selectedSlotIds,
            IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            CompiledAuthoringWorkflowResolution selected = ResolveExact(
                icId, authoringRevision, capturedPrerequisite, selectedSlotIds);
            if (selected.Capability is not { } capability)
            {
                return selected;
            }
            FirmwareArtifactPayload[] captures = [.. inputs.Where(static input => input.Bytes is not null)
                .Select(static input => new FirmwareArtifactPayload(input.SlotId, input.Bytes!.Value.Span))];
            IPhysicalCompilationContext context = (IPhysicalCompilationContext)capability.CompiledComposition.V2Details.Provenance.Context;
            long sourceLength = context.SourceEnvelope?.ActualSourceLength ?? context.Geometry.CapacityBytes;
            bool compiled = owner._compiler.TryCompilePublishedDynamicCapability(
                capability.Identity, sourceLength, captures, selectedSlotIds,
                out _, out ResolvedCapability? resolved, out IReadOnlyList<CompositionIssue> issues, outputFillByte: outputFillByte);
            return new CompiledAuthoringWorkflowResolution(compiled ? resolved : null, issues);
        }
    }
}
