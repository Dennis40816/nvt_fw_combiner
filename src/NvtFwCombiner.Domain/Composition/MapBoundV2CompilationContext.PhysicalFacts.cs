// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

public abstract partial class MapBoundV2CompilationContext
{
    /// <inheritdoc/>
    public string MapId => ResolvedMap.ImageMap.MapId;
    /// <inheritdoc/>
    public string? DisplayName => ResolvedMap.DisplayName;
    /// <inheritdoc/>
    public FirmwareMapGeometry Geometry => ResolvedMap.ImageMap.Geometry;
    /// <inheritdoc/>
    public long CapacityBytes => ResolvedMap.CapacityBytes;
    /// <inheritdoc/>
    public TopologySelection? TopologySelection => ResolvedMap.TopologySelection;
    /// <inheritdoc/>
    public TopologyRequirement TopologyRequirement => ResolvedMap.ImageMap.Applicability.TopologyRequirement;
    /// <inheritdoc/>
    public FirmwareNvtEndFlagResolution NvtEndFlagResolution => ResolvedMap.NvtEndFlagResolution;
    SourceEnvelopeExtent? IPhysicalCompilationContext.SourceEnvelope => this switch
    {
        ResolvedMapV2CompilationContext resolved => resolved.SourceEnvelope,
        RuntimeReferenceReplaceV2CompilationContext runtime => runtime.SourceEnvelope,
        RuntimeReferenceBankReplaceV2CompilationContext bank => bank.SourceEnvelope,
        _ => null,
    };
    IReadOnlyList<IcPhysicalBankContext> IPhysicalCompilationContext.BankInstances =>
        Array.AsReadOnly<IcPhysicalBankContext>([.. Geometry.Regions
            .Where(static region => region.RegionId is "a-bank" or "b-bank")
            .Select(static region => new IcPhysicalBankContext(region.RegionId, region.RegionId, region.Range))]);
    bool IPhysicalCompilationContext.AllowsConditionalProcessor =>
        this is RuntimeReferenceReplaceV2CompilationContext { AllowsConditionalProcessor: true };
    IReadOnlyList<string> IPhysicalCompilationContext.ProcessorWriteViewIds =>
        this is RuntimeReferenceReplaceV2CompilationContext runtime ? runtime.ProcessorWriteViewIds : [];
    /// <inheritdoc/>
    public IReadOnlyList<FirmwareResolvedMetadataStructure> ResolvedMetadataStructures => ResolvedMap.ResolvedMetadataStructures;
    IReferenceBankCompilationContext? IPhysicalCompilationContext.BankReference =>
        this as IReferenceBankCompilationContext;
}

public sealed partial class RuntimeReferenceBankReplaceV2CompilationContext
{
    string IReferenceBankCompilationContext.DefinitionContentHash => Definition.ContentHash;
    long IReferenceBankCompilationContext.BankCapacityBytes => Definition.BankCapacityBytes;
    ByteRange IReferenceBankCompilationContext.LocalBankRange => Definition.LocalBankRange;
    BankReferenceFinalizationKind IReferenceBankCompilationContext.FinalizationKind => Definition.FinalizationKind;
    CompositionPlan IReferenceBankCompilationContext.CheckedPlan => CheckedPlan;
}
