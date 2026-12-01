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
    /// <inheritdoc/>
    public virtual SourceEnvelopeExtent? SourceEnvelope => null;
    /// <inheritdoc/>
    public IReadOnlyList<IcPhysicalBankContext> BankInstances => [];
    /// <inheritdoc/>
    public virtual bool AllowsConditionalProcessor => false;
    /// <inheritdoc/>
    public virtual IReadOnlyList<string> ProcessorWriteViewIds => [];
    /// <inheritdoc/>
    public IReadOnlyList<FirmwareResolvedMetadataStructure> ResolvedMetadataStructures => ResolvedMap.ResolvedMetadataStructures;
    /// <inheritdoc/>
    public virtual IReferenceBankCompilationContext? BankReference => null;
}

public sealed partial class RuntimeReferenceBankReplaceV2CompilationContext
{
    /// <inheritdoc/>
    public override IReferenceBankCompilationContext BankReference => this;

    string IReferenceBankCompilationContext.DefinitionContentHash => Definition.ContentHash;
    long IReferenceBankCompilationContext.BankCapacityBytes => Definition.BankCapacityBytes;
    ByteRange IReferenceBankCompilationContext.LocalBankRange => Definition.LocalBankRange;
    BankReferenceFinalizationKind IReferenceBankCompilationContext.FinalizationKind => Definition.FinalizationKind;
    CompositionPlan IReferenceBankCompilationContext.CheckedPlan => CheckedPlan;
}
