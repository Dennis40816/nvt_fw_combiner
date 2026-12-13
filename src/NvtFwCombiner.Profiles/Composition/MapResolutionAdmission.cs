// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

internal static class MapResolutionAdmission
{
    internal const string MapSelectionInvalid = "profile.v2.compile.map-selection-invalid";
    private const string TopologyNotDeclared = "profile.v2.compile.topology-not-declared";
    private const string PreparationNotAdmitted = "profile.v2.compile.preparation-not-admitted";

    /// <summary>Preserves preparation issues, supplying the canonical compile fallback only for an empty report.</summary>
    internal static IReadOnlyList<CompositionIssue> PreparationFailureIssues(IReadOnlyList<CompositionIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        return issues.Count == 0
            ? [new CompositionIssue(PreparationNotAdmitted,
                "The selected trusted V2 profile was not admitted to its canonical image map.")]
            : issues;
    }

    internal static CompositionIssue CreateRuntimeReferenceEnvelopeMapSelectionIssue()
    {
        return new CompositionIssue(MapSelectionInvalid,
            "A runtime reference envelope must use the largest canonical map as the layout template of a longer reference.");
    }

    internal static CompositionIssue? MapTopologyAdmissionIssue(IReadOnlyCollection<FirmwareImageMap> maps,
        TopologySelection? requestedTopology)
    {
        return requestedTopology is not null && maps.All(static map =>
            map.Applicability.TopologyRequirement.Kind == TopologyRequirementKind.None)
            ? new CompositionIssue(TopologyNotDeclared, "The selected trusted V2 map does not declare a topology selection.")
            : null;
    }

    internal static CompositionIssue[] MapResolutionIssues(FirmwareMapResolutionRejectionKind? rejectionKind)
    {
        return rejectionKind switch
        {
            FirmwareMapResolutionRejectionKind.CommonFirmwareVersionRequired =>
                [new CompositionIssue("profile.v2.compile.common-fw-version-required",
                    "A readable TP FWConfig Common FW version is required for map selection.")],
            FirmwareMapResolutionRejectionKind.CommonFirmwareVersionBelowMinimum =>
                [new CompositionIssue("profile.v2.compile.common-fw-version-below-minimum",
                    "TP FWConfig Common FW version must be at least 1.0.0.")],
            null or FirmwareMapResolutionRejectionKind.NoMatchingMap or
                FirmwareMapResolutionRejectionKind.AmbiguousMaps => [],
            _ => [],
        };
    }

    internal static HashSet<string> RequiredResolutionStructures(IEnumerable<string> required, IEnumerable<string> deferred)
    {
        HashSet<string> deferredIds = deferred.ToHashSet(StringComparer.Ordinal);
        return required.Where(id => !deferredIds.Contains(id)).ToHashSet(StringComparer.Ordinal);
    }

    internal static bool HasNonstandardBoundSource(SourceEnvelopeProfileBinding? binding,
        long? sourceLength, long resolutionCapacity, bool hasExactProfileMap)
    {
        return binding is not null && sourceLength is not null &&
            sourceLength == resolutionCapacity && !hasExactProfileMap;
    }
}
