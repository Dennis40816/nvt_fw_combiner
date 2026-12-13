using System.Collections.ObjectModel;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>One compiler-proved capability and its independently pinned decisions.</summary>
public sealed record CanonicalCapabilityDefinition
{
    /// <summary>Creates one candidate capability definition.</summary>
    public CanonicalCapabilityDefinition(
        CapabilityRouteIdentity identity,
        string capabilityFingerprint,
        CompiledComposition compiledComposition,
        PinnedCapabilityDecision<CapabilityAuthoringAvailability> authoring,
        PinnedCapabilityDecision<CapabilityPublicationStatus> publication,
        PinnedCapabilityDecision<CapabilityEvidenceStatus> evidence,
        MetadataPlanDefinition? metadataPlan = null,
        CanonicalCapabilityCompilationContract? compilationContract = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityFingerprint);
        if (!CapabilityRouteIdentity.IsSha256(capabilityFingerprint))
        {
            throw new ArgumentException(
                "Canonical capabilities require a lowercase SHA-256 definition fingerprint.",
                nameof(capabilityFingerprint));
        }
        ArgumentNullException.ThrowIfNull(compiledComposition);
        ArgumentNullException.ThrowIfNull(authoring);
        ArgumentNullException.ThrowIfNull(publication);
        ArgumentNullException.ThrowIfNull(evidence);
        MetadataPlanDefinition effectiveMetadataPlan =
            metadataPlan ?? MetadataPlanDefinition.Empty;
        compilationContract?.ValidateCompilationSource(compiledComposition.V2Details.Provenance);
        CompiledComposition boundComposition = compiledComposition
            .BindCapabilityFingerprint(capabilityFingerprint);
        CanonicalCapabilityCompilationContract effectiveCompilationContract =
            compilationContract ??
            CanonicalCapabilityCompilationContract.FromCompiled(
                identity,
                boundComposition);
        CapabilityPublicationCoherence.ValidateDecisions(identity, capabilityFingerprint, authoring, publication, evidence);
        CapabilityPublicationCoherence.ValidateCompilation(identity, boundComposition, effectiveCompilationContract,
            publication, evidence, effectiveMetadataPlan);

        Identity = identity;
        CompiledComposition = boundComposition;
        CapabilityFingerprint = capabilityFingerprint;
        CompilationContract = effectiveCompilationContract;
        MetadataPlan = effectiveMetadataPlan;
        Authoring = authoring;
        Publication = publication;
        Evidence = evidence;
    }

    /// <summary>Stable exact route identity.</summary>
    public CapabilityRouteIdentity Identity { get; }

    /// <summary>The existing sole executable composition artifact.</summary>
    public CompiledComposition CompiledComposition { get; }

    /// <summary>Reviewed capability-definition fingerprint.</summary>
    public string CapabilityFingerprint { get; }

    /// <summary>Definition-level bounds for the published compilation.</summary>
    public CanonicalCapabilityCompilationContract CompilationContract { get; }

    /// <summary>Canonical reference-only metadata plan selected by this route.</summary>
    public MetadataPlanDefinition MetadataPlan { get; }

    /// <summary>Shared UI/CLI authoring decision.</summary>
    public PinnedCapabilityDecision<CapabilityAuthoringAvailability> Authoring { get; }

    /// <summary>Independent publication decision.</summary>
    public PinnedCapabilityDecision<CapabilityPublicationStatus> Publication { get; }

    /// <summary>Independent evidence declaration.</summary>
    public PinnedCapabilityDecision<CapabilityEvidenceStatus> Evidence { get; }

    /// <summary>True only when the compiler admitted the artifact for runtime execution.</summary>
    public bool ExecutionAdmitted =>
        CapabilityPublicationCoherence.IsExecutionAdmitted(
            CompiledComposition);

}

/// <summary>Complete candidate loaded and compiled before atomic publication.</summary>
public sealed record CanonicalCapabilityCatalogCandidate
{
    /// <summary>Creates one immutable candidate snapshot.</summary>
    public CanonicalCapabilityCatalogCandidate(
        string catalogId,
        string catalogVersion,
        string sourceSha256,
        IEnumerable<CanonicalCapabilityDefinition> definitions,
        IEnumerable<CanonicalDynamicCapabilityDefinition>? dynamicDefinitions = null,
        IEnumerable<MetadataPlanDefinition>? fullImageMetadataPlans = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogVersion);
        ArgumentNullException.ThrowIfNull(sourceSha256);
        ArgumentNullException.ThrowIfNull(definitions);
        if (!CapabilityRouteIdentity.IsSha256(sourceSha256))
        {
            throw new ArgumentException(
                "Canonical capability source identity must be a lowercase SHA-256 value.",
                nameof(sourceSha256));
        }

        CatalogId = catalogId;
        CatalogVersion = catalogVersion;
        SourceSha256 = sourceSha256;
        Definitions = Array.AsReadOnly([.. definitions]);
        DynamicDefinitions = Array.AsReadOnly([.. dynamicDefinitions ?? []]);
        MetadataPlanDefinition[] plans = [.. fullImageMetadataPlans ?? []];
        if (plans.Any(static plan => plan?.FullImageContext is null) ||
            plans.Select(static plan => (
                plan.FullImageContext!.Family.FamilyId,
                plan.FullImageContext.Family.FamilyVersion,
                plan.FullImageContext.View.ViewId,
                plan.FullImageContext.MemberId)).Distinct().Count() != plans.Length)
        {
            throw new ArgumentException("Full-image plans require unique checked family/view/member identities.", nameof(fullImageMetadataPlans));
        }
        FullImageMetadataPlans = Array.AsReadOnly(plans);
        Disclosure = CanonicalCapabilityDisclosure.Empty;
    }

    /// <summary>Stable catalog id.</summary>
    public string CatalogId { get; }

    /// <summary>Version of the loaded source policy/catalog.</summary>
    public string CatalogVersion { get; }

    /// <summary>SHA-256 of the exact loaded source policy/catalog.</summary>
    public string SourceSha256 { get; }

    /// <summary>Compiler-proved definitions awaiting publication.</summary>
    public IReadOnlyList<CanonicalCapabilityDefinition> Definitions { get; }

    /// <summary>Policy-bound definitions compiled only after current authoring resolution.</summary>
    public IReadOnlyList<CanonicalDynamicCapabilityDefinition> DynamicDefinitions { get; }

    /// <summary>Read-only family views awaiting the same atomic publication as executable routes.</summary>
    public IReadOnlyList<MetadataPlanDefinition> FullImageMetadataPlans { get; }

    internal CanonicalCapabilityDisclosure Disclosure { get; private init; }

    internal CanonicalCapabilityCatalogCandidate WithDisclosure(
        CanonicalCapabilityDisclosure disclosure)
    {
        ArgumentNullException.ThrowIfNull(disclosure);
        return this with { Disclosure = disclosure };
    }
}

/// <summary>Unique identity for one published in-process resolution snapshot.</summary>
public readonly record struct ResolutionToken
{
    /// <summary>Creates a non-empty resolution token.</summary>
    public ResolutionToken(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>Stable token text for equality and report provenance.</summary>
    public string Value { get; }

    internal void EnsureValid(string parameterName)
    {
        if (string.IsNullOrWhiteSpace(Value))
        {
            throw new ArgumentException(
                "Resolution tokens must retain a non-empty publication identity.",
                parameterName);
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        EnsureValid(nameof(ResolutionToken));
        return Value;
    }
}

/// <summary>Application-owned resolved capability bound to one catalog publication.</summary>
public sealed record ResolvedCapability
{
    // The definition already owns a checked compilation and pinned decisions. Only the publication token is new.
    internal ResolvedCapability(CanonicalCapabilityDefinition definition, ResolutionToken resolutionToken)
    {
        Identity = definition.Identity;
        CapabilityFingerprint = definition.CapabilityFingerprint;
        CompiledComposition = definition.CompiledComposition;
        CompilationContract = definition.CompilationContract;
        Authoring = definition.Authoring;
        Publication = definition.Publication;
        Evidence = definition.Evidence;
        MetadataPlan = definition.MetadataPlan.Resolve(resolutionToken);
        ResolutionToken = resolutionToken;
    }

    internal ResolvedCapability(ResolvedCapabilityRoute route, CompiledComposition composition,
        MetadataPlanDefinition metadataPlan, RuntimeReferenceCompilationProof? runtimeReferenceProof)
    {
        Identity = route.Identity;
        CapabilityFingerprint = route.CapabilityFingerprint;
        CompilationContract = route.CompilationContract;
        Authoring = route.Authoring;
        Publication = route.Publication;
        Evidence = route.Evidence;
        MemoryLayoutContext = route.MemoryLayoutContext;
        ResolutionToken = route.ResolutionToken;

        // Refuse a foreign source before attempting to bind its capability fingerprint.
        CompilationContract.ValidateCompilationSource(composition.V2Details.Provenance);
        CompiledComposition = composition.BindCapabilityFingerprint(CapabilityFingerprint);
        WorkflowIcNumberChoiceProjection.ValidateCompilation(route.NumberChoice, CompiledComposition);
        AbMergeTopologyChoiceProjection.ValidateCompilation(Identity, CompiledComposition);
        RuntimeReferenceProof = runtimeReferenceProof?.BindCapabilityCompilation(composition, CompiledComposition);
        CapabilityPublicationCoherence.ValidateCompilation(Identity, CompiledComposition, CompilationContract,
            Publication, Evidence, metadataPlan, RuntimeReferenceProof, MemoryLayoutContext);
        MetadataPlan = metadataPlan.Resolve(ResolutionToken);
    }

    /// <summary>Creates one checked capability bound to one exact publication.</summary>
    public ResolvedCapability(
        CapabilityRouteIdentity identity,
        string capabilityFingerprint,
        CompiledComposition compiledComposition,
        PinnedCapabilityDecision<CapabilityAuthoringAvailability> authoring,
        PinnedCapabilityDecision<CapabilityPublicationStatus> publication,
        PinnedCapabilityDecision<CapabilityEvidenceStatus> evidence,
        ResolvedMetadataPlan metadataPlan,
        ResolutionToken resolutionToken,
        CanonicalCapabilityCompilationContract? compilationContract = null,
        RuntimeReferenceCompilationProof? runtimeReferenceProof = null,
        MemoryLayout.MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(compiledComposition);
        compilationContract?.ValidateCompilationSource(compiledComposition.V2Details.Provenance);
        CompiledComposition boundComposition = compiledComposition
            .BindCapabilityFingerprint(capabilityFingerprint);
        CanonicalCapabilityCompilationContract effectiveCompilationContract =
            compilationContract ??
            CanonicalCapabilityCompilationContract.FromCompiled(
                identity,
                boundComposition);
        ArgumentNullException.ThrowIfNull(authoring);
        ArgumentNullException.ThrowIfNull(publication);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(metadataPlan);
        resolutionToken.EnsureValid(nameof(resolutionToken));
        if (metadataPlan.ResolutionToken != resolutionToken)
        {
            throw new ArgumentException(
                "Resolved capability and metadata plan must use the same publication token.",
                nameof(resolutionToken));
        }
        CapabilityPublicationCoherence.ValidateDecisions(identity, capabilityFingerprint, authoring, publication, evidence);
        CapabilityPublicationCoherence.ValidateCompilation(identity, boundComposition, effectiveCompilationContract,
            publication, evidence, metadataPlan.Definition, runtimeReferenceProof, memoryLayoutContext);
        MemoryLayoutContext = memoryLayoutContext;
        Identity = identity;
        CapabilityFingerprint = capabilityFingerprint;
        CompiledComposition = boundComposition;
        CompilationContract = effectiveCompilationContract;
        Authoring = authoring;
        Publication = publication;
        Evidence = evidence;
        MetadataPlan = metadataPlan;
        ResolutionToken = resolutionToken;
        RuntimeReferenceProof = runtimeReferenceProof;
    }

    /// <summary>Stable exact route identity.</summary>
    public CapabilityRouteIdentity Identity { get; }

    /// <summary>Reviewed capability-definition fingerprint.</summary>
    public string CapabilityFingerprint { get; }

    /// <summary>Exact compiled composition published by this capability.</summary>
    public CompiledComposition CompiledComposition { get; }

    /// <summary>Definition-level bounds which admitted this exact compilation.</summary>
    public CanonicalCapabilityCompilationContract CompilationContract { get; }

    /// <summary>Typed plan proof bound to this exact runtime-reference compilation.</summary>
    public RuntimeReferenceCompilationProof? RuntimeReferenceProof { get; }

    /// <summary>Read-only exact Standard location context; never used to authorize execution.</summary>
    public MemoryLayout.MemoryLayoutContextMap? MemoryLayoutContext { get; }

    /// <summary>
    /// Exact accepted General admission and input bindings, or null for non-General capabilities.
    /// </summary>
    public AcceptedGeneralExecutionPlan? GeneralExecutionPlan { get; private init; }

    /// <summary>Exact accepted CtrlRAM selections and advisory evidence, or null for other workflows.</summary>
    public AcceptedCtrlRamExecutionPlan? CtrlRamExecutionPlan { get; private init; }

    /// <summary>Shared UI/CLI authoring decision.</summary>
    public PinnedCapabilityDecision<CapabilityAuthoringAvailability> Authoring { get; }

    /// <summary>Independent publication decision.</summary>
    public PinnedCapabilityDecision<CapabilityPublicationStatus> Publication { get; }

    /// <summary>Independent evidence declaration.</summary>
    public PinnedCapabilityDecision<CapabilityEvidenceStatus> Evidence { get; }

    /// <summary>Canonical metadata plan bound to this publication.</summary>
    public ResolvedMetadataPlan MetadataPlan { get; }

    /// <summary>Unique token for this exact catalog publication.</summary>
    public ResolutionToken ResolutionToken { get; }

    /// <summary>Compiler-proved execution admission.</summary>
    public bool ExecutionAdmitted =>
        CapabilityPublicationCoherence.IsExecutionAdmitted(
            CompiledComposition);

    /// <summary>Binds one immutable General execution plan to this exact compiled capability.</summary>
    public ResolvedCapability BindGeneralExecutionPlan(AcceptedGeneralExecutionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return StringComparer.Ordinal.Equals(Identity.WorkflowId, ExperienceIds.GeneralMerge) ||
               StringComparer.Ordinal.Equals(Identity.WorkflowId, ExperienceIds.GeneralReplace)
            ? this with { GeneralExecutionPlan = plan }
            : throw new InvalidOperationException(
                "Only a General workflow capability may retain a General execution plan.");
    }

    /// <summary>Binds one immutable CtrlRAM execution plan to this exact compiled capability.</summary>
    public ResolvedCapability BindCtrlRamExecutionPlan(AcceptedCtrlRamExecutionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return StringComparer.Ordinal.Equals(Identity.WorkflowId, ExperienceIds.CtrlRamReplace)
            ? this with { CtrlRamExecutionPlan = plan }
            : throw new InvalidOperationException(
                "Only a CtrlRAM Replace capability may retain a CtrlRAM execution plan.");
    }
}

/// <summary>One immutable published catalog projection.</summary>
public sealed partial record CanonicalCapabilityCatalogSnapshot
{
    private readonly ReadOnlyDictionary<string, ResolvedCapability> _byRouteId;

    internal CanonicalCapabilityCatalogSnapshot(
        CanonicalCapabilityCatalogCandidate candidate,
        ResolutionToken resolutionToken)
    {
        CatalogId = candidate.CatalogId;
        CatalogVersion = candidate.CatalogVersion;
        SourceSha256 = candidate.SourceSha256;
        ResolutionToken = resolutionToken;
        Disclosure = candidate.Disclosure;
        FullImageMetadataPlans = Array.AsReadOnly([.. candidate.FullImageMetadataPlans
            .Select(plan => plan.Resolve(resolutionToken))]);

        var byRouteId = new Dictionary<string, ResolvedCapability>(StringComparer.Ordinal);
        foreach (CanonicalCapabilityDefinition definition in candidate.Definitions)
        {
            byRouteId.Add(definition.Identity.RouteId, new ResolvedCapability(definition, resolutionToken));
        }

        _byRouteId = new ReadOnlyDictionary<string, ResolvedCapability>(byRouteId);
        Capabilities = Array.AsReadOnly(
        [
            .. byRouteId.Values.OrderBy(
                static capability => capability.Identity.RouteId,
                StringComparer.Ordinal),
        ]);
        DynamicRoutes = Array.AsReadOnly(
        [
            .. candidate.DynamicDefinitions
                .Select(definition => new ResolvedCapabilityRoute(
                    definition,
                    resolutionToken))
                .OrderBy(static route => route.Identity.RouteId, StringComparer.Ordinal),
        ]);
        _dynamicByRouteId = new ReadOnlyDictionary<string, ResolvedCapabilityRoute>(
            DynamicRoutes.ToDictionary(
                static route => route.Identity.RouteId,
                StringComparer.Ordinal));
        SelectorPublication = CapabilitySelectorPublication.Create(
            resolutionToken,
            Capabilities,
            DynamicRoutes,
            Disclosure);
        CertificationIssues = Array.AsReadOnly(
        [
            .. Capabilities
                .Select(static capability => (
                    capability.Identity,
                    capability.Publication,
                    capability.Evidence))
                .Concat(DynamicRoutes.Select(static route => (
                    route.Identity,
                    route.Publication,
                    route.Evidence)))
                .Where(static route =>
                    route.Publication.Value == CapabilityPublicationStatus.Supported &&
                    route.Evidence.Value == CapabilityEvidenceStatus.Missing)
                .Select(static route => new CapabilityCatalogIssue(
                    CapabilityCatalogIssueCodes.SupportedWithoutEvidence,
                    "A supported route has no approved evidence declaration.",
                    route.Identity.RouteId)),
        ]);
    }

    /// <summary>Stable catalog id.</summary>
    public string CatalogId { get; }

    /// <summary>Published catalog version.</summary>
    public string CatalogVersion { get; }

    /// <summary>Hash of the exact source catalog.</summary>
    public string SourceSha256 { get; }

    /// <summary>Unique token for this publication.</summary>
    public ResolutionToken ResolutionToken { get; }

    internal CanonicalCapabilityDisclosure Disclosure { get; }

    /// <summary>Resolved exact routes in stable identity order.</summary>
    public IReadOnlyList<ResolvedCapability> Capabilities { get; }

    /// <summary>Read-only family views bound to this exact complete publication.</summary>
    public IReadOnlyList<ResolvedMetadataPlan> FullImageMetadataPlans { get; }

    /// <summary>Selector facts eagerly bound to this exact publication.</summary>
    public CapabilitySelectorPublication SelectorPublication { get; }

    /// <summary>Certification inconsistencies that do not rewrite Build admission.</summary>
    public IReadOnlyList<CapabilityCatalogIssue> CertificationIssues { get; }

    private readonly ReadOnlyDictionary<string, ResolvedCapabilityRoute> _dynamicByRouteId;

    /// <summary>Published definitions awaiting current-authoring compilation.</summary>
    public IReadOnlyList<ResolvedCapabilityRoute> DynamicRoutes { get; }

    internal bool TryGet(
        string routeId,
        out ResolvedCapability? capability)
    {
        return _byRouteId.TryGetValue(routeId, out capability);
    }

    internal bool TryGetDynamic(
        string routeId,
        out ResolvedCapabilityRoute? route)
    {
        return _dynamicByRouteId.TryGetValue(routeId, out route);
    }
}
