// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>One declared bank instance in the IC physical address space.</summary>
public sealed record IcPhysicalBankContext(string BankId, string RegionId, ByteRange Range);

/// <summary>Physical IC compilation facts without a fabricated firmware family resolution.</summary>
public sealed partial class IcPhysicalMapCompilationContext : V2CompilationContext, IPhysicalCompilationContext
{
    internal IcPhysicalMapCompilationContext(IcCompilationIdentity identity, string modeId,
        string mapId, FirmwareMapGeometry geometry, IEnumerable<IcPhysicalBankContext> banks,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null,
        bool allowsConditionalProcessor = false, IEnumerable<string>? processorWriteViewIds = null,
        IcReferenceBankCompilationContext? bankReference = null,
        TopologyRequirement? topologyRequirement = null, FirmwareNvtEndFlagResolution? nvtEndFlagResolution = null,
        IEnumerable<FirmwareResolvedMetadataStructure>? resolvedMetadataStructures = null, string? displayName = null,
        FirmwareImageMap? metadataMap = null, FirmwareArtifactIdentity? metadataArtifactIdentity = null,
        IEnumerable<FirmwareArtifactIdentity>? capturedArtifacts = null,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? resolvedMap = null, int? declaredChipCount = null)
        : base(identity, modeId)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(banks);
        if (modeId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge or
            ExperienceIds.CtrlRamReplace))
        {
            throw new ArgumentException("An IC physical context requires a physical workflow.", nameof(modeId));
        }
        MapId = RequiredValue.NotBlank(mapId);
        IcPhysicalBankContext[] snapshot = ImmutableReferenceSnapshot.CreateUnique(banks,
            static bank => bank.BankId, "IC banks require unique identifiers.",
            "IC banks require unique identifiers.", StringComparer.Ordinal);
        foreach (IcPhysicalBankContext bank in snapshot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(bank.BankId);
            FirmwareRegion? region = geometry.Regions.FirstOrDefault(region => region.RegionId == bank.RegionId);
            if (region is null || region.Range != bank.Range)
            {
                throw new ArgumentException("IC bank ranges must equal their declared physical region.", nameof(banks));
            }
        }
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(left.BankId, right.BankId));
        for (int index = 0; index < snapshot.Length; index++)
        {
            IcPhysicalBankContext bank = snapshot[index];
            if (snapshot.Skip(index + 1).Any(other =>
                bank.Range.Start < other.Range.EndExclusive && other.Range.Start < bank.Range.EndExclusive))
            {
                throw new ArgumentException("IC bank ranges must not overlap.", nameof(banks));
            }
        }
        if (sourceEnvelope is not null && (sourceEnvelope.LayoutTemplateMapId != mapId ||
            sourceEnvelope.LayoutTemplateCapacity != geometry.CapacityBytes ||
            !geometry.Regions.Any(region => region.RegionId == sourceEnvelope.RootRegionId &&
                region.ParentRegionId is null && region.Range.Start == 0)))
        {
            throw new ArgumentException("The source envelope must retain its exact IC map template.", nameof(sourceEnvelope));
        }
        string[] writeViews = SnapshotProcessorWriteViews(modeId, geometry, sourceEnvelope,
            allowsConditionalProcessor, processorWriteViewIds);
        bankReference?.ValidatePhysicalContext(identity, modeId, mapId, geometry, snapshot, sourceEnvelope,
            topologySelection, topologyRequirement, nvtEndFlagResolution ?? FirmwareNvtEndFlagResolution.Unresolved);
        ValidateDeclarations(geometry, topologyRequirement, topologySelection, nvtEndFlagResolution, displayName);
        DisplayName = displayName;
        CapturedArtifacts = SnapshotCapturedArtifacts(capturedArtifacts ?? []);
        MetadataMap = metadataMap;
        ResolvedMetadataStructures = SnapshotResolvedMetadata(mapId, geometry, identity.MemberId, modeId,
            topologySelection, metadataMap, metadataArtifactIdentity, resolvedMetadataStructures ?? [], sourceEnvelope, CapturedArtifacts);
        TopologyRequirement = topologyRequirement;
        NvtEndFlagResolution = nvtEndFlagResolution ?? FirmwareNvtEndFlagResolution.Unresolved;
        AllowsConditionalProcessor = allowsConditionalProcessor;
        ProcessorWriteViewIds = Array.AsReadOnly(writeViews);
        BankReference = bankReference;
        Geometry = geometry;
        Banks = Array.AsReadOnly(snapshot);
        TopologySelection = topologySelection;
        SourceEnvelope = sourceEnvelope;
        ResolvedMap = resolvedMap;
        DeclaredChipCount = declaredChipCount;
    }

    /// <summary>Declared canonical route map identity, separate from the selected IC layout identity.</summary>
    public string MapId { get; }
    /// <summary>Checked physical geometry in its named address space.</summary>
    public FirmwareMapGeometry Geometry { get; }
    /// <summary>Declared bank ranges, ordered by identifier.</summary>
    public IReadOnlyList<IcPhysicalBankContext> Banks { get; }
    /// <inheritdoc/>
    // Assembly validation retains Banks; the common physical projection follows V2.
    public IReadOnlyList<IcPhysicalBankContext> BankInstances => [];
    /// <inheritdoc/>
    public bool AllowsConditionalProcessor { get; }
    /// <inheritdoc/>
    public IReadOnlyList<string> ProcessorWriteViewIds { get; }
    /// <inheritdoc/>
    public IReferenceBankCompilationContext? BankReference { get; }
    /// <summary>Explicit requested topology, never inferred from a filename.</summary>
    public TopologySelection? TopologySelection { get; }
    /// <summary>IC source count for display, independent of topology selection and execution policy.</summary>
    public int? DeclaredChipCount { get; }
    /// <summary>Actual accepted source extent when it differs from template capacity.</summary>
    public SourceEnvelopeExtent? SourceEnvelope { get; }
    /// <summary>Exact immutable captured inputs. Lengths alone never bind reference contents.</summary>
    public IReadOnlyList<FirmwareArtifactIdentity> CapturedArtifacts { get; }

    // Supplied only by the projection owner after exact selection, geometry and capture admission.
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? ResolvedMap { get; }

    private static System.Collections.ObjectModel.ReadOnlyCollection<FirmwareArtifactIdentity> SnapshotCapturedArtifacts(
        IEnumerable<FirmwareArtifactIdentity> artifacts)
    {
        FirmwareArtifactIdentity[] snapshot = ImmutableReferenceSnapshot.CreateUnique(artifacts,
            static artifact => artifact.ArtifactId, "Captured artifact identities must be unique.",
            "Captured artifact identities must be unique.", StringComparer.Ordinal);
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(left.ArtifactId, right.ArtifactId));
        return Array.AsReadOnly(snapshot);
    }
}
