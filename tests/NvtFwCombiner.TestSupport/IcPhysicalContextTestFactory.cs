using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.TestSupport;

/// <summary>Builds the IC physical context that production compiles, from a synthetic resolved map.</summary>
public static class IcPhysicalContextTestFactory
{
    /// <summary>Creates a synthetic IC selection with a single admitted document.</summary>
    public static IcCompilationIdentity Identity(string memberId = "NT-SYNTHETIC",
        string layout = "layout", char receipt = 'a')
    {
        string digest = new('a', 64);
        IcSourceReceipt source = new(new string(receipt, 64),
            new IcTreeSourceIdentity(digest, 1, 1), "ic/synthetic.yaml", digest, digest);
        return new(source, "binding", "rule", "plan", "naming", layout, memberId);
    }

    internal static IcPhysicalMapCompilationContext FromResolvedMap(
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved,
        SourceEnvelopeExtent? sourceEnvelope = null,
        bool allowsConditionalProcessor = false,
        IEnumerable<string>? processorWriteViewIds = null,
        IcCompilationIdentity? identity = null,
        string? modeId = null,
        IEnumerable<IcPhysicalBankContext>? banks = null)
    {
        // An IC physical context admits only the three physical workflows.
        string workflow = modeId ?? (resolved.ModeId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge or
            ExperienceIds.CtrlRamReplace ? resolved.ModeId : ExperienceIds.StandardMerge);
        FirmwareResolvedMetadataStructure[] metadata = [.. resolved.ResolvedMetadataStructures];
        return new IcPhysicalMapCompilationContext(identity ?? Identity(resolved.MemberId), workflow,
            resolved.ImageMap.MapId, resolved.ImageMap.Geometry, banks ?? [], resolved.TopologySelection, sourceEnvelope,
            allowsConditionalProcessor, processorWriteViewIds,
            topologyRequirement: resolved.ImageMap.Applicability.TopologyRequirement,
            nvtEndFlagResolution: resolved.NvtEndFlagResolution.Succeeded ? resolved.NvtEndFlagResolution : null,
            resolvedMetadataStructures: metadata, displayName: resolved.DisplayName, metadataMap: resolved.ImageMap,
            capturedArtifacts: [.. metadata.Select(static structure => structure.ArtifactIdentity).Distinct()],
            resolvedMap: resolved);
    }

    internal static V2CompilationProvenance Provenance(
        V2CompilationContext context,
        CompiledProfilePromotion promotion,
        IEnumerable<string> evidenceRefs,
        IEnumerable<CompiledValidationRequirement>? validationRequirements = null)
    {
        return new V2CompilationProvenance(context.IcIdentity!, context, promotion, evidenceRefs,
            validationRequirements ?? [], []);
    }
}
