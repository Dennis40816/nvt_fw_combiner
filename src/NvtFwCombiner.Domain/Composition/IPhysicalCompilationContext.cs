// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Canonical physical facts, independent of firmware-family custody.</summary>
public interface IPhysicalCompilationContext
{
    /// <summary>Exact declared map identifier.</summary>
    string MapId { get; }
    /// <summary>Declared physical map label, when available.</summary>
    string? DisplayName { get; }
    /// <summary>One checked physical geometry; never a second copy of its regions.</summary>
    FirmwareMapGeometry Geometry { get; }
    /// <summary>Exact physical template capacity, independent of a source envelope.</summary>
    long CapacityBytes { get; }
    /// <summary>Declared IC member.</summary>
    string MemberId { get; }
    /// <summary>Compilation workflow.</summary>
    string ModeId { get; }
    /// <summary>Requested or explicitly derived topology.</summary>
    TopologySelection? TopologySelection { get; }
    /// <summary>Declared topology constraint, or null when unavailable.</summary>
    TopologyRequirement? TopologyRequirement { get; }
    /// <summary>Declared end-flag outcome; unresolved never grants a compatibility read.</summary>
    FirmwareNvtEndFlagResolution NvtEndFlagResolution { get; }
    /// <summary>Actual source extent, separate from template capacity.</summary>
    SourceEnvelopeExtent? SourceEnvelope { get; }
    /// <summary>Declared bank instances, including preserved banks.</summary>
    IReadOnlyList<IcPhysicalBankContext> BankInstances { get; }
    /// <summary>Whether the compilation permits a mapping-triggered processor.</summary>
    bool AllowsConditionalProcessor { get; }
    /// <summary>Exact processor write-view authority.</summary>
    IReadOnlyList<string> ProcessorWriteViewIds { get; }
    /// <summary>Exact captured metadata outcomes retained as reference write authority.</summary>
    IReadOnlyList<FirmwareResolvedMetadataStructure> ResolvedMetadataStructures { get; }
    /// <summary>Checked per-bank reference obligations, when present.</summary>
    IReferenceBankCompilationContext? BankReference { get; }
}

/// <summary>One checked assembly of immutable local reference compilations.</summary>
public interface IReferenceBankCompilationContext
{
    /// <summary>Exact layout compilation retained as relocation authority.</summary>
    CompiledComposition LayoutComposition { get; }
    /// <summary>Full immutable input reference.</summary>
    FirmwareArtifactIdentity Reference { get; }
    /// <summary>Selected bank obligations in deterministic order.</summary>
    IReadOnlyList<CompiledReferenceBank> Banks { get; }
    /// <summary>Definition closure, never a fabricated family hash.</summary>
    string DefinitionContentHash { get; }
    /// <summary>Full capacity of one AB bank.</summary>
    long BankCapacityBytes { get; }
    /// <summary>Local composition slice in bank-relative coordinates.</summary>
    ByteRange LocalBankRange { get; }
    /// <summary>Declared finalization semantics.</summary>
    BankReferenceFinalizationKind FinalizationKind { get; }
    /// <summary>Exact compiler-created assembly plan.</summary>
    internal CompositionPlan CheckedPlan { get; }
}
