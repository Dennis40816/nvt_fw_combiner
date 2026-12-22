using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>
/// Pure Application projection from one resolved capability and authoring
/// revision to immutable memory-layout coverage.
/// </summary>
public static partial class MemoryLayoutProjector
{
    /// <summary>
    /// Projects exact typed General admission intersections without recomputing
    /// occupancy or accepting presentation-owned range policy. A rejected draft can
    /// overlap outside the output; the map cannot place that conflict, so none is
    /// projected and the page reports the admission blocker instead.
    /// </summary>
    public static IReadOnlyList<MemoryLayoutConflict> ProjectAdmissionConflicts(
        GeneralAuthoringAdmissionResult? admission,
        long outputCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputCapacity);
        var outputRange = new ByteRange(0, outputCapacity);
        GeneralAuthoringAdmissionIssue[] issues = admission is null ? [] :
            [.. admission.Issues.Where(static issue => issue.Intersection is not null)];
        return issues.Any(issue => !outputRange.Contains(issue.Intersection!.Value))
            ? []
            : Array.AsReadOnly(issues.Select(static issue => new MemoryLayoutConflict(
                issue.IssueId, issue.Intersection!.Value, issue.Message, issue.MappingIds)).ToArray());
    }

    /// <summary>
    /// Projects canonical physical geometry and, when supplied, the exact
    /// already-compiled composition overlay. This method performs no I/O,
    /// resolution, compilation, or byte execution.
    /// </summary>
    public static MemoryLayoutSnapshot Project(
        ResolvedCapability capability,
        ActiveSessionSnapshot authoring,
        CompiledComposition? compiledOverlay,
        IReadOnlyList<CtrlRamRegion>? ctrlRamRegions = null)
    {
        ArgumentNullException.ThrowIfNull(capability);
        ArgumentNullException.ThrowIfNull(authoring);
        ValidateIdentity(capability, authoring, compiledOverlay);

        (FirmwareMapGeometry? map, long capacity, ProjectionRegion[] primaryRegions,
            MemoryLayoutBankLocator[] bankLocators) = PrepareGeometry(capability, ctrlRamRegions);
        return ProjectDisplayFacts(capability, authoring, compiledOverlay, map, capacity, primaryRegions, bankLocators);
    }

    private static (FirmwareMapGeometry? Map, long Capacity, ProjectionRegion[] PrimaryRegions,
        MemoryLayoutBankLocator[] BankLocators) PrepareGeometry(
        ResolvedCapability capability, IReadOnlyList<CtrlRamRegion>? ctrlRamRegions)
    {
        V2CompiledCompositionDetails details = capability.CompiledComposition.V2Details;
        CompositionPlan plan = capability.CompiledComposition.Plan;
        ImageInitialization initialization = plan.OutputInitialization;
        FirmwareMapGeometry? map;
        long capacity;
        ProjectionRegion[] primaryRegions;
        MemoryLayoutBankLocator[] bankLocators = [];
        switch (details.Provenance.Context)
        {
            case IPhysicalCompilationContext mapContext:
                map = mapContext.Geometry;
                SourceEnvelopeExtent? envelope = mapContext.SourceEnvelope;
                capacity = envelope?.ActualOutputLength ?? map.CapacityBytes;
                if (initialization.Capacity != capacity ||
                    (mapContext is MapBoundV2CompilationContext legacy &&
                        (map.CapacityBytes != legacy.ResolvedMap.CapacityBytes ||
                         (envelope is null && map.CapacityBytes != capacity))))
                {
                    throw new ArgumentException(
                        "Compiled output and resolved physical-map capacities must agree.", nameof(capability));
                }
                if (mapContext.BankReference is not null)
                {
                    bankLocators = ProjectBankLocators(mapContext, map.AddressSpaceId, capacity);
                    primaryRegions = SelectBankPrimaryRegions(mapContext, ctrlRamRegions, bankLocators);
                }
                else
                {
                    primaryRegions = SelectPrimaryRegions(map, ctrlRamRegions);
                }
                if (envelope is not null)
                {
                    primaryRegions = ClipToSourceEnvelope(primaryRegions, envelope);
                }
                break;
            case LogicalOutputV2CompilationContext:
                if (!StringComparer.Ordinal.Equals(details.ExperienceId, ExperienceIds.GeneralMerge) ||
                    initialization.Kind != ImageInitializationKind.Blank)
                {
                    throw new ArgumentException(
                        "Logical memory-layout geometry is reserved for blank-initialized Customized Merge output.",
                        nameof(capability));
                }

                map = null;
                capacity = initialization.Capacity;
                primaryRegions = [
                    new ProjectionRegion(plan.OutputSpaceId, new ByteRange(0, capacity), MemoryContentRole.General,
                        CanonicalRegion: null, ReplaceRegionGroup.Common, CtrlRamRegionRole.Other),
                ];
                break;
            default:
                throw new ArgumentException(
                    "Memory-layout projection requires declared physical or logical output provenance.",
                    nameof(capability));
        }

        return (map, capacity, primaryRegions, bankLocators);
    }

    private static MemoryLayoutSnapshot ProjectDisplayFacts(
        ResolvedCapability capability, ActiveSessionSnapshot authoring, CompiledComposition? compiledOverlay,
        FirmwareMapGeometry? map, long capacity, ProjectionRegion[] primaryRegions, MemoryLayoutBankLocator[] bankLocators)
    {
        CompiledComposition composition = capability.CompiledComposition;
        CompositionPlan plan = composition.Plan;
        ImageInitialization initialization = plan.OutputInitialization;
        CompiledInputContract inputContract = composition.V2Details.InputContract;
        Dictionary<string, CompiledInputSlotRequirement> slotsById =
            inputContract.Slots.ToDictionary(static slot => slot.SlotId, StringComparer.Ordinal);
        Dictionary<string, AuthoringSlotState> statesById =
            authoring.Slots.ToDictionary(static slot => slot.DefinitionId, StringComparer.Ordinal);
        (Dictionary<string, string> slotsBySpace, Dictionary<string, CompiledInputSlotRequirement> requirementsByStateId) =
            ResolveAuthoringInputBindings(inputContract, slotsById, plan, authoring.DraftState, statesById);
        ValidateAuthoringSlots(requirementsByStateId, statesById);
        ContentSourceProjection contentSources = new(composition, slotsBySpace, statesById);

        MemoryLayoutPendingItem[] pendingItems = ProjectPendingItems(requirementsByStateId, statesById, authoring);
        string addressSpaceId = map?.AddressSpaceId ?? plan.OutputSpaceId;
        string? referenceSlotId = GetAdmittedReferenceSlot(initialization, slotsBySpace, statesById);
        MemoryLayoutSegment[] before = [.. primaryRegions.Select(region =>
            CreateInitialSegment(region, map, region.Range, addressSpaceId, initialization, referenceSlotId, contentSources))];
        MemoryLayoutSegment[] after = compiledOverlay is null
            ? before
            : ApplyOperations(primaryRegions, map, addressSpaceId, composition, slotsBySpace, statesById,
                contentSources, referenceSlotId);

        MemoryLayoutProjectedFacts facts = MemoryLayoutFactProjection.CreatePhysical(
            capability, authoring, map, addressSpaceId, capacity,
            (sourceSpaceId, range) => contentSources.FindOutputLocations(sourceSpaceId, range, after,
                compiledOverlay is null ? 0 : plan.OrderedOperations.Count),
            compiledOverlay,
            MemoryLayoutOutputWriteProjection.Create(compiledOverlay, addressSpaceId, slotsBySpace, bankLocators),
            compiledOverlay is null ? null : MemoryLayoutFactProjection.ProjectInputAreas(
                composition.V2Details.ExperienceId, after, contentSources.Inputs));

        IReadOnlyList<MemoryLayoutSectionLocator> sections = ProjectSections(capability, addressSpaceId, capacity, bankLocators);
        ContentSourceProjection displaySources = new(composition, slotsBySpace, statesById, declarationsOnly: true);
        facts = facts with
        {
            EndFlags = ProjectEndFlags(composition, authoring, map, addressSpaceId,
            (space, range) => displaySources.FindOutputLocations(space, range, after, plan.OrderedOperations.Count, sourcePosition: true))
        };
        return new MemoryLayoutSnapshot(capability, authoring, capacity, before, after, pendingItems,
            sections, bankLocators, facts);
    }

    private static void ValidateIdentity(
        ResolvedCapability capability,
        ActiveSessionSnapshot authoring,
        CompiledComposition? compiledOverlay)
    {
        if (!StringComparer.Ordinal.Equals(
                capability.Identity.RouteId,
                authoring.SelectedRouteId) ||
            !StringComparer.Ordinal.Equals(
                capability.Identity.WorkflowId,
                authoring.WorkflowId) ||
            !StringComparer.Ordinal.Equals(
                capability.CapabilityFingerprint,
                authoring.CapabilityFingerprint) ||
            capability.ResolutionToken != authoring.ResolutionToken)
        {
            throw new ArgumentException(
                "Authoring state must pin the exact resolved capability publication.",
                nameof(authoring));
        }

        if (compiledOverlay is not null &&
            !ReferenceEquals(compiledOverlay, capability.CompiledComposition))
        {
            throw new ArgumentException(
                "The optional overlay must be the exact compiled artifact owned by the capability.",
                nameof(compiledOverlay));
        }
    }

    private static ProjectionRegion[] SelectPrimaryRegions(
        FirmwareMapGeometry map,
        IReadOnlyList<CtrlRamRegion>? ctrlRamRegions)
    {
        FirmwareRegion[] roots =
        [
            .. map.Regions.Where(static region => region.ParentRegionId is null)
                .OrderBy(static region => region.Range.Start)
                .ThenBy(static region => region.RegionId, StringComparer.Ordinal),
        ];
        var fullRange = new ByteRange(0, map.CapacityBytes);
        if (!Tiles(roots, fullRange))
        {
            throw new ArgumentException(
                "Memory-layout projection requires canonical image roots that tile the complete output.",
                nameof(map));
        }

        List<FirmwareRegion> baseRegions = [.. roots];
        for (int index = 0; index < baseRegions.Count; index++)
        {
            FirmwareRegion root = baseRegions[index];
            FirmwareRegion[] children =
            [
                .. map.Regions
                    .Where(region => StringComparer.Ordinal.Equals(
                        region.ParentRegionId,
                        root.RegionId))
                    .OrderBy(static region => region.Range.Start)
                    .ThenBy(static region => region.RegionId, StringComparer.Ordinal),
            ];
            // Roots open one level. Below them only the TP container opens; a bank or DP stays one row.
            if ((root.ParentRegionId is null ||
                 (root.Kind == FirmwareRegionKind.Image && root.Owner == FirmwareRegionOwner.Tp)) &&
                Tiles(children, root.Range))
            {
                baseRegions.RemoveAt(index);
                baseRegions.InsertRange(index, children);
                index--;
            }
        }

        var ctrlRamByRegionId = new Dictionary<string, CtrlRamRegion>(StringComparer.Ordinal);
        foreach (CtrlRamRegion projected in ctrlRamRegions ?? [])
        {
            FirmwareRegion[] matches =
            [
                .. map.Regions.Where(region =>
                    region.Kind == FirmwareRegionKind.CtrlRam &&
                    projected.Start == region.Range.Start &&
                    (projected.Length == region.Range.Length ||
                        (projected.Role == CtrlRamRegionRole.DiffDlm &&
                            projected.Length > 0 && projected.Length < region.Range.Length))),
            ];
            if (matches.Length != 1 ||
                !ctrlRamByRegionId.TryAdd(matches[0].RegionId, projected))
            {
                throw new MemoryLayoutDisplayProjectionException(
                    "CtrlRAM display annotations must resolve one-to-one to canonical allocations.",
                    nameof(ctrlRamRegions));
            }
        }

        FirmwareRegion[] classifiedCtrlRamRegions =
        [
            .. map.Regions.Where(region => ctrlRamByRegionId.ContainsKey(region.RegionId)),
        ];

        SortedSet<long> boundaries = [0, map.CapacityBytes];
        foreach (FirmwareRegion region in baseRegions.Concat(classifiedCtrlRamRegions))
        {
            _ = boundaries.Add(region.Range.Start);
            _ = boundaries.Add(region.Range.EndExclusive);
        }
        long[] points = [.. boundaries];
        var primary = new List<ProjectionRegion>(points.Length - 1);
        for (int index = 0; index < points.Length - 1; index++)
        {
            var range = ByteRange.FromStartEndExclusive(points[index], points[index + 1]);
            FirmwareRegion canonical = classifiedCtrlRamRegions
                .Where(region => region.Range.Contains(range))
                .OrderBy(static region => region.Range.Length)
                .ThenBy(static region => region.RegionId, StringComparer.Ordinal)
                .FirstOrDefault() ?? baseRegions.Single(region => region.Range.Contains(range));
            primary.Add(new ProjectionRegion(
                canonical.RegionId,
                range,
                ClassifyContent(canonical),
                canonical,
                ctrlRamByRegionId.TryGetValue(canonical.RegionId, out CtrlRamRegion? ctrlRam)
                    ? ctrlRam.RegionGroup
                    : ctrlRamRegions is null
                        ? ReplaceRegionGroup.Common
                        : ReplaceRegionGroup.Base,
                ctrlRam?.Role ?? CtrlRamRegionRole.Other));
        }

        return [.. primary];
    }

    private static ProjectionRegion[] ClipToSourceEnvelope(
        IReadOnlyList<ProjectionRegion> templateRegions,
        SourceEnvelopeExtent envelope)
    {
        long actualEnd = envelope.ActualOutputLength;
        List<ProjectionRegion> projected = [];
        foreach (ProjectionRegion region in templateRegions)
        {
            if (region.Range.Start >= actualEnd)
            {
                continue;
            }

            long end = Math.Min(region.Range.EndExclusive, actualEnd);
            projected.Add(region with
            {
                Range = ByteRange.FromStartEndExclusive(region.Range.Start, end),
            });
        }

        long sourceEnd = Math.Max(envelope.LayoutTemplateCapacity, envelope.ActualSourceLength);
        if (sourceEnd > envelope.LayoutTemplateCapacity)
        {
            projected.Add(new ProjectionRegion(
                "preserved-dp-tail",
                ByteRange.FromStartEndExclusive(envelope.LayoutTemplateCapacity, sourceEnd),
                MemoryContentRole.Dp,
                CanonicalRegion: null,
                ReplaceRegionGroup.Common,
                CtrlRamRegionRole.Other));
        }
        if (actualEnd > sourceEnd)
        {
            projected.Add(new ProjectionRegion(
                "overlay-output-tail",
                ByteRange.FromStartEndExclusive(sourceEnd, actualEnd),
                MemoryContentRole.General,
                CanonicalRegion: null,
                ReplaceRegionGroup.Common,
                CtrlRamRegionRole.Other));
        }

        return [.. projected];
    }

    private static bool Tiles(IReadOnlyList<FirmwareRegion> regions, ByteRange range)
    {
        long cursor = range.Start;
        foreach (FirmwareRegion region in regions)
        {
            if (region.Range.Start != cursor || !range.Contains(region.Range))
            {
                return false;
            }

            cursor = region.Range.EndExclusive;
        }

        return cursor == range.EndExclusive;
    }

    private static void ValidateAuthoringSlots(
        Dictionary<string, CompiledInputSlotRequirement> requirements,
        Dictionary<string, AuthoringSlotState> states)
    {
        if (states.Count != requirements.Count ||
            states.Keys.Any(slotId => !requirements.ContainsKey(slotId)))
        {
            throw new ArgumentException(
                $"Authoring slot state must exactly reference the compiled input contract. " +
                $"Expected [{string.Join(", ", requirements.Keys.Order(StringComparer.Ordinal))}]; " +
                $"actual [{string.Join(", ", states.Keys.Order(StringComparer.Ordinal))}].",
                nameof(states));
        }
    }

    private static MemoryLayoutPendingItem[] ProjectPendingItems(
        IReadOnlyDictionary<string, CompiledInputSlotRequirement> requirements,
        Dictionary<string, AuthoringSlotState> states,
        ActiveSessionSnapshot authoring)
    {
        List<MemoryLayoutPendingItem> pending = [];
        foreach ((string stateId, CompiledInputSlotRequirement requirement) in requirements)
        {
            AuthoringSlotState state = states[stateId];
            if (IsAdmitted(state) ||
                (!requirement.Required && state.Lifecycle == AuthoringSlotLifecycle.Empty))
            {
                continue;
            }

            (
                MemoryLayoutReadiness readiness,
                MemoryLayoutPrerequisite prerequisite,
                MemoryLayoutNextAction nextAction,
                MemoryDiagnosticSeverity severity) = PendingLifecycle(state.Lifecycle);
            pending.Add(
                new MemoryLayoutPendingItem(
                    stateId,
                    requirement,
                    readiness,
                    prerequisite,
                    nextAction,
                    state.FileStamp?.AcceptedLength,
                    severity,
                    state.BlockingIssue is null
                        ? null
                        : new MemoryLayoutBlockedIssueReference(
                            authoring.ResolutionToken,
                            authoring.AuthoringRevision,
                            new AuthoringSlotPublicationIdentity(
                                state.DefinitionId,
                                state.SelectedPath,
                                state.FileStamp),
                            state.BlockingIssue)));
        }

        return
        [
            .. pending.OrderBy(static item => item.SlotId, StringComparer.Ordinal),
        ];
    }

    private static MemoryLayoutSegment CreateInitialSegment(
        ProjectionRegion region, FirmwareMapGeometry? map, ByteRange range, string addressSpaceId,
        ImageInitialization initialization, string? referenceSlotId, ContentSourceProjection contentSources,
        string? retainedCompanionSlotId = null)
    {
        return CreateSegment(region, map, range, addressSpaceId,
            InitialDisposition(region, initialization.Kind, referenceSlotId is not null),
            referenceSlotId is null ? null : initialization.ReferenceSpaceId, referenceSlotId, [],
            MemoryDiagnosticSeverity.None, MemorySelectionState.NotSelected, MemoryProcessorEffect.None,
            retainedCompanionSlotId, contentSources.Initial(range),
            initialization.Kind == ImageInitializationKind.Blank ? initialization.FillByte : null);
    }

    private static MemoryLayoutSegment[] ApplyOperations(
        ProjectionRegion[] primaryRegions,
        FirmwareMapGeometry? map,
        string addressSpaceId,
        CompiledComposition composition,
        Dictionary<string, string> slotsBySpace,
        Dictionary<string, AuthoringSlotState> statesById,
        ContentSourceProjection contentSources,
        string? referenceSlotId)
    {
        CompositionPlan plan = composition.Plan;
        ProjectedOperation[] planned = ProjectOperations(composition);
        Dictionary<ProjectionRegion, string> retainedCompanionSlots = ResolveRetainedCompanionSlots(
            primaryRegions,
            planned,
            slotsBySpace,
            statesById,
            composition.V2Details.CompositionKind);
        SortedSet<long> boundaries = [0, plan.OutputInitialization.Capacity];
        foreach (ProjectionRegion region in primaryRegions)
        {
            _ = boundaries.Add(region.Range.Start);
            _ = boundaries.Add(region.Range.EndExclusive);
        }

        foreach (ProjectedOperation operation in planned)
        {
            foreach (ByteRange range in operation.Ranges.Concat(operation.Operation.ExclusiveMergeSlots
                .Select(static slot => slot.DestinationRange)))
            {
                _ = boundaries.Add(range.Start);
                _ = boundaries.Add(range.EndExclusive);
            }
        }

        long[] points = [.. boundaries];
        List<MemoryLayoutSegment> segments = [];
        for (int index = 0; index < points.Length - 1; index++)
        {
            var range = ByteRange.FromStartEndExclusive(points[index], points[index + 1]);
            ProjectionRegion canonicalRegion = primaryRegions.Single(
                region => region.Range.Contains(range));
            CompositionOperation[] contributors =
            [
                .. planned.Where(operation => operation.Ranges.Any(write => write.Contains(range)))
                    .Select(static operation => operation.Operation),
            ];
            if (contributors.Length == 0)
            {
                segments.Add(CreateInitialSegment(canonicalRegion, map, range, addressSpaceId,
                    plan.OutputInitialization, referenceSlotId, contentSources,
                    referenceSlotId is null ? null : retainedCompanionSlots.GetValueOrDefault(canonicalRegion)));
                continue;
            }

            CompositionOperation dominant = contributors.LastOrDefault(
                static operation => operation.SourceSpaceId is not null ||
                    operation.Kind == CompositionOperationKind.ExclusiveMerge) ?? contributors[^1];
            MemoryLayoutContentSource? contentSource = contentSources.After(range);
            string? sourceSpaceId = dominant.Kind == CompositionOperationKind.ExclusiveMerge
                ? contentSource?.SourceSpaceId : dominant.SourceSpaceId;
            string? sourceSlotId = sourceSpaceId is not null &&
                slotsBySpace.TryGetValue(sourceSpaceId, out string? boundSlot)
                    ? boundSlot
                    : null;
            if (dominant.SourceSpaceId is not null &&
                composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null })
            {
                sourceSlotId ??= contentSource?.SourceSlotId;
            }
            bool sourceAdmitted = sourceSlotId is not null &&
                IsAdmitted(statesById[sourceSlotId]);
            MemoryDiagnosticSeverity severity = sourceSlotId is not null &&
                statesById[sourceSlotId].Lifecycle == AuthoringSlotLifecycle.Warning
                    ? MemoryDiagnosticSeverity.Warning
                    : MemoryDiagnosticSeverity.None;
            segments.Add(
                CreateSegment(
                    canonicalRegion,
                    map,
                    range,
                    addressSpaceId,
                    composition.V2Details.CompositionKind == CompositionKind.Merge
                        ? MemoryWorkflowDisposition.WillWrite
                        : MemoryWorkflowDisposition.WillReplace,
                    sourceSpaceId,
                    sourceSlotId,
                    contributors,
                    severity,
                    sourceAdmitted
                        ? MemorySelectionState.Selected
                        : MemorySelectionState.NotSelected,
                    contributors.Any(static operation =>
                        operation.ExternalProcessorInvocation is not null)
                            ? MemoryProcessorEffect.DeclaredWrite
                            : MemoryProcessorEffect.None,
                    contentSource: contentSource));
        }

        return [.. segments];
    }

    private static bool OperationWritesRange(
        CompositionOperation operation,
        ByteRange range)
    {
        return operation.DeclaredWriteRanges.Any(candidate => candidate.Contains(range));
    }

    private static string? GetAdmittedReferenceSlot(
        ImageInitialization initialization,
        Dictionary<string, string> slotsBySpace,
        Dictionary<string, AuthoringSlotState> statesById)
    {
        return initialization.Kind == ImageInitializationKind.Reference &&
            initialization.ReferenceSpaceId is not null &&
            slotsBySpace.TryGetValue(initialization.ReferenceSpaceId, out string? slotId) &&
            IsAdmitted(statesById[slotId])
                ? slotId
                : null;
    }

    private static bool IsAdmitted(AuthoringSlotState state)
    {
        return state.Lifecycle is
            AuthoringSlotLifecycle.Verified or AuthoringSlotLifecycle.Warning;
    }

    private static MemoryWorkflowDisposition InitialDisposition(
        ProjectionRegion region,
        ImageInitializationKind initializationKind,
        bool referenceAdmitted)
    {
        return initializationKind == ImageInitializationKind.Reference
            ? referenceAdmitted
                ? MemoryWorkflowDisposition.Kept
                : MemoryWorkflowDisposition.Resolved
            : region.ContentRole is
                MemoryContentRole.CustomerInformation or
                MemoryContentRole.Reserved or
                MemoryContentRole.Unmapped
                ? MemoryWorkflowDisposition.Resolved
                : MemoryWorkflowDisposition.Blank;
    }

    private static MemoryLayoutSegment CreateSegment(
        ProjectionRegion canonicalRegion,
        FirmwareMapGeometry? map,
        ByteRange range,
        string addressSpaceId,
        MemoryWorkflowDisposition disposition,
        string? sourceSpaceId,
        string? sourceSlotId,
        IReadOnlyList<CompositionOperation> contributingOperations,
        MemoryDiagnosticSeverity diagnosticSeverity,
        MemorySelectionState selection,
        MemoryProcessorEffect processorEffect,
        string? retainedCompanionSlotId = null,
        MemoryLayoutContentSource? contentSource = null,
        byte? initializationFillByte = null)
    {
        string segmentId = FormattableString.Invariant(
            $"{canonicalRegion.RegionId}:{range.Start:x}-{range.EndExclusive:x}");
        string groupId = ResolveLogicalCoverageGroupId(
            canonicalRegion.CanonicalRegion is null ? null : map, range, sourceSlotId, segmentId,
            retainedCompanionSlotId, canonicalRegion.BankRegion);
        return new MemoryLayoutSegment(segmentId, addressSpaceId, range, canonicalRegion.RegionId,
            canonicalRegion.CanonicalRegion, canonicalRegion.ContentRole, disposition,
            MemoryEndpointIdentity.NotApplicable, MemoryBankIdentity.NotApplicable,
            processorEffect, diagnosticSeverity, MemoryObservedChange.NotObserved, selection,
            MemoryFocusState.NotFocused, sourceSpaceId, sourceSlotId, contributingOperations, [], groupId,
            canonicalRegion.RegionGroup, canonicalRegion.CtrlRamRegionRole, contentSource,
            canonicalRegion.BankRegion, initializationFillByte);
    }

    private static MemoryContentRole ClassifyContent(FirmwareRegion region)
    {
        return region.Kind == FirmwareRegionKind.CtrlRam
            ? MemoryContentRole.CtrlRam
            : region.Owner switch
            {
                FirmwareRegionOwner.Dp => MemoryContentRole.Dp,
                FirmwareRegionOwner.Tp => MemoryContentRole.Tp,
                FirmwareRegionOwner.Ldc => MemoryContentRole.Ldc,
                FirmwareRegionOwner.Customer => MemoryContentRole.CustomerInformation,
                FirmwareRegionOwner.Reserved => MemoryContentRole.Reserved,
                _ when region.Kind == FirmwareRegionKind.Reserved =>
                    MemoryContentRole.Reserved,
                _ when region.Kind == FirmwareRegionKind.Unmapped =>
                    MemoryContentRole.Unmapped,
                FirmwareRegionOwner.System or
                FirmwareRegionOwner.Register or
                FirmwareRegionOwner.Shared or
                FirmwareRegionOwner.Unknown => MemoryContentRole.General,
                _ => throw new InvalidOperationException("Unknown canonical firmware-region owner."),
            };
    }

    private sealed record ProjectionRegion(
        string RegionId,
        ByteRange Range,
        MemoryContentRole ContentRole,
        FirmwareRegion? CanonicalRegion,
        ReplaceRegionGroup RegionGroup,
        CtrlRamRegionRole CtrlRamRegionRole,
        MemoryLayoutBankRegion? BankRegion = null);
}
