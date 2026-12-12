using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>Closed read-only consumer purpose for canonical metadata references.</summary>
public enum MetadataReferencePurpose
{
    /// <summary>The structure selects a physical map variant.</summary>
    MapResolution,

    /// <summary>The structure supplies typed validation facts.</summary>
    Validation,

    /// <summary>The structure supplies a compiled output-name token.</summary>
    OutputNaming,

    /// <summary>The structure supplies user-facing information.</summary>
    Display,

    /// <summary>The structure supplies a firmware version fact.</summary>
    Version,

    /// <summary>The generic inspector decodes the referenced target.</summary>
    Inspection,

    /// <summary>The common formatter presents the referenced target.</summary>
    Formatting,

    /// <summary>A copy policy may reference the target without gaining authority here.</summary>
    Copy,

    /// <summary>A relocation policy may reference the target without gaining authority here.</summary>
    Relocation,

    /// <summary>An integrity policy may reference the target without gaining authority here.</summary>
    Integrity,

    /// <summary>A processor policy may reference the target without gaining authority here.</summary>
    Processor,

    /// <summary>The typed memory projector consumes the target.</summary>
    MemoryProjection,

    /// <summary>Report difference classification consumes the target.</summary>
    ReportClassification,
}

/// <summary>Closed state of one selection-scoped metadata evaluation.</summary>
public enum MetadataInspectionState
{
    /// <summary>The selected artifact/part declares no such structure.</summary>
    NotDeclared,

    /// <summary>The immutable artifact snapshot is still loading.</summary>
    Loading,

    /// <summary>A declared prerequisite artifact is not present.</summary>
    WaitingForArtifact,

    /// <summary>The artifact cannot satisfy the declared locator or range.</summary>
    BlockedByArtifact,

    /// <summary>The declaration exists but evidence does not establish a value.</summary>
    Unknown,

    /// <summary>The declared bytes fail atomic typed decoding or assertions.</summary>
    Invalid,

    /// <summary>The declaration resolved to complete typed facts.</summary>
    Value,
}

/// <summary>Closed readiness state published to every Application client.</summary>
public enum ResolvedChildReadiness
{
    /// <summary>The selected capability does not declare this child.</summary>
    NotApplicable,

    /// <summary>One declared input must be loaded before resolution can continue.</summary>
    PendingInput,

    /// <summary>All inputs exist, but one declared contract rejects them.</summary>
    Blocked,

    /// <summary>The child resolved from the current immutable inputs.</summary>
    Ready,
}

/// <summary>Closed prerequisite action offered consistently to UI and CLI.</summary>
public enum ResolvedPrerequisiteActionKind
{
    /// <summary>Load the exact declared artifact slot before retrying inspection.</summary>
    LoadArtifactFirst,
}

/// <summary>Typed next action for one pending child resolution.</summary>
public sealed record ResolvedPrerequisiteAction(
    ResolvedPrerequisiteActionKind Kind,
    string ArtifactBindingId,
    string SlotId);

/// <summary>One publication-bound metadata entry with initial prerequisite state.</summary>
public sealed record ResolvedMetadataPlanEntry(
    MetadataPlanEntry Definition,
    MetadataInspectionState State);

/// <summary>Application-owned metadata plan bound to one capability resolution token.</summary>
public sealed class ResolvedMetadataPlan
{
    internal ResolvedMetadataPlan(
        MetadataPlanDefinition definition,
        ResolutionToken resolutionToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        resolutionToken.EnsureValid(nameof(resolutionToken));
        Entries = Array.AsReadOnly(
        [
            .. definition.Entries.Select(static entry =>
                new ResolvedMetadataPlanEntry(
                    entry,
                    MetadataInspectionState.WaitingForArtifact)),
        ]);
        Definition = definition;
        ResolutionToken = resolutionToken;
    }

    /// <summary>Canonical reference-only plan definition.</summary>
    public MetadataPlanDefinition Definition { get; }

    /// <summary>Publication token shared by the owning resolved capability.</summary>
    public ResolutionToken ResolutionToken { get; }

    /// <summary>Selected entries and their initial prerequisite state.</summary>
    public IReadOnlyList<ResolvedMetadataPlanEntry> Entries { get; }

    internal FirmwareResolvedMetadataStructure? ReadSource(MetadataPlanEntry entry,
        ReadOnlyMemory<byte> image, MetadataInspectionSnapshot? inspection)
    {
        // A DP inspection can include another TP file. Only the exact binding and captured bytes can be reused.
        if (inspection is not null && inspection.ResolutionToken == ResolutionToken &&
            inspection.Results.FirstOrDefault(result => ReferenceEquals(result.PlanEntry.Definition, entry))?.Resolution
                is { } resolution &&
            inspection.ArtifactIdentities.FirstOrDefault(candidate => candidate.ArtifactId == entry.SpaceId) is { } identity &&
            identity.Sha256 == CanonicalSha256.Compute(image.Span))
        {
            return resolution.Resolved;
        }
        return entry.ResolveStructure(entry.CreateSourceInputs(image)).Resolved;
    }
}

/// <summary>One evaluated metadata plan entry and its Domain resolution evidence.</summary>
public sealed record MetadataInspectionResult(
    ResolvedMetadataPlanEntry PlanEntry,
    MetadataInspectionState State,
    FirmwareMetadataStructureResolution? Resolution,
    ResolvedChildReadiness Readiness,
    ResolvedPrerequisiteAction? NextAction);

/// <summary>One immutable metadata inspection request and authoring revision.</summary>
public sealed class MetadataInspectionRequest
{
    /// <summary>Creates one checked request over immutable artifact snapshots.</summary>
    public MetadataInspectionRequest(
        ResolvedMetadataPlan plan,
        long authoringRevision,
        IEnumerable<FirmwareArtifactPayload> artifacts,
        TopologySelection? topologySelection = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegative(authoringRevision);
        ArgumentNullException.ThrowIfNull(artifacts);
        FirmwareArtifactPayload[] artifactSnapshot = [.. artifacts];
        if (artifactSnapshot.Any(static artifact => artifact is null) ||
            artifactSnapshot.Select(static artifact => artifact.ArtifactId)
                .Distinct(StringComparer.Ordinal).Count() != artifactSnapshot.Length)
        {
            throw new ArgumentException(
                "Metadata inspection artifacts must be non-null and uniquely bound.",
                nameof(artifacts));
        }

        Plan = plan;
        AuthoringRevision = authoringRevision;
        Artifacts = Array.AsReadOnly(artifactSnapshot);
        TopologySelection = topologySelection;
    }

    /// <summary>Exact publication-bound metadata plan.</summary>
    public ResolvedMetadataPlan Plan { get; }

    /// <summary>Monotonic authoring revision for selection and artifact state.</summary>
    public long AuthoringRevision { get; }

    /// <summary>Immutable artifact payload snapshots.</summary>
    public IReadOnlyList<FirmwareArtifactPayload> Artifacts { get; }

    /// <summary>
    /// Optional exact compilation selection used for topology-scoped fields.
    /// </summary>
    public TopologySelection? TopologySelection { get; }
}

/// <summary>Immutable result of inspecting one resolved plan against artifact snapshots.</summary>
public sealed class MetadataInspectionSnapshot
{
    internal MetadataInspectionSnapshot(
        ResolutionToken resolutionToken,
        IEnumerable<MetadataInspectionResult> results)
        : this(
            resolutionToken,
            authoringRevision: 0,
            artifactIdentities: [],
            results)
    {
    }

    internal MetadataInspectionSnapshot(
        ResolutionToken resolutionToken,
        long authoringRevision,
        IEnumerable<FirmwareArtifactIdentity> artifactIdentities,
        IEnumerable<MetadataInspectionResult> results)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(authoringRevision);
        ArgumentNullException.ThrowIfNull(artifactIdentities);
        ArgumentNullException.ThrowIfNull(results);
        FirmwareArtifactIdentity[] artifactIdentitySnapshot = [.. artifactIdentities];
        if (artifactIdentitySnapshot.Any(static identity => identity is null) ||
            artifactIdentitySnapshot.Select(static identity => identity.ArtifactId)
                .Distinct(StringComparer.Ordinal).Count() !=
            artifactIdentitySnapshot.Length)
        {
            throw new ArgumentException(
                "Inspection artifact identities must be non-null and unique.",
                nameof(artifactIdentities));
        }

        Array.Sort(artifactIdentitySnapshot, static (left, right) =>
            StringComparer.Ordinal.Compare(left.ArtifactId, right.ArtifactId));
        ResolutionToken = resolutionToken;
        AuthoringRevision = authoringRevision;
        ArtifactIdentities = Array.AsReadOnly(artifactIdentitySnapshot);
        Results = Array.AsReadOnly([.. results]);
    }

    /// <summary>Capability publication token used for this inspection.</summary>
    public ResolutionToken ResolutionToken { get; }

    /// <summary>Authoring revision evaluated by this snapshot.</summary>
    public long AuthoringRevision { get; }

    /// <summary>Exact artifact identities evaluated by this snapshot.</summary>
    public IReadOnlyList<FirmwareArtifactIdentity> ArtifactIdentities { get; }

    /// <summary>One nonblocking fallback notice per artifact and found position, regardless of metadata bindings.</summary>
    public IReadOnlyList<CompositionIssue> Notices => [.. Results
        .Select(static result => result.Resolution?.Resolved)
        .OfType<FirmwareResolvedMetadataStructure>()
        .Where(static resolved => resolved.LocatorOutcome.UsesNvtEndFlagFallback)
        .DistinctBy(static resolved => (resolved.ArtifactIdentity, resolved.LocatorOutcome.SelectedMarkerStart))
        .Select(static resolved => FirmwareConfigMetadataReader.CreateFallbackNoticeAt(
            resolved.LocatorOutcome.SelectedMarkerStart!.Value, resolved.ArtifactIdentity.ArtifactId))];

    /// <summary>Entry results in canonical plan order.</summary>
    public IReadOnlyList<MetadataInspectionResult> Results { get; }

    internal MetadataInspectionResult? FindSingle(string definitionId, string? bindingId = null)
    {
        MetadataInspectionResult? match = null;
        foreach (MetadataInspectionResult result in Results)
        {
            MetadataPlanEntry entry = result.PlanEntry.Definition;
            if (entry.StructureDefinition.Definition.DefinitionId == definitionId &&
                (bindingId is null || entry.BindingId == bindingId))
            {
                if (match is not null) { return null; }
                match = result;
            }
        }
        return match;
    }
}

/// <summary>Common inspector that executes only the exact resolved slot declarations.</summary>
public static class FirmwareMetadataInspector
{
    /// <summary>Evaluates all plan entries against immutable artifact snapshots.</summary>
    public static MetadataInspectionSnapshot Inspect(
        ResolvedMetadataPlan plan,
        IEnumerable<FirmwareArtifactPayload> artifacts)
    {
        return Inspect(new MetadataInspectionRequest(
            plan,
            authoringRevision: 0,
            artifacts));
    }

    /// <summary>Evaluates one revision-bound request against immutable artifacts.</summary>
    public static MetadataInspectionSnapshot Inspect(MetadataInspectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ResolvedMetadataPlan plan = request.Plan;
        if (plan.Definition.FullImageContext is not null)
        {
            throw new ArgumentException("Full-image metadata must use the single captured payload inspection entrance.", nameof(request));
        }
        IReadOnlyList<FirmwareArtifactPayload> artifactSnapshot = request.Artifacts;
        if (plan.Entries.Count == 0)
        {
            return new MetadataInspectionSnapshot(
                plan.ResolutionToken,
                request.AuthoringRevision,
                artifactSnapshot.Select(static artifact => artifact.Identity),
                []);
        }

        MetadataPlanEntry first = plan.Entries[0].Definition;
        TopologySelection? requestedTopology = request.TopologySelection ??
            (first.TopologySelection is
            {
                Source: TopologySelectionSource.Requested,
            } topology
                ? topology
                : null);
        var inputs = new FirmwareMapResolutionInputs(
            first.MemberId,
            first.ModeId,
            first.ImageMap.CapacityBytes,
            requestedTopology,
            artifactSnapshot);
        return InspectEntries(plan, request.AuthoringRevision, artifactSnapshot.Select(static artifact => artifact.Identity),
            first.ResolveStructures(plan.Entries.Select(static entry => entry.Definition.StructureDefinition), inputs));
    }

    /// <summary>Inspects one full-image view using exactly one immutable captured payload for every binding.</summary>
    public static MetadataInspectionSnapshot InspectFullImage(
        ResolvedMetadataPlan plan,
        FirmwareArtifactPayload fullImage,
        long authoringRevision = 0)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(fullImage);
        ArgumentOutOfRangeException.ThrowIfNegative(authoringRevision);
        CanonicalFullImageMetadataContext context = plan.Definition.FullImageContext ??
            throw new ArgumentException("Single-image inspection requires a declared full-image plan.", nameof(plan));
        if (fullImage.LengthBytes != context.View.ImageMap.CapacityBytes)
        {
            throw new ArgumentException("Captured full-image length must match the exact declared map capacity.", nameof(fullImage));
        }
        return InspectEntries(plan, authoringRevision, [fullImage.Identity],
            context.Family.ResolveMetadataStructures(context.View, context.MemberId,
                plan.Entries.Select(static entry => entry.Definition.FullImageBinding!), fullImage));
    }

    private static MetadataInspectionSnapshot InspectEntries(ResolvedMetadataPlan plan, long authoringRevision,
        IEnumerable<FirmwareArtifactIdentity> identities, IReadOnlyList<FirmwareMetadataStructureResolution> resolutions)
    {
        return new MetadataInspectionSnapshot(plan.ResolutionToken, authoringRevision, identities,
            plan.Entries.Select((entry, index) => CreateResult(
                entry, GetState(resolutions[index]), resolutions[index], plan.Entries)));
    }

    private static MetadataInspectionState GetState(FirmwareMetadataStructureResolution resolution)
    {
        return resolution.Status switch
        {
            FirmwareMetadataStructureResolutionStatus.Pending =>
                MetadataInspectionState.WaitingForArtifact,
            FirmwareMetadataStructureResolutionStatus.Rejected
                when resolution.Failure ==
                    FirmwareMetadataStructureResolutionFailure
                        .StructureDecodeFailed =>
                MetadataInspectionState.Invalid,
            FirmwareMetadataStructureResolutionStatus.Rejected =>
                MetadataInspectionState.BlockedByArtifact,
            FirmwareMetadataStructureResolutionStatus.Resolved =>
                MetadataInspectionState.Value,
            _ => throw new InvalidOperationException(
                "Unknown firmware metadata structure resolution status."),
        };
    }

    private static MetadataInspectionResult CreateResult(
        ResolvedMetadataPlanEntry entry,
        MetadataInspectionState state,
        FirmwareMetadataStructureResolution resolution,
        IReadOnlyList<ResolvedMetadataPlanEntry> planEntries)
    {
        ResolvedChildReadiness readiness = state switch
        {
            MetadataInspectionState.NotDeclared =>
                ResolvedChildReadiness.NotApplicable,
            MetadataInspectionState.Loading or
                MetadataInspectionState.WaitingForArtifact =>
                ResolvedChildReadiness.PendingInput,
            MetadataInspectionState.Value =>
                ResolvedChildReadiness.Ready,
            MetadataInspectionState.BlockedByArtifact or
                MetadataInspectionState.Unknown or
                MetadataInspectionState.Invalid =>
                ResolvedChildReadiness.Blocked,
            _ => throw new ArgumentOutOfRangeException(
                nameof(state),
                state,
                "Unknown metadata inspection state."),
        };
        ResolvedPrerequisiteAction? nextAction = null;
        if (readiness == ResolvedChildReadiness.PendingInput &&
            resolution.Prerequisite is { } prerequisite)
        {
            ResolvedMetadataPlanEntry? prerequisiteEntry =
                planEntries.FirstOrDefault(candidate =>
                    StringComparer.Ordinal.Equals(
                        candidate.Definition.StructureDefinition.StructureId,
                        prerequisite.StructureId) &&
                    StringComparer.Ordinal.Equals(
                        candidate.Definition.SpaceId,
                        prerequisite.ArtifactBindingId));
            string slotId = prerequisiteEntry?.Definition.SlotId ??
                            prerequisite.ArtifactBindingId;
            nextAction = new ResolvedPrerequisiteAction(
                ResolvedPrerequisiteActionKind.LoadArtifactFirst,
                prerequisite.ArtifactBindingId,
                slotId);
        }

        return new MetadataInspectionResult(
            entry,
            state,
            resolution,
            readiness,
            nextAction);
    }
}
