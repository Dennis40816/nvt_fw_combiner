using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>
/// One shared admission rule for route, executable, decisions, and the exact
/// profile-owned metadata bindings published as a capability.
/// </summary>
internal static class CapabilityPublicationCoherence
{
    internal static TopologySelection? GetAcceptedAbMergeTopologySelection(
        ResolvedCapability capability)
    {
        ArgumentNullException.ThrowIfNull(capability);
        return capability.CompiledComposition.V2Details.Provenance.Context is
            IPhysicalCompilationContext mapContext
                ? mapContext.TopologySelection
                : throw new InvalidOperationException(
                    "Accepted AB Merge execution requires one map-bound compiled capability.");
    }

    internal static bool IsExecutionAdmitted(
        CompiledComposition composition)
    {
        ArgumentNullException.ThrowIfNull(composition);
        return composition.Eligibility != CompiledCompositionEligibility.InputInspectionOnly &&
               (composition.IsV2BankReplaceCandidate ||
               composition.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable ||
               (composition.Eligibility ==
                   CompiledCompositionEligibility.V2PlanCompiled &&
               composition.V2Details.Provenance.Promotion.Stage ==
                   CompiledProfilePromotionStage.ExecutableCandidate &&
               (composition.V2Details.Provenance.Context is LogicalOutputV2CompilationContext ||
                (composition.V2Details.Provenance.Context.ContractFacts.Kind == V2CompilationContextKind.RuntimeReferenceReplace &&
                    composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: null }) ||
                composition.IsV2AbFunctionOpenCandidate ||
                composition.IsV2StandardMergeOpenCandidate)));
    }

    internal static void ValidateDecisions(
        CapabilityRouteIdentity identity, string capabilityFingerprint,
        PinnedCapabilityDecision<CapabilityAuthoringAvailability> authoring,
        PinnedCapabilityDecision<CapabilityPublicationStatus> publication,
        PinnedCapabilityDecision<CapabilityEvidenceStatus> evidence)
    {
        ValidateDecision(identity, capabilityFingerprint, authoring, "authoring decision");
        ValidateDecision(identity, capabilityFingerprint, publication, "publication decision");
        ValidateDecision(identity, capabilityFingerprint, evidence, "evidence decision");
    }

    internal static void ValidateCompilation(
        CapabilityRouteIdentity identity,
        CompiledComposition compiledComposition,
        CanonicalCapabilityCompilationContract compilationContract,
        PinnedCapabilityDecision<CapabilityPublicationStatus> publication,
        PinnedCapabilityDecision<CapabilityEvidenceStatus> evidence,
        MetadataPlanDefinition metadataPlan,
        RuntimeReferenceCompilationProof? runtimeReferenceProof = null,
        MemoryLayout.MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        compilationContract.ValidateCompilation(identity, compiledComposition, metadataPlan, runtimeReferenceProof, memoryLayoutContext);
        if (compiledComposition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null } &&
            (publication.Value != CapabilityPublicationStatus.Candidate || evidence.Value != CapabilityEvidenceStatus.ContractOnly))
        {
            throw new ArgumentException("AB Replace candidate cannot inherit a parent profile's publication or Golden status.");
        }
        ValidateOutputNamingMetadata(compiledComposition.V2Details, metadataPlan.Entries);
    }

    private static void ValidateDecision<TValue>(
        CapabilityRouteIdentity identity,
        string capabilityFingerprint,
        PinnedCapabilityDecision<TValue> decision,
        string label)
        where TValue : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (!StringComparer.Ordinal.Equals(decision.RouteId, identity.RouteId) ||
            !StringComparer.Ordinal.Equals(
                decision.CapabilityFingerprint,
                capabilityFingerprint))
        {
            throw new ArgumentException(
                $"Capability {label} must pin the current route id and capability fingerprint.",
                nameof(decision));
        }
    }

    private static void ValidateOutputNamingMetadata(
        V2CompiledCompositionDetails details,
        IReadOnlyList<MetadataPlanEntry> metadataEntries)
    {
        if (details.OutputNamingRequirement.RuleId is null)
        {
            return;
        }

        IPhysicalCompilationContext mapContext =
            details.Provenance.Context as IPhysicalCompilationContext ??
            throw new ArgumentException(
                "Typed metadata-backed output naming requires a compiled resolved map.",
                nameof(details));
        foreach (CompiledOutputTokenRequirement requirement in
                 details.OutputNamingRequirement.TokenRequirements.Where(
                     static requirement => requirement.SourceKind is
                         CompiledOutputTokenSourceKind.DpcmiVersion or
                         CompiledOutputTokenSourceKind.FirmwareConfigTpVersion))
        {
            MetadataPlanEntry? entry = metadataEntries.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(
                    candidate.BindingId,
                    requirement.MetadataBindingId));
            CompiledInputSpaceBinding? inputBinding =
                details.InputContract.SpaceBindings.SingleOrDefault(candidate =>
                    StringComparer.Ordinal.Equals(
                        candidate.AddressSpaceId,
                        requirement.MetadataSpaceId));
            string expectedStructureId =
                requirement.SourceKind ==
                    CompiledOutputTokenSourceKind.DpcmiVersion
                ? DpcmiMetadataContract.StructureId
                : FirmwareConfigGeneralParametersContract.StructureId;
            if (entry is null ||
                inputBinding is null ||
                !entry.Purposes.Contains(MetadataReferencePurpose.OutputNaming) ||
                !StringComparer.Ordinal.Equals(
                    entry.StructureDefinition.Definition.DefinitionId,
                    expectedStructureId) ||
                !StringComparer.Ordinal.Equals(
                    entry.SpaceId,
                    requirement.MetadataSpaceId) ||
                !StringComparer.Ordinal.Equals(
                    entry.SlotId,
                    inputBinding.SlotId) ||
                !entry.MatchesCompilationContext(mapContext))
            {
                throw new ArgumentException(
                    $"Capability metadata plan does not retain the exact compiled output-naming binding '{requirement.MetadataBindingId}'.",
                    nameof(metadataEntries));
            }
        }
    }
}
