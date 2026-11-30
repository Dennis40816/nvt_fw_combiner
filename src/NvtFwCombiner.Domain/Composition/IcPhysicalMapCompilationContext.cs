// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>One declared bank instance in the IC physical address space.</summary>
public sealed record IcPhysicalBankContext(string BankId, string RegionId, ByteRange Range);

/// <summary>Physical IC compilation facts without a fabricated firmware family resolution.</summary>
public sealed class IcPhysicalMapCompilationContext : V2CompilationContext
{
    internal IcPhysicalMapCompilationContext(IcCompilationIdentity identity, string modeId,
        string mapId, FirmwareMapGeometry geometry, IEnumerable<IcPhysicalBankContext> banks,
        TopologySelection? topologySelection = null, SourceEnvelopeExtent? sourceEnvelope = null)
        : base(identity, modeId)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(banks);
        if (modeId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge or
            ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace))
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
        Geometry = geometry;
        Banks = Array.AsReadOnly(snapshot);
        TopologySelection = topologySelection;
        SourceEnvelope = sourceEnvelope;
    }

    /// <summary>Declared canonical route map identity, separate from the selected IC layout identity.</summary>
    public string MapId { get; }
    /// <summary>Checked physical geometry in its named address space.</summary>
    public FirmwareMapGeometry Geometry { get; }
    /// <summary>Declared bank ranges, ordered by identifier.</summary>
    public IReadOnlyList<IcPhysicalBankContext> Banks { get; }
    /// <summary>Explicit requested topology, never inferred from a filename.</summary>
    public TopologySelection? TopologySelection { get; }
    /// <summary>Actual accepted source extent when it differs from template capacity.</summary>
    public SourceEnvelopeExtent? SourceEnvelope { get; }
}
