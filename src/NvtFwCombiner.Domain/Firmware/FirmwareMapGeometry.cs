// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Firmware;

/// <summary>Checked physical memory facts independent of source or family identity.</summary>
public sealed class FirmwareMapGeometry
{
    internal FirmwareMapGeometry(string addressSpaceId, long capacityBytes, IEnumerable<FirmwareRegion> regions)
    {
        AddressSpaceId = RequiredValue.NotBlank(addressSpaceId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacityBytes);
        FirmwareRegion[] snapshot = ImmutableReferenceSnapshot.CreateUnique(regions,
            static region => region.RegionId, "Memory regions must have unique identifiers.",
            "Memory regions must have unique identifiers.", StringComparer.Ordinal);
        Array.Sort(snapshot, FirmwareRangeOrdering.Compare);
        IReadOnlyList<FirmwareRegionGraphViolation> violations = FirmwareRegionGraph.Validate(
            [.. snapshot.Select(static region => new FirmwareRegionGraphNode(
                region.RegionId, region.ParentRegionId, region.Range))], capacityBytes);
        if (violations.Count != 0)
        {
            throw violations[0].CreateException();
        }

        CapacityBytes = capacityBytes;
        Regions = Array.AsReadOnly(snapshot);
    }

    /// <summary>Named physical address space for all half-open region ranges.</summary>
    public string AddressSpaceId { get; }

    /// <summary>Physical capacity, independent of a runtime source envelope.</summary>
    public long CapacityBytes { get; }

    /// <summary>Complete physical graph in canonical range order.</summary>
    public IReadOnlyList<FirmwareRegion> Regions { get; }
}
