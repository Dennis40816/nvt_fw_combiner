// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Capabilities;

internal static partial class IcCompilationContractTestFixture
{
    internal static IcCompilationIdentity Identity(string layout = "layout", char receipt = 'a',
        string memberId = "NT-SYNTHETIC")
    {
        string digest = new('a', 64);
        return new(new string(receipt, 64), new IcTreeSourceIdentity(digest, 1, 1),
            "ic/synthetic.yaml", digest, "binding", "rule", "plan", "naming", digest, layout, memberId);
    }

    internal static CompiledComposition Runtime(string workflow = ExperienceIds.CtrlRamReplace,
        string? changedFact = null)
    {
        CompiledComposition source = SyntheticRuntime(workflow, changedFact);
        IcPhysicalMapCompilationContext synthetic =
            (IcPhysicalMapCompilationContext)source.V2Details.Provenance.Context;
        IcPhysicalMapCompilationContext context = new(Identity(), workflow, "map", synthetic.Geometry, [],
            synthetic.TopologySelection, allowsConditionalProcessor: synthetic.AllowsConditionalProcessor,
            processorWriteViewIds: synthetic.ProcessorWriteViewIds,
            topologyRequirement: synthetic.TopologyRequirement);
        return Recontextualize(source, context);
    }

    internal static IcCompilationIdentity OtherTree(IcCompilationIdentity identity)
    {
        return new(identity.ReceiptSha256, new IcTreeSourceIdentity(new string('b', 64), 1, 1), identity.SourcePath,
            identity.SourceH1, identity.BindingId, identity.RuleId, identity.PlanId, identity.NamingId, identity.UnitH3,
            identity.LayoutId, identity.MemberId);
    }

    internal static CompiledComposition OtherTreeRuntime()
    {
        CompiledComposition source = Runtime();
        IcPhysicalMapCompilationContext physical = (IcPhysicalMapCompilationContext)source.V2Details.Provenance.Context;
        return Recontextualize(source, new IcPhysicalMapCompilationContext(OtherTree(physical.IcIdentity!),
            physical.ModeId, physical.MapId, physical.Geometry, physical.Banks, physical.TopologySelection,
            allowsConditionalProcessor: physical.AllowsConditionalProcessor,
            processorWriteViewIds: physical.ProcessorWriteViewIds, topologyRequirement: physical.TopologyRequirement));
    }

    internal static CompiledComposition SyntheticRuntime(string workflow, string? changedFact)
    {
        return CompositionRunRequestV2TestSupport.CreateRuntimeReferenceCandidate(
            modeId: workflow, experienceId: workflow,
            sourceArtifactClass: CompiledInputArtifactClass.CtrlRamReplacement,
            processorId: "nfc.synthetic.postbuild",
            processorToolBindingId: changedFact == "tool" ? "foreign-tool" : "synthetic-postbuild-tool",
            processorWriteSectionId: changedFact == "section" ? "foreign-section" : null,
            processorAdditionalWriteRanges: changedFact == "write" ? [new ByteRange(0, 4)] : null,
            requestedTopology: changedFact == "topology"
                ? new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "selection") : null);
    }

    internal static CompiledComposition Recontextualize(CompiledComposition source, V2CompilationContext context,
        CompositionPlan? plan = null, CompiledProfilePromotion? promotion = null,
        CompiledRegionAccessContract? regionAccessContract = null)
    {
        V2CompiledCompositionDetails details = source.V2Details;
        V2CompilationProvenance provenance = new(context.IcIdentity!, context,
            promotion ?? details.Provenance.Promotion, details.Provenance.ProfileEvidenceRefs,
            details.Provenance.ValidationRequirements, []);
        return CompiledComposition.CreateV2(plan ?? source.Plan, new V2CompiledCompositionDetails(
            details.ProfileId, details.ProfileVersion, context.ModeId, details.CompositionKind,
            provenance, details.InputContract, regionAccessContract ?? details.RegionAccessContract, details.OutputNamingRequirement,
            details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab));
    }

    internal static (CompiledComposition Composition, FirmwareImageMap Map) Static(
        string workflow = ExperienceIds.StandardMerge, char receipt = 'a', string mapId = "map", long metadataStart = 0,
        string deliveryTemplate = "{ic}_A.bin")
    {
        FirmwareMetadataStructureDefinition definition = new("synthetic-metadata", 1,
            [new FirmwareMetadataField("value", 0, 1, FirmwareMetadataEncoding.UnsignedInteger,
                FirmwareMetadataByteOrder.LittleEndian)], []);
        FirmwareMetadataStructure structure = new("synthetic-structure", "input", definition,
            new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange("flash", new ByteRange(metadataStart, 1)), "root"));
        FirmwareRegion region = new("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
            new ByteRange(0, 8), FirmwareWriteConstraint.ExplicitRange);
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect(mapId, "flash",
            new FirmwareMapApplicability(["NT-SYNTHETIC"], [workflow], TopologyRequirement.NoTopologyConstraint(), 8),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", [region], ["synthetic-evidence"])],
            [new FirmwareMetadataSet("metadata", [structure], ["synthetic-evidence"])], ["synthetic-evidence"]);
        IcPhysicalMapCompilationContext context = new(Identity(receipt: receipt), workflow, mapId,
            map.Geometry, [], topologyRequirement: map.Applicability.TopologyRequirement, metadataMap: map);
        V2CompilationProvenance provenance = new(context.IcIdentity!, context,
            new CompiledProfilePromotion(CompiledProfilePromotionStage.Compilable, []), ["synthetic-evidence"], [], []);
        CompiledAdditionalDelivery[] deliveries = workflow == ExperienceIds.AbMerge
            ? [new CompiledAdditionalDelivery(CompiledAdditionalDelivery.AbAFlashCodeKind, new ByteRange(0, 4),
                deliveryTemplate, ["ic"])] : [];
        V2CompiledCompositionDetails details = new("synthetic-profile", "1.0.0", workflow, CompositionKind.Merge,
            provenance, Inputs(8), new CompiledRegionAccessContract([], []),
            new CompiledOutputNamingRequirement("synthetic.bin", false, CompiledOutputInvalidCharacterPolicy.Reject, []),
            additionalDeliveries: deliveries);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 8, 0),
            [new AddressSpace("input", 8, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", 8, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 10, "input", new ByteRange(0, 8), "output-image",
                new ByteRange(0, 8), OverlapPolicy.Reject, "Copy the synthetic input.")]);
        return (CompiledComposition.CreateV2(plan, details), map);
    }

    internal static CompiledInputContract Inputs(long capacity)
    {
        return new([CompiledInputSlotTestFactory.Create("input", "input", CompiledInputArtifactClass.Auxiliary,
            true, CompiledInputSlotCardinality.ExactlyOne, [".bin"],
            new CompiledExactResolvedMapCapacityInputLengthRequirement(capacity), new CompiledNoInputNormalization())],
            [new CompiledInputSpaceBinding("input", "input", CompiledInputInstancePolicy.Singleton)]);
    }

    internal static MetadataPlanDefinition Metadata(CompiledComposition composition, FirmwareImageMap map)
    {
        IcPhysicalMapCompilationContext context = (IcPhysicalMapCompilationContext)composition.V2Details.Provenance.Context;
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanSourceIdentity source = MetadataPlanSourceIdentity.ForIcSource(composition.V2Details.ProfileId,
            composition.V2Details.ProfileVersion, context.IcIdentity!);
        MetadataPlanEntry entry = MetadataPlanEntry.ForIcContext("metadata", "input", "input", context, map, binding, binding.Value.Structures[0],
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")],
            [MetadataReferencePurpose.Inspection], ["synthetic-evidence"], source);
        return new([entry], source);
    }

    internal static ResolvedCapabilityRoute Route(CompiledComposition composition, IEnumerable<string>? bindings = null,
        string? declaredLogicalFamilyId = null, string? mapId = null)
    {
        string workflow = composition.V2Details.ExperienceId;
        bool logical = workflow == ExperienceIds.GeneralMerge;
        IPhysicalCompilationContext? physical = composition.V2Details.Provenance.Context as IPhysicalCompilationContext;
        string semantic = logical ? CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId
            : physical?.BankReference is not null ? CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId
            : workflow == ExperienceIds.CtrlRamReplace
                ? CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId
                : CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId;
        string countVariant = workflow == ExperienceIds.AbMerge && physical?.TopologySelection is null ? "selector-free" : "1-ic";
        CapabilityRouteIdentity identity = new("NT-SYNTHETIC", workflow, countVariant, mapId ?? physical?.MapId ?? "generic");
        CanonicalCapabilityCompilationContract contract = new(composition.V2Details.ProfileId,
            composition.V2Details.ProfileVersion,
            physical?.BankReference?.DefinitionContentHash ?? composition.V2Details.Provenance.DefinitionContentHash,
            [identity.MapVariant], semantic, bindings, logical, declaredLogicalFamilyId)
        {
            IcSourceTree = composition.V2Details.Provenance.IcIdentity?.Tree,
        };
        string fingerprint = CapabilityDefinitionFingerprint.Compute(identity, contract.ProfileId, contract.ProfileVersion,
            contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId, contract.SemanticBindingIds);
        return new(new CanonicalDynamicCapabilityDefinition(identity, fingerprint, contract,
            new("decision:authoring", identity.RouteId, fingerprint, CapabilityAuthoringAvailability.Available, "owner:synthetic-test"),
            new("decision:publication", identity.RouteId, fingerprint, CapabilityPublicationStatus.Candidate, "owner:synthetic-test"),
            new("decision:evidence", identity.RouteId, fingerprint, CapabilityEvidenceStatus.ContractOnly, "owner:synthetic-test")),
            new ResolutionToken("synthetic:ic-context"));
    }
}
