using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Policy-bound capability whose exact composition is compiled from current authoring state.</summary>
public sealed record CanonicalDynamicCapabilityDefinition
{
    /// <summary>Creates one reviewed dynamic capability definition.</summary>
    public CanonicalDynamicCapabilityDefinition(
        CapabilityRouteIdentity identity,
        string capabilityFingerprint,
        CanonicalCapabilityCompilationContract compilationContract,
        PinnedCapabilityDecision<CapabilityAuthoringAvailability> authoring,
        PinnedCapabilityDecision<CapabilityPublicationStatus> publication,
        PinnedCapabilityDecision<CapabilityEvidenceStatus> evidence,
        CapabilityNumberChoice? numberChoice = null,
        CapabilityTopologyChoice? abMergeTopologyChoice = null,
        MemoryLayout.MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(compilationContract);
        ValidateFingerprint(capabilityFingerprint);
        string expectedFingerprint = CapabilityDefinitionFingerprint.Compute(
            identity,
            compilationContract.ProfileId,
            compilationContract.ProfileVersion,
            compilationContract.TrustedDefinitionSha256,
            compilationContract.AllowedMapVariantIds,
            compilationContract.CompilerSemanticId,
            compilationContract.SemanticBindingIds);
        if (!StringComparer.Ordinal.Equals(
                capabilityFingerprint,
                expectedFingerprint))
        {
            throw new ArgumentException(
                "Dynamic capability fingerprint does not match its compilation contract.",
                nameof(capabilityFingerprint));
        }

        ValidateDecision(identity, capabilityFingerprint, authoring);
        ValidateDecision(identity, capabilityFingerprint, publication);
        ValidateDecision(identity, capabilityFingerprint, evidence);
        bool requiresNumberChoice = StringComparer.Ordinal.Equals(
            identity.WorkflowId,
            ExperienceIds.GeneralReplace);
        if (requiresNumberChoice != (numberChoice is not null))
        {
            throw new ArgumentException(
                "Only General Replace dynamic routes require one typed IC-number choice.",
                nameof(numberChoice));
        }
        if (numberChoice is not null &&
            (string.IsNullOrWhiteSpace(numberChoice.Token) ||
             string.IsNullOrWhiteSpace(numberChoice.DisplayLabel)))
        {
            throw new ArgumentException(
                "A dynamic route IC-number choice requires a token and display label.",
                nameof(numberChoice));
        }
        AbMergeTopologyChoiceProjection.ValidateDefinition(identity, abMergeTopologyChoice);
        MemoryLayout.MemoryLayoutContextMap.ValidateBinding(identity, compilationContract, memoryLayoutContext);
        MemoryLayoutContext = memoryLayoutContext;
        AbMergeTopologyChoice = abMergeTopologyChoice;
        Identity = identity;
        CapabilityFingerprint = capabilityFingerprint;
        CompilationContract = compilationContract;
        Authoring = authoring;
        Publication = publication;
        Evidence = evidence;
        NumberChoice = numberChoice;
    }

    /// <summary>Stable exact route identity.</summary>
    public CapabilityRouteIdentity Identity { get; }

    /// <summary>Reviewed complete capability-definition identity.</summary>
    public string CapabilityFingerprint { get; }

    /// <summary>Bounds for one exact per-authoring compilation.</summary>
    public CanonicalCapabilityCompilationContract CompilationContract { get; }

    /// <summary>Shared authoring decision.</summary>
    public PinnedCapabilityDecision<CapabilityAuthoringAvailability> Authoring { get; }

    /// <summary>Independent publication decision.</summary>
    public PinnedCapabilityDecision<CapabilityPublicationStatus> Publication { get; }

    /// <summary>Independent evidence decision.</summary>
    public PinnedCapabilityDecision<CapabilityEvidenceStatus> Evidence { get; }

    /// <summary>Typed workflow-scoped count choice, when the route requires one.</summary>
    public CapabilityNumberChoice? NumberChoice { get; }

    /// <summary>Profile-derived AB topology choice; null for selector-free or non-AB routes.</summary>
    public CapabilityTopologyChoice? AbMergeTopologyChoice { get; }

    /// <summary>Exact read-only Standard context, independently bound from Report metadata.</summary>
    public MemoryLayout.MemoryLayoutContextMap? MemoryLayoutContext { get; }

    private static void ValidateFingerprint(string fingerprint)
    {
        ArgumentNullException.ThrowIfNull(fingerprint);
        if (!CapabilityRouteIdentity.IsSha256(fingerprint))
        {
            throw new ArgumentException(
                "Dynamic capabilities require a lowercase SHA-256 definition fingerprint.",
                nameof(fingerprint));
        }
    }

    private static void ValidateDecision<TValue>(
        CapabilityRouteIdentity identity,
        string fingerprint,
        PinnedCapabilityDecision<TValue> decision)
        where TValue : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (!StringComparer.Ordinal.Equals(identity.RouteId, decision.RouteId) ||
            !StringComparer.Ordinal.Equals(fingerprint, decision.CapabilityFingerprint))
        {
            throw new ArgumentException(
                "Dynamic capability decisions must pin the current route and definition fingerprint.",
                nameof(decision));
        }
    }
}

/// <summary>Published definition snapshot awaiting one exact compilation.</summary>
public sealed record ResolvedCapabilityRoute
{
    internal ResolvedCapabilityRoute(
        CanonicalDynamicCapabilityDefinition definition,
        ResolutionToken resolutionToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        resolutionToken.EnsureValid(nameof(resolutionToken));
        Identity = definition.Identity;
        CapabilityFingerprint = definition.CapabilityFingerprint;
        CompilationContract = definition.CompilationContract;
        Authoring = definition.Authoring;
        Publication = definition.Publication;
        Evidence = definition.Evidence;
        NumberChoice = definition.NumberChoice;
        AbMergeTopologyChoice = definition.AbMergeTopologyChoice;
        MemoryLayoutContext = definition.MemoryLayoutContext;
        ResolutionToken = resolutionToken;
    }

    /// <summary>Stable exact route identity.</summary>
    public CapabilityRouteIdentity Identity { get; }

    /// <summary>Reviewed complete capability-definition identity.</summary>
    public string CapabilityFingerprint { get; }

    /// <summary>Bounds for the one accepted compilation.</summary>
    public CanonicalCapabilityCompilationContract CompilationContract { get; }

    /// <summary>Shared authoring decision.</summary>
    public PinnedCapabilityDecision<CapabilityAuthoringAvailability> Authoring { get; }

    /// <summary>Independent publication decision.</summary>
    public PinnedCapabilityDecision<CapabilityPublicationStatus> Publication { get; }

    /// <summary>Independent evidence decision.</summary>
    public PinnedCapabilityDecision<CapabilityEvidenceStatus> Evidence { get; }

    /// <summary>Typed workflow-scoped count choice, when the route requires one.</summary>
    public CapabilityNumberChoice? NumberChoice { get; }

    /// <summary>Profile-derived AB topology disclosure from this exact publication.</summary>
    public CapabilityTopologyChoice? AbMergeTopologyChoice { get; }

    /// <summary>Exact context retained by this publication.</summary>
    public MemoryLayout.MemoryLayoutContextMap? MemoryLayoutContext { get; }

    /// <summary>Publication identity shared by the resulting capability.</summary>
    public ResolutionToken ResolutionToken { get; }

    /// <summary>Binds one compiler-produced artifact to this definition and publication.</summary>
    public ResolvedCapability BindCompilation(
        CompiledComposition composition,
        MetadataPlanDefinition? metadataPlan = null,
        RuntimeReferenceCompilationProof? runtimeReferenceProof = null)
    {
        ArgumentNullException.ThrowIfNull(composition);
        // An already-bound foreign artifact must refuse before the Domain fingerprint comparison.
        CompilationContract.ValidateCompilationSource(composition.V2Details.Provenance);
        MetadataPlanDefinition resolvedMetadataPlan =
            metadataPlan ?? MetadataPlanDefinition.Empty;
        CompiledComposition bound = composition.BindCapabilityFingerprint(
            CapabilityFingerprint);
        WorkflowIcNumberChoiceProjection.ValidateCompilation(NumberChoice, bound);
        AbMergeTopologyChoiceProjection.ValidateCompilation(Identity, bound);
        RuntimeReferenceCompilationProof? boundRuntimeReferenceProof =
            runtimeReferenceProof?.BindCapabilityCompilation(
                composition,
                bound);
        CompilationContract.ValidateCompilation(
            Identity,
            bound,
            resolvedMetadataPlan,
            boundRuntimeReferenceProof,
            MemoryLayoutContext);
        return new ResolvedCapability(
            Identity,
            CapabilityFingerprint,
            bound,
            Authoring,
            Publication,
            Evidence,
            resolvedMetadataPlan.Resolve(ResolutionToken),
            ResolutionToken,
            CompilationContract,
            boundRuntimeReferenceProof,
            MemoryLayoutContext);
    }
}

/// <summary>Result of resolving a definition before dynamic compilation.</summary>
public sealed record CapabilityRouteResolutionResult(
    ResolvedCapabilityRoute? Route,
    CapabilityCatalogIssue? Issue)
{
    /// <summary>True only when the route is available for authoring.</summary>
    public bool Succeeded => Route is not null && Issue is null;
}
