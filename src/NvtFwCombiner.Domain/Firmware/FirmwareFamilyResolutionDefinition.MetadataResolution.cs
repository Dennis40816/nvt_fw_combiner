using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Firmware;

public sealed partial class FirmwareFamilyResolutionDefinition
{
    private static readonly object MetadataResolutionConstructionToken = new();

    internal static void RequireMetadataResolutionConstructionToken(object constructionToken)
    {
        DomainInvariant.Reject(
            !ReferenceEquals(constructionToken, MetadataResolutionConstructionToken),
            "Metadata outcomes may be constructed only by the owning family resolver.",
            nameof(constructionToken));
    }

    /// <summary>Evaluates one map-selected metadata structure against the exact bound artifact.</summary>
    public FirmwareMetadataStructureResolution ResolveMetadataStructure(
        string mapId,
        string metadataStructureId,
        FirmwareMapResolutionInputs inputs)
    {
        return ResolveMetadataStructures(mapId, [metadataStructureId], inputs)[0];
    }

    /// <summary>Resolves selected bindings and their prerequisites once for this exact map and capture.</summary>
    public IReadOnlyList<FirmwareMetadataStructureResolution> ResolveMetadataStructures(
        string mapId, IEnumerable<string> structureIds, FirmwareMapResolutionInputs inputs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapId);
        ArgumentNullException.ThrowIfNull(structureIds);
        ArgumentNullException.ThrowIfNull(inputs);
        FirmwareImageMap map = _imageMaps.FirstOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.MapId, mapId)) ?? throw new KeyNotFoundException($"Unknown firmware image map '{mapId}'.");
        return ResolveMetadataStructuresCore(map, structureIds.Select(metadataStructureId =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(metadataStructureId);
            return TryResolveStructure(mapId, metadataStructureId, out FirmwareMetadataStructure? selectedStructure)
                ? selectedStructure
                : throw new KeyNotFoundException(
                    $"Image map '{mapId}' does not select metadata structure '{metadataStructureId}'.");
        }), inputs.Artifacts, inputs);
    }

    /// <summary>Reads an exact declared view from one captured full image without resolving an execution map.</summary>
    public FirmwareMetadataStructureResolution ResolveMetadataStructure(
        FirmwareFullImageMetadataView view,
        string memberId,
        FirmwareFullImageMetadataBinding binding,
        FirmwareArtifactPayload fullImage)
    {
        ArgumentNullException.ThrowIfNull(binding);
        return ResolveMetadataStructures(view, memberId, [binding], fullImage)[0];
    }

    /// <summary>Resolves a view in binding order, including dependencies, from a single full-image capture.</summary>
    public IReadOnlyList<FirmwareMetadataStructureResolution> ResolveMetadataStructures(
        FirmwareFullImageMetadataView view, string memberId, IEnumerable<FirmwareFullImageMetadataBinding> bindings,
        FirmwareArtifactPayload fullImage)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(fullImage);
        FirmwareFullImageMetadataBinding[] selected = [.. bindings];
        if (FullImageMetadataViews is null ||
            !FullImageMetadataViews.Any(candidate => ReferenceEquals(candidate, view)) ||
            !view.MemberIds.Contains(memberId, StringComparer.Ordinal) ||
            selected.Any(binding => !view.MetadataBindings.Any(candidate => ReferenceEquals(candidate, binding))) ||
            fullImage.LengthBytes != view.ImageMap.CapacityBytes)
        {
            throw new ArgumentException("Full-image inspection requires the exact family view, member and selected binding.", nameof(view));
        }

        FirmwareArtifactPayload[] artifacts = [.. view.MetadataBindings
            .Select(static binding => binding.Structure.ArtifactBindingId)
            .Distinct(StringComparer.Ordinal)
            .Select(id => new FirmwareArtifactPayload(id, fullImage.Bytes))];
        return ResolveMetadataStructuresCore(view.ImageMap, selected.Select(static binding => binding.Structure),
            artifacts, inputs: null);
    }

    private static FirmwareMetadataStructureResolution[] ResolveMetadataStructuresCore(
        FirmwareImageMap map, IEnumerable<FirmwareMetadataStructure> structures,
        IReadOnlyList<FirmwareArtifactPayload> artifacts, FirmwareMapResolutionInputs? inputs)
    {
        // The map, topology and immutable artifacts are fixed for this call, including recursive prerequisites.
        Dictionary<FirmwareMetadataStructure, FirmwareMetadataStructureResolution> resolutions = [];
        Dictionary<string, FirmwareNvtEndFlagResolution> endFlags = new(StringComparer.Ordinal);
        return [.. structures.Select(Resolve)];

        FirmwareMetadataStructureResolution Resolve(FirmwareMetadataStructure structure)
        {
            if (!resolutions.TryGetValue(structure, out FirmwareMetadataStructureResolution? resolution))
            {
                resolution = ResolveMetadataStructureCore(map, structure, artifacts, inputs, Resolve, ResolveEndFlag);
                resolutions.Add(structure, resolution);
            }
            return resolution;
        }

        FirmwareNvtEndFlagResolution ResolveEndFlag(FirmwareArtifactPayload artifact)
        {
            if (!endFlags.TryGetValue(artifact.ArtifactId, out FirmwareNvtEndFlagResolution? result))
            {
                result = FirmwareNvtEndFlag.FromRule(map, artifact, Resolve);
                endFlags.Add(artifact.ArtifactId, result);
            }
            return result;
        }
    }

    private static FirmwareMetadataStructureResolution ResolveMetadataStructureCore(
        FirmwareImageMap map, FirmwareMetadataStructure structure, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        FirmwareMapResolutionInputs? inputs, Func<FirmwareMetadataStructure, FirmwareMetadataStructureResolution> resolve,
        Func<FirmwareArtifactPayload, FirmwareNvtEndFlagResolution> resolveEndFlag)
    {
        FirmwareArtifactPayload? artifact = artifacts.FirstOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.ArtifactId, structure.ArtifactBindingId));
        return artifact is null
            ? FirmwareMetadataStructureResolution.Pending(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure)
            : structure.Locator is FirmwareMetadataFieldSelectedLocator selected
            ? ResolveMetadataSelectedStructure(
                map,
                structure,
                selected,
                artifact,
                inputs,
                resolve)
            : !TryResolveLocator(
            map,
            structure,
            artifact,
            resolveEndFlag,
            out FirmwareMetadataLocatorOutcome? locatorOutcome,
            out FirmwareMetadataStructureResolutionFailure failure,
            out int? observedMarkerMatchCount)
            ? FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                failure,
                observedMarkerMatchCount)
            : DecodeStructure(map, structure, artifact, locatorOutcome, inputs);
    }

    private static FirmwareMetadataStructureResolution DecodeStructure(
        FirmwareImageMap map, FirmwareMetadataStructure structure, FirmwareArtifactPayload artifact,
        FirmwareMetadataLocatorOutcome locatorOutcome, FirmwareMapResolutionInputs? inputs)
    {
        ByteRange resolvedRange = locatorOutcome.ResolvedRange.Range;
        int start = checked((int)resolvedRange.Start);
        int length = checked((int)resolvedRange.Length);
        return !structure.TryDecode(
            artifact.Bytes.Slice(start, length),
            out FirmwareDecodedMetadataStructure? decoded)
            ? FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                FirmwareMetadataStructureResolutionFailure.StructureDecodeFailed)
            : FirmwareMetadataStructureResolution.Success(
                MetadataResolutionConstructionToken,
                new FirmwareResolvedMetadataStructure(
                    MetadataResolutionConstructionToken,
                    map.MapId,
                    artifact.Identity,
                    structure,
                    inputs?.RequestedTopology,
                    locatorOutcome,
                    decoded,
                    inputs));
    }

    private static FirmwareMetadataStructureResolution ResolveMetadataSelectedStructure(
        FirmwareImageMap map,
        FirmwareMetadataStructure structure,
        FirmwareMetadataFieldSelectedLocator locator,
        FirmwareArtifactPayload artifact,
        FirmwareMapResolutionInputs? inputs,
        Func<FirmwareMetadataStructure, FirmwareMetadataStructureResolution> resolve)
    {
        FirmwareMetadataStructure prerequisiteStructure = map.MetadataSetBindings
            .SelectMany(static binding => binding.Value.Structures)
            .FirstOrDefault(candidate => candidate.StructureId == locator.PrerequisiteStructureId)
            ?? throw new InvalidOperationException(
                $"Validated metadata prerequisite '{locator.PrerequisiteStructureId}' is unavailable.");

        var prerequisite = new FirmwareMetadataPrerequisite(
            prerequisiteStructure.ArtifactBindingId,
            prerequisiteStructure.StructureId,
            locator.PrerequisiteFieldId);
        FirmwareMetadataStructureResolution prerequisiteResolution = resolve(prerequisiteStructure);
        if (prerequisiteResolution.Status == FirmwareMetadataStructureResolutionStatus.Pending)
        {
            return FirmwareMetadataStructureResolution.PendingForPrerequisite(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                prerequisite);
        }

        if (prerequisiteResolution.Status == FirmwareMetadataStructureResolutionStatus.Rejected)
        {
            return FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                FirmwareMetadataStructureResolutionFailure.PrerequisiteRejected,
                prerequisite: prerequisite);
        }

        FirmwareDecodedMetadataFact? selectedFact =
            prerequisiteResolution.Resolved!.DecodedStructure.Facts.FirstOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.FieldId, locator.PrerequisiteFieldId));
        if (selectedFact?.Value.UnsignedIntegerValue is not { } selectedValue ||
            !locator.TrySelect(selectedValue, out FirmwareMetadataFieldSelectedBranch? branch))
        {
            return FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                FirmwareMetadataStructureResolutionFailure.PrerequisiteValueUnsupported,
                prerequisite: prerequisite);
        }

        long resultStart = checked(branch.AnchorRange.Range.Start + locator.ResultOffset);
        if (resultStart < branch.AnchorRange.Range.Start)
        {
            return FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                FirmwareMetadataStructureResolutionFailure.ResolvedRangeOutOfBounds);
        }

        ByteRange resolvedRange = new(resultStart, structure.LengthBytes);
        FirmwareRegion allowedRegion = FindRegion(map, locator.AllowedResultRegionId);
        if (!branch.AnchorRange.Range.Contains(resolvedRange) ||
            !allowedRegion.Range.Contains(resolvedRange) ||
            !ArtifactContains(artifact, resolvedRange))
        {
            return FirmwareMetadataStructureResolution.Rejected(
                MetadataResolutionConstructionToken,
                map.MapId,
                structure,
                FirmwareMetadataStructureResolutionFailure.ResolvedRangeOutOfBounds);
        }

        FirmwareMetadataLocatorOutcome outcome = new(
            FirmwareMetadataLocatorKind.MetadataFieldSelected,
            new FirmwareAddressedRange(map.AddressSpaceId, resolvedRange));
        return DecodeStructure(map, structure, artifact, outcome, inputs);
    }

    private static bool TryResolveLocator(
        FirmwareImageMap map,
        FirmwareMetadataStructure structure,
        FirmwareArtifactPayload artifact,
        Func<FirmwareArtifactPayload, FirmwareNvtEndFlagResolution> resolveEndFlag,
        [NotNullWhen(true)] out FirmwareMetadataLocatorOutcome? outcome,
        out FirmwareMetadataStructureResolutionFailure failure,
        out int? observedMarkerMatchCount)
    {
        outcome = null;
        failure = FirmwareMetadataStructureResolutionFailure.ArtifactRangeOutOfBounds;
        observedMarkerMatchCount = null;
        switch (structure.Locator)
        {
            case FirmwareAbsoluteRangeLocator absolute:
                return TryCreateStaticOutcome(
                    map,
                    artifact,
                    FirmwareMetadataLocatorKind.AbsoluteRange,
                    absolute.Range.Range,
                    out outcome,
                    out failure);
            case FirmwareRegionRelativeLocator relative:
                FirmwareRegion baseRegion = FindRegion(map, relative.RegionId);
                ByteRange relativeRange = new(
                    checked(baseRegion.Range.Start + relative.Offset),
                    structure.LengthBytes);
                return TryCreateStaticOutcome(
                    map,
                    artifact,
                    FirmwareMetadataLocatorKind.RegionRelative,
                    relativeRange,
                    out outcome,
                    out failure);
            case FirmwareMarkerRelativeLocator marker:
                return TryResolveMarker(
                    map,
                    structure,
                    marker,
                    artifact,
                    resolveEndFlag,
                    out outcome,
                    out failure,
                    out observedMarkerMatchCount);
            case FirmwareMetadataFieldSelectedLocator:
                throw new InvalidOperationException(
                    "Metadata-selected locators require prerequisite resolution.");
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(structure),
                    "Unknown firmware metadata locator type.");
        }
    }

    private static bool TryCreateStaticOutcome(
        FirmwareImageMap map,
        FirmwareArtifactPayload artifact,
        FirmwareMetadataLocatorKind kind,
        ByteRange range,
        [NotNullWhen(true)] out FirmwareMetadataLocatorOutcome? outcome,
        out FirmwareMetadataStructureResolutionFailure failure)
    {
        outcome = null;
        failure = FirmwareMetadataStructureResolutionFailure.ArtifactRangeOutOfBounds;
        if (!ArtifactContains(artifact, range))
        {
            return false;
        }

        outcome = new FirmwareMetadataLocatorOutcome(
            kind,
            new FirmwareAddressedRange(map.AddressSpaceId, range));
        return true;
    }

    private static bool TryResolveMarker(
        FirmwareImageMap map,
        FirmwareMetadataStructure structure,
        FirmwareMarkerRelativeLocator marker,
        FirmwareArtifactPayload artifact,
        Func<FirmwareArtifactPayload, FirmwareNvtEndFlagResolution> resolveEndFlag,
        [NotNullWhen(true)] out FirmwareMetadataLocatorOutcome? outcome,
        out FirmwareMetadataStructureResolutionFailure failure,
        out int? observedMarkerMatchCount)
    {
        outcome = null;
        failure = FirmwareMetadataStructureResolutionFailure.ArtifactRangeOutOfBounds;
        observedMarkerMatchCount = null;
        bool usesRule = map.NvtEndFlagRule is not null && marker.MarkerBytes.Bytes.SequenceEqual(FirmwareNvtEndFlag.MarkerBytes);
        FirmwareNvtEndFlag? endFlag = usesRule
            ? resolveEndFlag(artifact).EndFlag : FirmwareNvtEndFlag.FromStructures([structure], map);
        if (usesRule && endFlag is null)
        {
            return false;
        }
        if (endFlag is null && !ArtifactContains(artifact, marker.SearchRange.Range))
        {
            return false;
        }

        bool usedFallback = false;
        (int Count, long FirstStart, long LastStart) matches;
        if (endFlag is not null)
        {
            long? found = FirmwareNvtEndFlag.Locate(artifact.Bytes, FirmwareNvtEndFlagResolution.Declared(endFlag),
                out int count, out usedFallback);
            matches = (count, found ?? -1, found ?? -1);
        }
        else
        {
            matches = FirmwareNvtEndFlag.FindMarkerMatches(artifact.Bytes, marker.SearchRange.Range, marker.MarkerBytes.Bytes);
        }
        if (!TrySelectMarker(marker.Selection, matches, out long selectedMarkerStart))
        {
            failure = FirmwareMetadataStructureResolutionFailure.MarkerCardinalityMismatch;
            observedMarkerMatchCount = matches.Count;
            return false;
        }

        long resultStart = checked(selectedMarkerStart + marker.ResultOffset);
        if (resultStart < 0)
        {
            failure = FirmwareMetadataStructureResolutionFailure.ResolvedRangeOutOfBounds;
            return false;
        }

        ByteRange resultRange = new(resultStart, structure.LengthBytes);
        FirmwareRegion allowedRegion = FindRegion(map, marker.AllowedResultRegionId);
        if (!allowedRegion.Range.Contains(resultRange) || !ArtifactContains(artifact, resultRange))
        {
            failure = FirmwareMetadataStructureResolutionFailure.ResolvedRangeOutOfBounds;
            return false;
        }

        outcome = new FirmwareMetadataLocatorOutcome(
            FirmwareMetadataLocatorKind.MarkerRelative,
            new FirmwareAddressedRange(map.AddressSpaceId, resultRange),
            matches.Count,
            selectedMarkerStart, usedFallback, endFlag);
        return true;
    }

    private static bool TrySelectMarker(
        FirmwareMarkerSelection selection,
        (int Count, long FirstStart, long LastStart) matches,
        out long selectedStart)
    {
        selectedStart = -1;
        switch (selection)
        {
            case FirmwareUniqueMarkerSelection:
                if (matches.Count != 1)
                {
                    return false;
                }

                selectedStart = matches.FirstStart;
                return true;
            case FirmwareTerminalMarkerSelection terminal:
                if (matches.Count != terminal.ExpectedMatchCount)
                {
                    return false;
                }

                selectedStart = terminal.Terminal == FirmwareMarkerTerminal.LowestAddress
                    ? matches.FirstStart
                    : matches.LastStart;
                return true;
            default:
                throw new ArgumentOutOfRangeException(nameof(selection), "Unknown marker selection type.");
        }
    }

    private static FirmwareRegion FindRegion(FirmwareImageMap map, string regionId)
    {
        return map.Regions.First(region => StringComparer.Ordinal.Equals(region.RegionId, regionId));
    }

    private static bool ArtifactContains(FirmwareArtifactPayload artifact, ByteRange range)
    {
        return range.EndExclusive <= artifact.LengthBytes;
    }

}
