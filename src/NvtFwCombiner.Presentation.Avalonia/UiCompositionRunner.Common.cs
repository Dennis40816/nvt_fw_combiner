using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static partial class UiCompositionRunner
{
    internal static IReadOnlyList<MemoryCoverageSegmentViewModel> GetMemoryRegions(
        MemoryLayoutSnapshot layout, IReadOnlyList<ByteRange> windows, ShellTextResources text, string? parent,
        string parentTitle, string parentRoleTitle)
    {
        IReadOnlyList<MemoryLayoutRegion> nodes = MemoryLayoutProjector.ProjectRegions(layout, windows, parent);
        return Convert(nodes, parentTitle, parentRoleTitle, parent);

        IReadOnlyList<MemoryCoverageSegmentViewModel> Convert(IReadOnlyList<MemoryLayoutRegion> regions,
            string title, string roleTitle, string? parentId)
        {
            int ordinal = 0;
            return [.. regions.Select(region =>
            {
                List<MemoryCoverageSegmentViewModel> parts = [.. region.Coverage.Select(segment =>
                    ToMemoryCoverageSegment(layout, segment, text, [], includeRegions: false))];
                string ownRoleTitle = text.GetMemoryContentTitle(region.ContentRole, parts[0].CtrlRamRegionRole);
                string regionTitle = ownRoleTitle == roleTitle
                    ? MemoryCoverageSegmentViewModel.FormatDisplayTitle(title, ++ordinal) : ownRoleTitle;
                IReadOnlyList<MemoryCoverageSegmentViewModel> children = Convert(region.Children, regionTitle, ownRoleTitle, region.Declaration.RegionId);
                return MemoryCoverageBarProjection.ContentRun(parts, text, region, children, regionTitle);
            }).Concat(layout.EndFlags.Where(flag => flag.ParentRegionId == parentId &&
                windows.Any(window => window.Contains(flag.OutputRange.Range))).Select(flag =>
            {
                ByteRange range = flag.OutputRange.Range;
                string label = text.GetMemoryEndFlagTitle(flag);
                string detail = text.FormatMemoryEndFlag(flag);
                return new MemoryCoverageSegmentViewModel(FormatMemoryRange(range).Label, detail, detail,
                    MemoryCoverageFillRole.Tp, range.Length, text: text,
                    rangeStart: range.Start, rangeEndExclusive: range.EndExclusive,
                    addressRangeLabel: FormatMemoryRange(range).Address, displayTitle: label,
                    addressSpaceId: flag.OutputRange.AddressSpaceId, sourceSlotId: flag.SlotId,
                    logicalCoverageGroupId: $"end-flag:{flag.SlotId}:{flag.IsExpected}",
                    contentRole: MemoryContentRole.Tp, endFlag: flag);
            })).OrderBy(static node => node.RangeStart)];
        }
    }

    /// <summary>Projects one accepted canonical memory layout into display-only rows.</summary>
    internal static (
        string RangeLabel,
        IReadOnlyList<MemoryMapRowViewModel> Rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) GetMemoryDisplay(
        PresentationCompositionServices services,
        ActiveSessionSnapshot acceptedSession,
        ShellTextResources text,
        out MemoryLayoutSnapshot snapshot,
        GeneralAuthoringAdmissionResult? admission = null,
        IReadOnlyList<CtrlRamRegion>? ctrlRamRegions = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(acceptedSession);
        ArgumentNullException.ThrowIfNull(text);
        ResolvedCapability capability = acceptedSession.ExactCapability ??
            throw new InvalidOperationException(
                "Memory projection requires an exact compiled capability.");
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(
            capability,
            acceptedSession,
            capability.CompiledComposition,
            ctrlRamRegions);
        snapshot = layout;
        Dictionary<string, MemoryDisplaySource> sources = MemoryDisplaySourceProjection.SelectedSources(layout, acceptedSession);
        // A rejected draft can overlap outside the output. The map cannot place that conflict,
        // so it draws none and the page reports the admission blocker instead.
        var output = new ByteRange(0, layout.Capacity);
        IReadOnlyList<MemoryLayoutConflict> conflicts = admission is null ||
            admission.Issues.Any(issue => issue.Intersection is { } overlap && !output.Contains(overlap))
            ? []
            : MemoryLayoutProjector.ProjectAdmissionConflicts(admission, layout.Capacity);
        return (
            FormatMemoryRange(output).Label,
            [
                .. layout.AfterSegments.Where(static segment => segment.IsPrimaryContent).Select(segment => ToMemoryMapRow(layout, segment, text)),
                .. conflicts.Select(conflict => ToMemoryMapRow(conflict, text)),
            ],
            [
                .. layout.AfterSegments.Select(segment => ToMemoryCoverageSegment(layout, segment, text, sources)),
                .. conflicts.Select(conflict => ToMemoryCoverageSegment(layout, conflict, text)),
            ]);
    }

    internal static IReadOnlyList<MemoryCoverageSegmentViewModel> GetMemoryOverview(
        MemoryLayoutSnapshot layout, ShellTextResources text, MemoryLayoutBankLocator? bank = null)
    {
        if (bank is not null && !layout.Banks.Contains(bank))
        {
            throw new ArgumentException("The viewport must belong to the accepted memory snapshot.", nameof(bank));
        }
        ByteRange viewport = bank?.Range ?? new ByteRange(0, layout.Capacity);
        List<MemoryCoverageSegmentViewModel> overview = [];
        foreach (MemoryLayoutSectionLocator section in layout.SectionLocators)
        {
            if (section.Range.Intersect(viewport) is not { } range)
            {
                continue;
            }
            (string Label, string Address, string Length) = FormatMemoryRange(range);
            string title = text.GetMemorySectionTitle(section.ContentRole);
            overview.Add(new(
                Label, title,
                section.IsImageContainer ? text.MemoryDpImageContextDetail :
                    section.IsImageOverlay ? text.MemoryTpOverlayContextDetail : text.MemorySectionContextDetail,
                section.ContentRole == MemoryContentRole.Tp ? MemoryCoverageFillRole.Tp :
                section.ContentRole == MemoryContentRole.Dp ? MemoryCoverageFillRole.Dp :
                MemoryCoverageFillRole.Neutral, range.Length,
                text: text, rangeStart: range.Start, rangeEndExclusive: range.EndExclusive,
                addressRangeLabel: Address,
                contentRole: section.ContentRole, displayTitle: title, addressSpaceId: section.AddressSpaceId,
                declaredChildren: section.ContentRole == MemoryContentRole.Tp ? GetMemoryRegions(layout, [range], text,
                    section.CanonicalRegion?.RegionId, title, title) : null,
                processingFacts: [.. section.Fields.Select(field => new MemoryRegionFact(field.CanonicalRegion.RegionId,
                    FormattableString.Invariant($"{field.AddressSpaceId} [0x{field.Range.Start:X},0x{field.Range.EndExclusive:X})")))]));
        }
        return overview.AsReadOnly();
    }

    /// <summary>Projects a typed pending state when no exact authoring publication exists.</summary>
    internal static (
        string RangeLabel,
        IReadOnlyList<MemoryMapRowViewModel> Rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) GetPendingMemoryDisplay(
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite,
        ActiveSessionSnapshot? authoring = null, IReadOnlyList<string>? requiredAddressSpaces = null)
    {
        return GetPendingMemoryDisplay(text, slots, fallbackPrerequisite, out _, authoring, requiredAddressSpaces);
    }

    internal static (
        string RangeLabel,
        IReadOnlyList<MemoryMapRowViewModel> Rows,
        IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments) GetPendingMemoryDisplay(
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite,
        out MemoryLayoutPendingDisplay projection,
        ActiveSessionSnapshot? authoring = null, IReadOnlyList<string>? requiredAddressSpaces = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(slots);
        FirmwareSlotViewModel[] current = [.. slots];
        projection = MemoryLayoutProjector.ProjectPending(authoring,
            current.Select(static slot => new MemoryLayoutPendingInput(slot.SlotId, slot.AddressSpaceId,
                !slot.DeclaredIsOptional, slot.FilePath, slot.InputIssueStatus, slot.CompiledSlotId,
                slot.InputAvailabilityIssue, slot.InputAuthoringIssues)), fallbackPrerequisite, requiredAddressSpaces);
        string? pendingSlotId = projection.SlotId;
        FirmwareSlotViewModel? pending = current.FirstOrDefault(slot => slot.SlotId == pendingSlotId);
        (string waitingLabel, string detail) = projection.Readiness == MemoryLayoutReadiness.Blocked
            ? text.GetBlockingInputText(projection, pending!.Title)
            : pending is null ? text.GetPendingInputText(projection.FallbackPrerequisite)
            : text.GetPendingInputText(projection.ArtifactKind, pending.Title);
        string unavailableLabel = text.NotAvailableLabel;
        return (
            waitingLabel,
            [new MemoryMapRowViewModel(
                unavailableLabel,
                new MemoryPlanSource(MemoryPlanSourceKind.NoOutput),
                projection.Action,
                new MemoryPlanSource(MemoryPlanSourceKind.Localized, waitingLabel),
                detail,
                text)],
            [new MemoryCoverageSegmentViewModel(
                unavailableLabel,
                waitingLabel,
                detail,
                projection.Severity == MemoryDiagnosticSeverity.Error ? MemoryCoverageFillRole.Conflict : MemoryCoverageFillRole.Neutral,
                300d,
                diagnosticSeverity: projection.Severity,
                text: text,
                addressRangeLabel: unavailableLabel,
                lengthLabel: string.Empty,
                compactDetail: detail,
                logicalCoverageGroupId: $"pending:{pending?.SlotId ?? fallbackPrerequisite.ToString()}")]);
    }

    private static MemoryMapRowViewModel ToMemoryMapRow(
        MemoryLayoutSnapshot layout,
        MemoryLayoutSegment segment,
        ShellTextResources text)
    {
        MemoryLayoutSegment before = layout.BeforeSegments.Single(candidate =>
            candidate.Range.Contains(segment.Range));
        return new MemoryMapRowViewModel(
            FormatMemoryRange(segment.Range).Label,
            MemorySource(before, text),
            segment.Action,
            MemorySource(segment, text),
            MemoryDetail(layout, segment, text),
            text);
    }

    private static MemoryMapRowViewModel ToMemoryMapRow(
        MemoryLayoutConflict conflict,
        ShellTextResources text)
    {
        return new MemoryMapRowViewModel(
            FormatMemoryRange(conflict.Range).Label,
            new MemoryPlanSource(MemoryPlanSourceKind.Output),
            MemoryPlanActionKind.Blocked,
            new MemoryPlanSource(MemoryPlanSourceKind.OverlapError),
            text.FormatMemoryLayoutConflictDetail(conflict.MappingIds),
            text);
    }

    private static MemoryCoverageSegmentViewModel ToMemoryCoverageSegment(
        MemoryLayoutSnapshot layout,
        MemoryLayoutSegment segment,
        ShellTextResources text,
        Dictionary<string, MemoryDisplaySource> sources, bool includeRegions = true)
    {
        bool initialized = segment.InitializationFillByte.HasValue;
        string sourceLabel = initialized
            ? $"0x{segment.InitializationFillByte:X2}"
            : text.GetMemoryPlanSourceLabel(segment.ContentSource is { } content && content.SourceSpaceId != segment.SourceSpaceId
                ? ArtifactSource(content.ArtifactKind, content.SourceSpaceId) : MemorySource(segment, text));
        string logicalSourceLabel = segment.ContentRole == MemoryContentRole.CtrlRam
            ? ShellTextResources.GetCtrlRamRegionTechnicalLabel(segment.CtrlRamRegionRole)
            : sourceLabel;
        string? sourceTitle = segment.SourceKind == MemoryArtifactKind.Other &&
            segment.SourceSpaceId is { } sourceSpace && sources.TryGetValue(sourceSpace, out MemoryDisplaySource? source)
                ? source.FileName : null;
        string? displayTitle = segment.ContentRole == MemoryContentRole.CtrlRam
            ? text.FormatMemoryCtrlRamTitle(segment.CtrlRamRegionRole, segment.RegionGroup)
            : segment.SourceSpaceId is null || segment.ContentRole == MemoryContentRole.Reserved
            ? text.GetMemoryContentTitle(segment.ContentRole, segment.CtrlRamRegionRole)
            : sourceTitle;
        (string Label, string Address, string Length) = FormatMemoryRange(segment.Range);
        return new MemoryCoverageSegmentViewModel(
            Label,
            sourceLabel,
            MemoryDetail(layout, segment, text),
            ResolveCoverageFillRole(segment),
            300d * segment.Range.Length / layout.Capacity,
            disposition: segment.Disposition,
            observedChange: segment.ObservedChange,
            diagnosticSeverity: segment.DiagnosticSeverity,
            usesBaseFirmwarePattern: segment.IsReferenceContent,
            regionId: segment.RegionId,
            sourceSlotId: segment.SourceSlotId,
            logicalSourceLabel: logicalSourceLabel,
            preservationDetails: segment.PreservationDetails,
            text: text,
            regionGroup: segment.RegionGroup,
            displayGroup: layout.AfterDisplayGroups[segment.LogicalCoverageGroupId],
            rangeStart: segment.Range.Start,
            rangeEndExclusive: segment.Range.EndExclusive,
            addressSpaceId: segment.AddressSpaceId,
            isPrimaryContent: segment.IsPrimaryContent,
            contentArtifactIdentity: segment.ContentSource?.ArtifactIdentity,
            addressRangeLabel: Address,
            lengthLabel: Length,
            compactDetail: MemoryCompactDetail(segment, sourceLabel, text),
            logicalCoverageGroupId: segment.LogicalCoverageGroupId,
            contentRole: segment.ContentRole,
            ctrlRamRegionRole: segment.CtrlRamRegionRole,
            processingFacts: text.FormatMemoryLayoutTechnicalFacts(segment.RegionId, layout.BlankFillByte, segment.ContributingOperations),
            declaredChildren: includeRegions ? GetMemoryRegions(layout, [segment.Range], text, segment.RegionId,
                displayTitle ?? sourceLabel, text.GetMemoryContentTitle(segment.ContentRole, segment.CtrlRamRegionRole)) : null,
            sourceFieldLabel: initialized ? text.MemoryInitializationLabel : text.MemorySourceLabel,
            displayTitle: displayTitle);
    }

    private static MemoryCoverageSegmentViewModel ToMemoryCoverageSegment(
        MemoryLayoutSnapshot layout,
        MemoryLayoutConflict conflict,
        ShellTextResources text)
    {
        string detail = text.FormatMemoryLayoutConflictDetail(conflict.MappingIds);
        (string Label, string Address, string Length) = FormatMemoryRange(conflict.Range);
        return new MemoryCoverageSegmentViewModel(
            Label,
            text.GetMemoryPlanSourceLabel(new MemoryPlanSource(MemoryPlanSourceKind.OverlapError)),
            detail,
            MemoryCoverageFillRole.Conflict,
            300d * conflict.Range.Length / layout.Capacity,
            diagnosticSeverity: MemoryDiagnosticSeverity.Error,
            text: text,
            rangeStart: conflict.Range.Start,
            rangeEndExclusive: conflict.Range.EndExclusive,
            addressSpaceId: layout.AddressSpaceId,
            addressRangeLabel: Address,
            lengthLabel: Length,
            compactDetail: detail,
            logicalCoverageGroupId: $"conflict:{conflict.ConflictId}");
    }

    private static MemoryPlanSource MemorySource(MemoryLayoutSegment segment, ShellTextResources text)
    {
        if (segment.SourceSpaceId is null)
        {
            MemoryPlanSource[] contributors = [.. segment.ContributingOperations
                .SelectMany(static operation => operation.ExclusiveMergeSlots)
                .Select(static slot => ArtifactSource(MemoryLayoutProjector.GetArtifactKind(slot.SourceSpaceId), slot.SourceSpaceId))];
            if (contributors.Length > 0)
            {
                return new(MemoryPlanSourceKind.Localized, string.Join(
                    text.MemoryContributingSourceSeparator, contributors.Select(text.GetMemoryPlanSourceLabel)));
            }
        }

        (bool isInitialization, string value, _) = text.GetMemoryUnassignedSource(segment.InitializationFillByte);
        return segment.IsReferenceContent
                ? new(MemoryPlanSourceKind.BaseFirmware)
                : segment.SourceSpaceId is { } sourceSpaceId
                    ? DynamicCtrlRamReplacementIds.TryFormatDisplayLabel(sourceSpaceId, out string sourceLabel)
                        ? new(
                            MemoryPlanSourceKind.Technical,
                            segment.ContentRole == MemoryContentRole.CtrlRam
                                ? DynamicCtrlRamReplacementIds.FormatRegionDisplayLabel(segment.BankRegion?.LocalRegion.RegionId ?? segment.RegionId)
                                : sourceLabel)
                        : ArtifactSource(segment.SourceKind, sourceSpaceId)
                    : new(MemoryPlanSourceKind.Localized, isInitialization
                        ? $"{text.MemoryInitializationLabel}: {value}"
                        : value);
    }

    private static string MemoryDetail(
        MemoryLayoutSnapshot layout,
        MemoryLayoutSegment segment,
        ShellTextResources text)
    {
        return text.FormatMemoryLayoutTechnicalDetail(
            segment.RegionId,
            layout.BlankFillByte,
            segment.ContributingOperations);
    }

    private static string MemoryCompactDetail(
        MemoryLayoutSegment segment,
        string sourceLabel,
        ShellTextResources text)
    {
        string compactSourceLabel = segment.SourceKind switch
        {
            MemoryArtifactKind.DpReplacement => "DP BIN",
            MemoryArtifactKind.LdcReplacement => "LDC BIN",
            MemoryArtifactKind.Other or MemoryArtifactKind.Dp or MemoryArtifactKind.Tp or MemoryArtifactKind.Ldc or
                MemoryArtifactKind.Reference or MemoryArtifactKind.DpAb or MemoryArtifactKind.TpA or MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => sourceLabel,
            _ => throw new ArgumentOutOfRangeException(nameof(segment)),
        };
        return segment.DetailKind switch
        {
            MemoryPlanDetailKind.Initialization or MemoryPlanDetailKind.Unassigned => text.GetMemoryUnassignedSource(segment.InitializationFillByte).Detail,
            MemoryPlanDetailKind.ReferenceKept => text.GetOutputLayoutBaseDetail(false),
            MemoryPlanDetailKind.ReferenceRestored => text.GetOutputLayoutBaseDetail(true),
            MemoryPlanDetailKind.Source => text.FormatOutputLayoutSourceDetail(compactSourceLabel, segment.Disposition),
            MemoryPlanDetailKind.ProtectedCustomerInformationFromDp or MemoryPlanDetailKind.ProtectedCustomerInformationFromDpReplacement or
                MemoryPlanDetailKind.ReservedUnwritten or MemoryPlanDetailKind.Unmapped or MemoryPlanDetailKind.CopiedFromDp or
                MemoryPlanDetailKind.OverlaidFromTp => text.GetMemoryPlanDetail(segment.DetailKind),
            _ => throw new ArgumentOutOfRangeException(nameof(segment)),
        };
    }

    private static MemoryPlanSource ArtifactSource(MemoryArtifactKind kind, string identity)
    {
        return kind switch
        {
            MemoryArtifactKind.Dp => new(MemoryPlanSourceKind.DpBin),
            MemoryArtifactKind.DpReplacement => new(MemoryPlanSourceKind.DpReplacementBin),
            MemoryArtifactKind.Tp => new(MemoryPlanSourceKind.TpBin),
            MemoryArtifactKind.Ldc => new(MemoryPlanSourceKind.LdcBin),
            MemoryArtifactKind.LdcReplacement => new(MemoryPlanSourceKind.LdcReplacementBin),
            MemoryArtifactKind.Reference => new(MemoryPlanSourceKind.BaseFirmware),
            MemoryArtifactKind.DpAb => new(MemoryPlanSourceKind.DpAb),
            MemoryArtifactKind.TpA => new(MemoryPlanSourceKind.Tpa),
            MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => new(MemoryPlanSourceKind.Tpb),
            MemoryArtifactKind.Other => new(MemoryPlanSourceKind.Technical, identity),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    internal static (string Label, string Address, string Length) FormatMemoryRange(ByteRange range)
    {
        string address = OutputLayoutPanelText.AddressRange(range.Start, range.EndExclusive);
        string length = OutputLayoutPanelText.Length(range.Length);
        return ($"{address} ({length})", address, length);
    }

    private static MemoryCoverageFillRole ResolveCoverageFillRole(MemoryLayoutSegment segment)
    {
        if (segment.ContentRole == MemoryContentRole.CtrlRam)
        {
            return ResolveCtrlRamCoverageFillRole(segment.CtrlRamRegionRole);
        }

        if (segment.IsReferenceContent)
        {
            return MemoryCoverageFillRole.Kept;
        }

        if (segment.ContentRole is MemoryContentRole.CustomerInformation or MemoryContentRole.Reserved)
        {
            return MemoryCoverageFillRole.Neutral;
        }

        MemoryContentRole role = segment.ContentAttribution switch
        {
            MemoryArtifactKind.Dp or MemoryArtifactKind.DpReplacement or MemoryArtifactKind.DpAb => MemoryContentRole.Dp,
            MemoryArtifactKind.Tp or MemoryArtifactKind.TpA => MemoryContentRole.Tp,
            MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => MemoryContentRole.TpBackup,
            MemoryArtifactKind.Ldc or MemoryArtifactKind.LdcReplacement => MemoryContentRole.Ldc,
            MemoryArtifactKind.Other or MemoryArtifactKind.Reference => segment.ContentRole,
            _ => throw new ArgumentOutOfRangeException(nameof(segment)),
        };
        return role switch
        {
            MemoryContentRole.Dp => MemoryCoverageFillRole.Dp,
            MemoryContentRole.Tp => MemoryCoverageFillRole.Tp,
            MemoryContentRole.TpBackup => MemoryCoverageFillRole.TpBackup,
            MemoryContentRole.Ldc => MemoryCoverageFillRole.Ldc,
            MemoryContentRole.CtrlRam => ResolveCtrlRamCoverageFillRole(
                segment.CtrlRamRegionRole),
            MemoryContentRole.General => MemoryCoverageFillRole.Source,
            MemoryContentRole.CustomerInformation or
            MemoryContentRole.Reserved or
            MemoryContentRole.Unmapped => MemoryCoverageFillRole.Neutral,
            _ => MemoryCoverageFillRole.Neutral,
        };
    }

    internal static MemoryCoverageFillRole ResolveCtrlRamCoverageFillRole(
        CtrlRamRegionRole role)
    {
        return role switch
        {
            CtrlRamRegionRole.Nf => MemoryCoverageFillRole.CtrlRamNf,
            CtrlRamRegionRole.Normal => MemoryCoverageFillRole.CtrlRamNormal,
            CtrlRamRegionRole.Mp => MemoryCoverageFillRole.CtrlRamMp,
            CtrlRamRegionRole.Vn => MemoryCoverageFillRole.CtrlRamVn,
            CtrlRamRegionRole.Vector => MemoryCoverageFillRole.CtrlRamVector,
            CtrlRamRegionRole.DiffDlm => MemoryCoverageFillRole.DiffDlm,
            CtrlRamRegionRole.Other => MemoryCoverageFillRole.CtrlRam,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
        };
    }
}
