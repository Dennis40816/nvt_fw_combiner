using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>One immutable General occupancy and resource-admission result.</summary>
public sealed record GeneralAuthoringAdmissionResult
{
    private readonly GeneralAuthoringAdmissionSummary _summary;

    /// <summary>Pairs the evaluated draft with its path-free admission facts.</summary>
    public GeneralAuthoringAdmissionResult(
        GeneralMappingDraftState draft,
        string trustedParentId,
        string? savedRuleId,
        GeneralResourceLimits? effectiveLimits,
        IEnumerable<GeneralInputResource> inputResources,
        IEnumerable<GeneralOccupancySegment> occupancySegments,
        IEnumerable<GeneralAuthoringAdmissionIssue> issues,
        SavedRuleExecutionIdentity? savedRule = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        Draft = draft;
        _summary = new GeneralAuthoringAdmissionSummary(
            trustedParentId, savedRuleId, effectiveLimits, inputResources, occupancySegments, issues, savedRule);
    }

    /// <summary>Resolved limits used for this admission, or null after resolution failure.</summary>
    public GeneralResourceLimits? EffectiveLimits => _summary.EffectiveLimits;

    /// <summary>Exact immutable draft evaluated by this result.</summary>
    public GeneralMappingDraftState Draft { get; }

    /// <summary>Exact Parent policy used by this result.</summary>
    public string TrustedParentId => _summary.TrustedParentId;

    /// <summary>Optional Saved Rule narrowing identity.</summary>
    public string? SavedRuleId => _summary.SavedRuleId;

    /// <summary>Exact content-identified Saved Rule revision, when available.</summary>
    public SavedRuleExecutionIdentity? SavedRule => _summary.SavedRule;

    /// <summary>All authored writer segments in canonical target/range/id order.</summary>
    public IReadOnlyList<GeneralOccupancySegment> OccupancySegments => _summary.OccupancySegments;

    /// <summary>Observed path-free whole-file resources used by compilation.</summary>
    public IReadOnlyList<GeneralInputResource> InputResources => _summary.InputResources;

    /// <summary>All deterministic typed blockers in stable issue-id order.</summary>
    public IReadOnlyList<GeneralAuthoringAdmissionIssue> Issues => _summary.Issues;

    /// <summary>Whether compilation may proceed.</summary>
    public bool IsAdmitted => EffectiveLimits is not null && Issues.Count == 0;

    /// <summary>Whether two draft ranges overlap. A layout then draws every row of <see cref="Draft"/>.</summary>
    public bool HasOverlap => Issues.Any(static issue => issue.Intersection is not null);

    /// <summary>The draft row a layout draws for this mapping, or null while it keeps the accepted row.</summary>
    public GeneralMappingDraftRow? OverlapRow(string mappingId)
    {
        return HasOverlap ? Draft.Rows.FirstOrDefault(row => row.MappingId == mappingId) : null;
    }

    /// <summary>Projects all typed blockers into shared composition report issues.</summary>
    public IReadOnlyList<CompositionIssue> ToCompositionIssues()
    {
        return
        [
            .. Issues.Select(static issue => issue.ToCompositionIssue()),
        ];
    }

    /// <summary>Returns the exact admitted draft or fails closed for a blocked result.</summary>
    public GeneralMappingDraftState RequireAdmittedDraft()
    {
        return IsAdmitted
            ? Draft
            : throw new InvalidOperationException(
                "A blocked General admission result cannot be compiled.");
    }

    /// <summary>Returns the same path-free admission facts for reports and Preview identity.</summary>
    public GeneralAuthoringAdmissionSummary ToSummary()
    {
        return _summary;
    }
}

/// <summary>
/// Canonical Application-owned admission seam shared by General Merge, CLI,
/// memory projection, and compilation adapters.
/// </summary>
public static class GeneralAuthoringAdmission
{
    /// <summary>Resolves resource limits and validates authored target occupancy.</summary>
    public static GeneralAuthoringAdmissionResult Evaluate(
        GeneralMappingDraftState draft,
        IReadOnlyDictionary<string, long> targetAddressSpaceCapacities,
        IEnumerable<GeneralInputResource> inputResources,
        GeneralResourceLimits technicalLimits,
        GeneralTrustedParentResourcePolicy trustedParent)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(targetAddressSpaceCapacities);
        ArgumentNullException.ThrowIfNull(inputResources);
        GeneralInputResource[] observedResources = [.. inputResources];

        GeneralResourceResolutionResult resolution = GeneralResourceLimitResolver.Resolve(
            technicalLimits,
            trustedParent);
        List<GeneralAuthoringAdmissionIssue> issues = [.. resolution.Issues];

        GeneralOccupancySegment[] occupancy =
        [
            .. draft.Rows
                .Select(static row => new GeneralOccupancySegment(
                    row.MappingId,
                    CompositionAddressSpaceIds.OutputImage,
                    row.TargetRange))
                .OrderBy(static segment => segment.TargetRange.Start)
                .ThenBy(static segment => segment.TargetRange.EndExclusive)
                .ThenBy(static segment => segment.MappingId, StringComparer.Ordinal),
        ];

        if (resolution.EffectiveLimits is { } effective)
        {
            Dictionary<string, GeneralInputResource> resources = BuildResourceIndex(observedResources, issues);
            ValidateResourceUse(draft, targetAddressSpaceCapacities, resources, effective, issues);
            ValidateOccupancy(occupancy, issues);
        }

        return new GeneralAuthoringAdmissionResult(
            draft,
            trustedParent.ParentId,
            savedRuleId: null,
            resolution.EffectiveLimits,
            observedResources,
            occupancy,
            issues.GroupBy(static issue => issue.IssueId, StringComparer.Ordinal)
                .Select(static group => group.First())
                .OrderBy(static issue => issue.IssueId, StringComparer.Ordinal));
    }

    private static Dictionary<string, GeneralInputResource> BuildResourceIndex(
        IEnumerable<GeneralInputResource> inputResources,
        List<GeneralAuthoringAdmissionIssue> issues)
    {
        Dictionary<string, GeneralInputResource> resources = new(StringComparer.Ordinal);
        foreach (GeneralInputResource resource in inputResources)
        {
            if (!resources.TryAdd(resource.SlotId, resource))
            {
                issues.Add(CreateIssue(
                    GeneralAuthoringIssueCodes.InputResourceDuplicate,
                    resource.SlotId,
                    $"Customized Merge input resource '{resource.SlotId}' is declared more than once.",
                    slotId: resource.SlotId));
            }
        }

        return resources;
    }

    private static void ValidateResourceUse(
        GeneralMappingDraftState draft,
        IReadOnlyDictionary<string, long> targetCapacities,
        IReadOnlyDictionary<string, GeneralInputResource> resources,
        GeneralResourceLimits limits,
        List<GeneralAuthoringAdmissionIssue> issues)
    {
        if (draft.Rows.Count > limits.MaximumMappingCount)
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.MappingCountExceeded,
                "draft",
                $"Customized Merge mapping count {draft.Rows.Count} exceeds the effective maximum {limits.MaximumMappingCount}."));
        }

        long totalWriteBytes = 0;
        bool totalOverflow = false;
        foreach (GeneralMappingDraftRow row in draft.Rows)
        {
            try
            {
                totalWriteBytes = checked(totalWriteBytes + row.TargetRange.Length);
            }
            catch (OverflowException)
            {
                totalOverflow = true;
            }

            if (!targetCapacities.TryGetValue(
                    CompositionAddressSpaceIds.OutputImage,
                    out long targetCapacity) ||
                targetCapacity < 0 ||
                row.TargetRange.EndExclusive > targetCapacity)
            {
                issues.Add(CreateIssue(
                    GeneralAuthoringIssueCodes.TargetOutOfBounds,
                    row.MappingId,
                    $"Customized Merge mapping '{row.MappingId}' target {AuthoringByteRangeCodec.FormatHalfOpenRange(row.TargetRange)} is outside address space '{CompositionAddressSpaceIds.OutputImage}'.",
                    [row.MappingId]));
            }

            ValidateFileResource(row, resources, limits, issues);
        }

        if (totalOverflow)
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.TotalWriteBytesOverflow,
                "draft",
                "Customized Merge total authored write bytes overflowed the supported address size."));
        }
        else if (totalWriteBytes > limits.MaximumTotalWriteBytes)
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.TotalWriteBytesExceeded,
                "draft",
                $"Customized Merge authored writes total {totalWriteBytes} bytes, exceeding the effective maximum {limits.MaximumTotalWriteBytes}."));
        }
    }

    private static void ValidateFileResource(
        GeneralMappingDraftRow row,
        IReadOnlyDictionary<string, GeneralInputResource> resources,
        GeneralResourceLimits limits,
        List<GeneralAuthoringAdmissionIssue> issues)
    {
        if (!resources.TryGetValue(row.MappingId, out GeneralInputResource? resource))
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.InputResourceMissing,
                row.MappingId,
                $"Customized Merge file mapping '{row.MappingId}' has no observed input resource.",
                [row.MappingId],
                slotId: row.MappingId));
            return;
        }

        if (resource.LengthBytes > limits.MaximumFileBytes)
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.FileSizeExceeded,
                row.MappingId,
                $"Customized Merge input '{row.MappingId}' is {resource.LengthBytes} bytes, exceeding the effective whole-file maximum {limits.MaximumFileBytes}.",
                [row.MappingId],
                slotId: row.MappingId));
        }

        if (row.SourceRange.EndExclusive > resource.LengthBytes)
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.SourceOutOfBounds,
                row.MappingId,
                $"Customized Merge mapping '{row.MappingId}' source {AuthoringByteRangeCodec.FormatHalfOpenRange(row.SourceRange)} exceeds its {resource.LengthBytes}-byte input.",
                [row.MappingId],
                slotId: row.MappingId));
        }

        if (!limits.TryGetSlot(
                row.MappingId,
                out GeneralSlotLengthLimits? slotLimits))
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.TrustedParentSlotMissing,
                row.MappingId,
                $"The exact Trusted Parent does not declare Customized Merge input slot '{row.MappingId}'.",
                [row.MappingId],
                slotId: row.MappingId));
            return;
        }

        if (!slotLimits!.Accepts(resource.LengthBytes))
        {
            issues.Add(CreateIssue(
                GeneralAuthoringIssueCodes.SlotLengthRejected,
                row.MappingId,
                $"Customized Merge input '{row.MappingId}' length {resource.LengthBytes} is outside its resolved slot admission.",
                [row.MappingId],
                slotId: row.MappingId));
        }
    }

    private static void ValidateOccupancy(
        GeneralOccupancySegment[] occupancy,
        List<GeneralAuthoringAdmissionIssue> issues)
    {
        for (int leftIndex = 0; leftIndex < occupancy.Length; leftIndex++)
        {
            GeneralOccupancySegment left = occupancy[leftIndex];
            for (int rightIndex = leftIndex + 1; rightIndex < occupancy.Length; rightIndex++)
            {
                GeneralOccupancySegment right = occupancy[rightIndex];
                if (right.TargetRange.Start >= left.TargetRange.EndExclusive)
                {
                    break;
                }

                ByteRange? intersection = left.TargetRange.Intersect(right.TargetRange);
                if (intersection is not { } exact)
                {
                    continue;
                }

                string[] ids =
                [
                    .. new[] { left.MappingId, right.MappingId }
                        .Order(StringComparer.Ordinal),
                ];
                string identity =
                    $"{ids[0]}:{ids[1]}:{left.TargetAddressSpaceId}:{exact.Start:X}-{exact.EndExclusive:X}";
                issues.Add(new GeneralAuthoringAdmissionIssue(
                    GeneralAuthoringIssueCodes.TargetIntersection,
                    $"{GeneralAuthoringIssueCodes.TargetIntersection}:{identity}",
                    $"Customized Merge mappings '{ids[0]}' and '{ids[1]}' intersect in '{left.TargetAddressSpaceId}' at {AuthoringByteRangeCodec.FormatHalfOpenRange(exact)}.",
                    ids,
                    exact));
            }
        }
    }

    private static GeneralAuthoringAdmissionIssue CreateIssue(
        string code,
        string identity,
        string message,
        IEnumerable<string>? mappingIds = null,
        string? slotId = null)
    {
        return new GeneralAuthoringAdmissionIssue(
            code,
            $"{code}:{identity}",
            message,
            mappingIds,
            slotId: slotId);
    }
}

/// <summary>
/// Path-free immutable General admission provenance carried by reports and
/// Preview/Build identity.
/// </summary>
public sealed partial record GeneralAuthoringAdmissionSummary
{
    /// <summary>Captures the shared admission facts without retaining the authoring draft.</summary>
    public GeneralAuthoringAdmissionSummary(
        string trustedParentId,
        string? savedRuleId,
        GeneralResourceLimits? effectiveLimits,
        IEnumerable<GeneralInputResource> inputResources,
        IEnumerable<GeneralOccupancySegment> occupancySegments,
        IEnumerable<GeneralAuthoringAdmissionIssue> issues,
        SavedRuleExecutionIdentity? savedRule = null,
        SavedRuleParentIdentity? executingParent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trustedParentId);
        ArgumentNullException.ThrowIfNull(occupancySegments);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(inputResources);
        TrustedParentId = trustedParentId;
        SavedRuleId = string.IsNullOrWhiteSpace(savedRuleId)
            ? null
            : savedRuleId;
        if (savedRule is not null &&
            !StringComparer.Ordinal.Equals(SavedRuleId, savedRule.RuleId))
        {
            throw new ArgumentException(
                "Saved Rule id and exact execution identity must agree.",
                nameof(savedRule));
        }

        SavedRule = savedRule;
        ExecutingParent = executingParent;
        EffectiveLimits = effectiveLimits;
        InputResources = [.. inputResources];
        OccupancySegments = [.. occupancySegments];
        Issues = [.. issues];
        if (InputResources.Any(static resource => resource is null) ||
            OccupancySegments.Any(static segment => segment is null) ||
            Issues.Any(static issue => issue is null))
        {
            throw new ArgumentException(
                "General admission summary collections cannot contain null.");
        }
    }

    /// <summary>Exact Parent identity.</summary>
    public string TrustedParentId { get; }

    /// <summary>Optional Saved Rule narrowing identity.</summary>
    public string? SavedRuleId { get; }

    /// <summary>Exact content-identified Saved Rule revision, when available.</summary>
    public SavedRuleExecutionIdentity? SavedRule { get; }

    /// <summary>Resolved effective limits, or null for failed resolution.</summary>
    public GeneralResourceLimits? EffectiveLimits { get; }

    /// <summary>Observed whole-file lengths without host paths.</summary>
    public IReadOnlyList<GeneralInputResource> InputResources { get; }

    /// <summary>Canonical authored occupancy.</summary>
    public IReadOnlyList<GeneralOccupancySegment> OccupancySegments { get; }

    /// <summary>Canonical blockers.</summary>
    public IReadOnlyList<GeneralAuthoringAdmissionIssue> Issues { get; }
}
