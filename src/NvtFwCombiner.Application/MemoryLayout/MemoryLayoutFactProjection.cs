// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

internal sealed record MemoryLayoutProjectedFacts(
    MemoryLayoutFactSet<MemoryLayoutReadOnlyRange> ReadOnlyRanges,
    MemoryLayoutFactSet<MemoryLayoutVersionLocation> DpVersionLocations,
    MemoryLayoutFactSet<CompositionOperation> Steps,
    MemoryLayoutFactSet<MemoryLayoutOutputWrite> OutputWrites,
    MemoryLayoutFactSet<MemoryLayoutInputArea>? InputAreas = null);

/// <summary>Read-only translation of compiled access, operations and already-resolved metadata facts.</summary>
internal static class MemoryLayoutFactProjection
{
    internal static MemoryLayoutProjectedFacts CreatePhysical(
        ResolvedCapability capability, ActiveSessionSnapshot authoring,
        FirmwareMapGeometry? map, string addressSpaceId, long capacity,
        Func<string, ByteRange, IReadOnlyList<ByteRange>>? findOutputLocations = null,
        CompiledComposition? compiledOverlay = null,
        MemoryLayoutFactSet<MemoryLayoutOutputWrite>? outputWrites = null,
        MemoryLayoutFactSet<MemoryLayoutInputArea>? inputAreas = null)
    {
        return new(
            ProjectReadOnlyRanges(capability.CompiledComposition,
                map, addressSpaceId, capacity),
            ProjectDpVersionLocations(capability, authoring, addressSpaceId, capacity, findOutputLocations),
            compiledOverlay is null
                ? MemoryLayoutFactSet<CompositionOperation>.Unavailable(
                    MemoryLayoutFactUnavailableReason.CompiledPlanNotResolved)
                : MemoryLayoutFactSet<CompositionOperation>.Known(compiledOverlay.Plan.OrderedOperations),
            outputWrites ?? MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Unavailable(
                MemoryLayoutFactUnavailableReason.CompiledPlanNotResolved),
            inputAreas);
    }

    internal static MemoryLayoutFactSet<MemoryLayoutInputArea> ProjectInputAreas(
        string experienceId, IReadOnlyList<MemoryLayoutSegment> segments,
        IReadOnlyDictionary<string, MemoryLayoutContentSource> inputs)
    {
        if (experienceId == ExperienceIds.CtrlRamReplace)
        {
            return MemoryLayoutFactSet<MemoryLayoutInputArea>.Unavailable(MemoryLayoutFactUnavailableReason.NotDeclared);
        }

        // ApplyOperations already splits at every input window and final write boundary.
        var areas = new Dictionary<string, (MemoryLayoutContentSource Input, List<FirmwareAddressedRange> Ranges)>(
            StringComparer.Ordinal);
        foreach (MemoryLayoutSegment segment in segments)
        {
            MemoryLayoutContentSource? input = segment.ContentSource;
            if (input is null && experienceId == ExperienceIds.StandardMerge)
            {
                // Only the display share follows the accepted window over DP. Keep all real contributors.
                foreach (ExclusiveMergeSlot slot in segment.ContributingOperations.SelectMany(static step => step.ExclusiveMergeSlots))
                {
                    if (!slot.DestinationRange.Contains(segment.Range) ||
                        !inputs.TryGetValue(slot.SourceSpaceId, out MemoryLayoutContentSource? window) ||
                        window.ArtifactKind is not (MemoryArtifactKind.Tp or MemoryArtifactKind.Ldc))
                    {
                        continue;
                    }
                    if (input is not null && input.SourceSlotId != window.SourceSlotId)
                    {
                        return MemoryLayoutFactSet<MemoryLayoutInputArea>.Unavailable(
                            MemoryLayoutFactUnavailableReason.OutputLocationNotResolved);
                    }
                    input = window;
                }
            }
            if (input is null)
            {
                continue;
            }
            if (!areas.TryGetValue(input.SourceSlotId, out (MemoryLayoutContentSource Input, List<FirmwareAddressedRange> Ranges) area))
            {
                area = (input, []);
                areas.Add(input.SourceSlotId, area);
            }
            ByteRange range = segment.Range;
            if (area.Ranges.Count > 0 && area.Ranges[^1].Range.EndExclusive == range.Start)
            {
                range = ByteRange.FromStartEndExclusive(area.Ranges[^1].Range.Start, range.EndExclusive);
                area.Ranges.RemoveAt(area.Ranges.Count - 1);
            }
            area.Ranges.Add(new FirmwareAddressedRange(segment.AddressSpaceId, range));
        }

        // AB lists both TP inputs before the optional LDC, whose primary window precedes TPB in flash.
        return MemoryLayoutFactSet<MemoryLayoutInputArea>.Known(areas.Values
            .OrderBy(area => experienceId == ExperienceIds.AbMerge && area.Input.ArtifactKind == MemoryArtifactKind.Ldc)
            .ThenBy(static area => area.Ranges[0].Range.Start)
            .Select(static area => new MemoryLayoutInputArea(area.Input, area.Ranges)));
    }

    internal static MemoryLayoutFactSet<MemoryLayoutReadOnlyRange> ProjectReadOnlyRanges(
        CompiledComposition composition, FirmwareMapGeometry? map, string addressSpaceId, long capacity)
    {
        // This context retains AB Merge access for layout authority, not active Replace authoring.
        if (composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null })
        {
            return MemoryLayoutFactSet<MemoryLayoutReadOnlyRange>.Unavailable(
                MemoryLayoutFactUnavailableReason.ActiveAuthoringPolicyNotResolved);
        }
        CompiledRegionAccessContract contract = composition.V2Details.RegionAccessContract;
        if (map is null)
        {
            return MemoryLayoutFactSet<MemoryLayoutReadOnlyRange>.Unavailable(
                MemoryLayoutFactUnavailableReason.NoPhysicalMap);
        }

        if (capacity > map.CapacityBytes)
        {
            return MemoryLayoutFactSet<MemoryLayoutReadOnlyRange>.Unavailable(
                MemoryLayoutFactUnavailableReason.OutputExtentNotCoveredByAccessPolicy);
        }

        List<MemoryLayoutReadOnlyRange> ranges = [];
        foreach (CompiledReadOnlyRange declaration in contract.GetReadOnlyRanges(map))
        {
            long end = Math.Min(declaration.Range.Range.EndExclusive, capacity);
            if (end > declaration.Range.Range.Start)
            {
                ranges.Add(new MemoryLayoutReadOnlyRange(declaration,
                    new FirmwareAddressedRange(addressSpaceId,
                        ByteRange.FromStartEndExclusive(declaration.Range.Range.Start, end))));
            }
        }
        return MemoryLayoutFactSet<MemoryLayoutReadOnlyRange>.Known(ranges
            .OrderBy(static item => item.OutputRange.Range.Start)
            .ThenBy(static item => item.RegionId, StringComparer.Ordinal));
    }

    private static MemoryLayoutFactSet<MemoryLayoutVersionLocation> ProjectDpVersionLocations(
        ResolvedCapability capability, ActiveSessionSnapshot authoring, string addressSpaceId, long capacity,
        Func<string, ByteRange, IReadOnlyList<ByteRange>>? findOutputLocations)
    {
        (ResolvedMetadataPlanEntry Entry, IReadOnlyList<FirmwareMetadataField> Fields)[] declarations =
            [.. capability.MetadataPlan.Entries.Select(entry => (
                Entry: entry, Fields: DpcmiMetadataProjector.GetVersionFields(entry.Definition)))
                .Where(static declaration => declaration.Fields.Count != 0)];
        MemoryLayoutFactSet<MemoryLayoutVersionLocation> carriers = ProjectDpVersionCarrierLocations(
            capability.CompiledComposition, addressSpaceId, capacity);
        if (declarations.Length == 0 || (carriers.Status == MemoryLayoutFactStatus.Unavailable &&
            carriers.UnavailableReason != MemoryLayoutFactUnavailableReason.NotDeclared))
        {
            return carriers;
        }
        if (authoring.MetadataInspection is not { } inspection ||
            !ReferenceEquals(authoring.ExactCapability, capability))
        {
            return MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Unavailable(
                MemoryLayoutFactUnavailableReason.MetadataNotResolved);
        }

        List<MemoryLayoutVersionLocation> locations = [.. carriers.Values];
        foreach ((ResolvedMetadataPlanEntry entry, IReadOnlyList<FirmwareMetadataField> fields) in declarations)
        {
            MetadataInspectionResult? result = inspection.Results.FirstOrDefault(result =>
                ReferenceEquals(result.PlanEntry, entry));
            if (result is not { State: MetadataInspectionState.Value, Resolution.Resolved: { } resolved })
            {
                return MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Unavailable(
                    MemoryLayoutFactUnavailableReason.MetadataNotResolved);
            }
            foreach (FirmwareMetadataField field in fields)
            {
                var sourceRange = new ByteRange(
                    checked(resolved.LocatorOutcome.ResolvedRange.Range.Start + field.Range.Start),
                    field.Range.Length);
                IReadOnlyList<ByteRange> outputRanges = findOutputLocations?.Invoke(
                    entry.Definition.SpaceId, sourceRange) ?? [];
                if (outputRanges.Count == 0)
                {
                    return MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Unavailable(
                        MemoryLayoutFactUnavailableReason.OutputLocationNotResolved);
                }
                locations.AddRange(outputRanges.Select(range => new MemoryLayoutMetadataVersionLocation(
                    entry.Definition.BindingId, entry.Definition.StructureDefinition.StructureId,
                    field, new FirmwareAddressedRange(addressSpaceId, range))));
            }
        }
        return MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Known(locations);
    }

    internal static MemoryLayoutFactSet<MemoryLayoutVersionLocation> ProjectDpVersionCarrierLocations(
        CompiledComposition composition, string addressSpaceId, long capacity)
    {
        IReadOnlyList<(CompiledInputVersionKind Kind, FirmwareRegion? Region)> declarations =
            CompiledInputArtifactObservationService.GetDeclaredDpVersionCarriers(composition);
        if (declarations.Count == 0)
        {
            return MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Unavailable(
                MemoryLayoutFactUnavailableReason.NotDeclared);
        }
        var output = new ByteRange(0, capacity);
        return declarations.Any(declaration => declaration.Region is null || !output.Contains(declaration.Region.Range))
            ? MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Unavailable(
                MemoryLayoutFactUnavailableReason.OutputLocationNotResolved)
            : MemoryLayoutFactSet<MemoryLayoutVersionLocation>.Known(declarations.Select(declaration =>
                new MemoryLayoutVersionCarrierLocation(declaration.Kind, declaration.Region!,
                    new FirmwareAddressedRange(addressSpaceId, declaration.Region!.Range))));
    }

}
