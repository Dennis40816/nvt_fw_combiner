using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum MemoryCoverageFillRole
{
    Neutral,
    Dp,
    /// <summary>Normal touch firmware.</summary>
    Tp,
    /// <summary>Backup touch firmware.</summary>
    TpBackup,
    /// <summary>LDC firmware.</summary>
    Ldc,
    /// <summary>General source or vector data.</summary>
    Source,
    /// <summary>Reference-owned bytes that remain preserved.</summary>
    Kept,
    Conflict,
    /// <summary>CtrlRAM without a more specific reviewed subtype.</summary>
    CtrlRam,
    /// <summary>NF CtrlRAM.</summary>
    CtrlRamNf,
    /// <summary>Normal CtrlRAM.</summary>
    CtrlRamNormal,
    /// <summary>MP CtrlRAM.</summary>
    CtrlRamMp,
    /// <summary>VN CtrlRAM.</summary>
    CtrlRamVn,
    /// <summary>Vector CtrlRAM.</summary>
    CtrlRamVector,
    DiffDlm,
}

internal sealed class MemoryCoverageSegmentViewModel
{
    private readonly string _accessibleBody;
    private readonly string _baseDisplayTitle;

    public MemoryCoverageSegmentViewModel(
        string rangeLabel,
        string sourceLabel,
        string detail,
        MemoryCoverageFillRole fillRole,
        double barWidth,
        MemoryWorkflowDisposition disposition = MemoryWorkflowDisposition.Resolved,
        MemoryObservedChange observedChange = MemoryObservedChange.NotObserved,
        MemoryDiagnosticSeverity diagnosticSeverity = MemoryDiagnosticSeverity.None,
        bool usesBaseFirmwarePattern = false,
        string? regionId = null,
        string? sourceSlotId = null,
        string? logicalSourceLabel = null,
        IReadOnlyList<MemoryLayoutPreservationDetail>? preservationDetails = null,
        ShellTextResources? text = null,
        ReplaceRegionGroup regionGroup = ReplaceRegionGroup.Common,
        long? rangeStart = null,
        long? rangeEndExclusive = null,
        string? addressRangeLabel = null,
        string? lengthLabel = null,
        string? compactDetail = null,
        string? changeLabel = null,
        string? logicalCoverageGroupId = null,
        MemoryContentRole contentRole = MemoryContentRole.General,
        CtrlRamRegionRole ctrlRamRegionRole = CtrlRamRegionRole.Other,
        IReadOnlyList<MemoryRegionFact>? processingFacts = null,
        string? sourceFieldLabel = null,
        string? displayTitle = null,
        string? addressSpaceId = null,
        bool isPrimaryContent = true,
        string? contentArtifactIdentity = null,
        IReadOnlyList<MemoryCoverageSegmentViewModel>? displayParts = null,
        ReplaceRegionGroup? displayGroup = null,
        long? totalLength = null,
        IReadOnlyList<ByteRange>? displayRanges = null,
        bool isDeclaredRegion = false,
        IReadOnlyList<MemoryCoverageSegmentViewModel>? declaredChildren = null, MemoryLayoutEndFlag? endFlag = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);
        if (!Enum.IsDefined(fillRole)) { throw new ArgumentOutOfRangeException(nameof(fillRole)); }
        if (!Enum.IsDefined(diagnosticSeverity)) { throw new ArgumentOutOfRangeException(nameof(diagnosticSeverity)); }
        if (!Enum.IsDefined(contentRole)) { throw new ArgumentOutOfRangeException(nameof(contentRole)); }
        if (!Enum.IsDefined(ctrlRamRegionRole)) { throw new ArgumentOutOfRangeException(nameof(ctrlRamRegionRole)); }
        if (addressRangeLabel is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(addressRangeLabel); }
        if (compactDetail is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(compactDetail); }
        if (logicalSourceLabel is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(logicalSourceLabel); }
        if (logicalCoverageGroupId is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(logicalCoverageGroupId); }
        if (rangeStart.HasValue != rangeEndExclusive.HasValue ||
            (rangeStart is { } start && rangeEndExclusive <= start))
        {
            throw new ArgumentOutOfRangeException(
                nameof(rangeEndExclusive),
                "A typed display range requires start < endExclusive.");
        }

        RangeLabel = rangeLabel;
        ContentArtifactIdentity = contentArtifactIdentity;
        EndFlag = endFlag;
        DisplayParts = displayParts ?? [];
        DisplayRanges = displayRanges;
        IsDeclaredRegion = isDeclaredRegion;
        DeclaredChildren = declaredChildren ?? [];
        IsPrimaryContent = isPrimaryContent;
        AddressRangeLabel = addressRangeLabel ?? rangeLabel;
        LengthLabel = lengthLabel ?? string.Empty;
        SizeValue = rangeStart is { } sizeStart && rangeEndExclusive is { } sizeEnd
            ? FormattableString.Invariant($"0x{totalLength ?? (sizeEnd - sizeStart):X} ({OutputLayoutPanelText.KiB(totalLength ?? (sizeEnd - sizeStart))})")
            : LengthLabel;
        ProcessingFacts = processingFacts?.ToArray() ?? [];
        SourceLabel = sourceLabel;
        LogicalSourceLabel = logicalSourceLabel ?? sourceLabel;
        Detail = detail;
        CompactDetail = compactDetail ?? detail;
        FillRole = fillRole;
        BarWidth = barWidth;
        Disposition = disposition;
        ObservedChange = observedChange;
        DiagnosticSeverity = diagnosticSeverity;
        RegionId = string.IsNullOrWhiteSpace(regionId) ? null : regionId;
        LogicalCoverageGroupId = logicalCoverageGroupId;
        SourceSlotId = string.IsNullOrWhiteSpace(sourceSlotId) ? null : sourceSlotId;
        ContentRole = contentRole;
        CtrlRamRegionRole = ctrlRamRegionRole;
        UsesKeptPattern = usesBaseFirmwarePattern;
        text ??= ShellTextResources.For(ShellLanguage.English);
        EndFlagStripLabel = endFlag?.Marker is { } marker ? text.FormatMemoryEndFlagAddress(marker) : string.Empty;
        SourceFieldLabel = sourceFieldLabel ?? text.MemorySourceLabel;
        DisplayTitle = displayTitle ?? (contentRole == MemoryContentRole.CustomerInformation ? text.MemoryCustomerInformationLabel : sourceLabel);
        SourceCaption = contentRole == MemoryContentRole.CustomerInformation ? text.FormatMemorySourceCaption(sourceLabel) : string.Empty;
        ChangeLabel = changeLabel ?? text.GetOutputLayoutStateLabel(disposition, observedChange);
        RegionGroup = regionGroup;
        DisplayGroup = displayGroup;
        RegionGroupLabel = text.GetReplaceRegionGroupTitle(regionGroup);
        RangeStart = rangeStart;
        RangeEndExclusive = rangeEndExclusive;
        AddressSpaceId = addressSpaceId;
        PreservationDetails =
        [
            .. (preservationDetails ?? []).Select(detail =>
                new DiffDlmPreservationDetailViewModel(detail, text)),
            .. DisplayParts.SelectMany(static part => part.PreservationDetails),
        ];
        PreservationSummary = PreservationDetails.Count > 0
            ? text.FormatDiffDlmPreservationSummary(PreservationDetails.Count)
            : fillRole == MemoryCoverageFillRole.DiffDlm
                ? text.FormatEntireDiffDlmSummary()
                : CompactDetail;
        DetailsLabel = text.FormatDiffDlmDetailsLabel();
        string preservationAccessibility = string.Join(
            ". ",
            PreservationDetails.Select(item =>
                $"{item.IcLabel}, {item.BlockLabel}, {item.ArtifactRangeLabel}, {item.FlashRangeLabel}, {item.DispositionLabel}"));
        string stateAccessibility = HasChangeState ? $"{ChangeLabel}. " : string.Empty;
        string additionalDetail = HasDistinctDetail ? $" {Detail}" : string.Empty;
        string preservation = preservationAccessibility.Length == 0 ? string.Empty : $" {preservationAccessibility}.";
        _accessibleBody = $"{RangeLabel}. {stateAccessibility}{PreservationSummary}.{preservation}{additionalDetail}";
        _baseDisplayTitle = DisplayTitle;
        AccessibleDetail = ComposeAccessibleDetail();
    }

    private string ComposeAccessibleDetail()
    {
        string plain = $"{SourceLabel}. {_accessibleBody}";
        return HasSourceCaption
            ? $"{DisplayTitle}. {SourceCaption}. {plain}"
            : DisplayTitle == SourceLabel ? plain : $"{DisplayTitle}. {SourceFieldLabel}: {SourceLabel}. {plain}";
    }

    /// <summary>
    /// Numbers a legend title that repeats on one rail; 0 restores the plain title. Only a row whose title
    /// is its source label may be numbered, so the ordinal replaces the source label in the accessible text.
    /// </summary>
    internal void SetDisplayOrdinal(int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        DisplayTitle = FormatDisplayTitle(_baseDisplayTitle, ordinal);
        AccessibleDetail = ordinal > 0 ? $"{DisplayTitle}. {_accessibleBody}" : ComposeAccessibleDetail();
    }

    internal static string FormatDisplayTitle(string title, int ordinal)
    {
        return ordinal > 0 ? FormattableString.Invariant($"{title} #{ordinal}") : title;
    }

    /// <summary>True for a primary row whose title is its source label, the only rows a repeated title may number.</summary>
    internal bool CanNumberRepeatedTitle => IsPrimaryContent &&
        ContentRole is not (MemoryContentRole.CtrlRam or MemoryContentRole.Unmapped or MemoryContentRole.Reserved) &&
        !UsesKeptPattern && StringComparer.Ordinal.Equals(_baseDisplayTitle, SourceLabel);

    /// <summary>Original physical parts used only to retain partial-fill geometry in a focus cell.</summary>
    public IReadOnlyList<MemoryCoverageSegmentViewModel> DisplayParts { get; }
    internal IReadOnlyList<ByteRange>? DisplayRanges { get; }
    internal string EndFlagStripLabel { get; }
    internal MemoryLayoutEndFlag? EndFlag { get; }
    internal bool IsDeclaredRegion { get; }
    internal IReadOnlyList<MemoryCoverageSegmentViewModel> DeclaredChildren { get; }
    internal IReadOnlyList<MemoryCoverageSegmentViewModel> ExpandableParts =>
        DeclaredChildren.Count > 0 ? DeclaredChildren : DisplayParts;
    internal IReadOnlyList<MemoryCoverageSegmentViewModel> Parts => DisplayParts.Count == 0 ? [this] : DisplayParts;

    /// <summary>Opaque Application-owned loaded BIN identity, valid only within its snapshot.</summary>
    public string? ContentArtifactIdentity { get; }

    /// <summary>Address range in half-open hex notation.</summary>
    public string RangeLabel { get; }
    /// <summary>Application-owned display eligibility; false retains only the exact rail geometry.</summary>
    public bool IsPrimaryContent { get; }

    /// <summary>Inclusive display range without the length suffix.</summary>
    public string AddressRangeLabel { get; }

    /// <summary>Display length kept in a separately aligned column.</summary>
    public string LengthLabel { get; }

    public string SizeValue { get; }
    public IReadOnlyList<MemoryRegionFact> ProcessingFacts { get; }
    public bool HasProcessingFacts => ProcessingFacts.Count > 0;

    /// <summary>Final source occupying this range.</summary>
    public string SourceLabel { get; }
    public string SourceFieldLabel { get; }

    public string DisplayTitle { get; private set; }
    public string SourceCaption { get; }
    public bool HasSourceCaption => SourceCaption.Length > 0;

    /// <summary>Topology-neutral source identity used by a cross-group logical item.</summary>
    public string LogicalSourceLabel { get; }

    public string Detail { get; }

    public bool HasDistinctDetail => !StringComparer.Ordinal.Equals(Detail, PreservationSummary);
    public bool HasAdditionalDetail => !HasProcessingFacts && HasDistinctDetail;

    public string CompactDetail { get; }

    public MemoryCoverageFillRole FillRole { get; }

    /// <summary>Shared theme foreground for text drawn directly on this range's fill.</summary>
    public string FillLabelForegroundResourceKey => EndFlag is { IsMismatch: true } ? "NfcWarningTextBrush" :
        EndFlag is { IsPending: true } or { IsExpected: true } ? "NfcTextStrongBrush" :
        FillRole is MemoryCoverageFillRole.Neutral or MemoryCoverageFillRole.Kept
        ? "NfcTextStrongBrush" : "NfcSurfaceBrush";

    public double BarWidth { get; }

    public MemoryWorkflowDisposition Disposition { get; }

    public MemoryObservedChange ObservedChange { get; }

    public MemoryDiagnosticSeverity DiagnosticSeverity { get; }

    public bool IsChanged => ObservedChange == MemoryObservedChange.Changed;

    public bool IsSelectedForWrite => MemoryLayoutSegment.IsWriteDisposition(Disposition);

    public bool HasAttentionDiagnostic => DiagnosticSeverity is
        MemoryDiagnosticSeverity.Warning or MemoryDiagnosticSeverity.Error;

    /// <summary>True when retained base-firmware bytes need a non-color visual pattern.</summary>
    public bool UsesKeptPattern { get; }

    public ReplaceRegionGroup? DisplayGroup { get; }

    /// <summary>Profile-owned selection identity for a replaceable physical region, when present.</summary>
    public string? RegionId { get; }

    /// <summary>Application-owned final identity for logical information grouping.</summary>
    public string? LogicalCoverageGroupId { get; }

    /// <summary>Typed canonical input slot supplying this range, when one exists.</summary>
    public string? SourceSlotId { get; }

    /// <summary>Application-owned physical/logical content role used only for compatible row coalescing.</summary>
    public MemoryContentRole ContentRole { get; }

    /// <summary>Application-owned CtrlRAM subtype used only for compatible row coalescing.</summary>
    public CtrlRamRegionRole CtrlRamRegionRole { get; }

    public string ChangeLabel { get; }

    /// <summary>Whether changed/kept state applies to this written or retained range.</summary>
    public bool HasChangeState => ChangeLabel.Length > 0;

    /// <summary>Typed Replace grouping supplied before localized display text.</summary>
    public ReplaceRegionGroup RegionGroup { get; }

    /// <summary>Localized endpoint/group context shown beside a compact physical range.</summary>
    public string RegionGroupLabel { get; }

    public long? RangeStart { get; }

    /// <summary>Canonical target address space, never inferred from a display label.</summary>
    public string? AddressSpaceId { get; }

    internal bool IsWithin(MemoryLayoutBankLocator bank)
    {
        return IsWithin(bank.AddressSpaceId, bank.Range);
    }

    internal bool IsWithin(string addressSpaceId, ByteRange range)
    {
        return AddressSpaceId == addressSpaceId && RangeStart >= range.Start && RangeEndExclusive <= range.EndExclusive;
    }

    /// <summary>Physical display continuity requires known ranges in the same declared address space.</summary>
    internal bool ImmediatelyFollows(MemoryCoverageSegmentViewModel previous)
    {
        return !string.IsNullOrWhiteSpace(AddressSpaceId) &&
            StringComparer.Ordinal.Equals(AddressSpaceId, previous.AddressSpaceId) &&
            RangeStart is >= 0 && previous.RangeStart is >= 0 &&
            RangeEndExclusive > RangeStart && previous.RangeEndExclusive > previous.RangeStart &&
            previous.RangeEndExclusive == RangeStart;
    }

    public long? RangeEndExclusive { get; }

    public IReadOnlyList<DiffDlmPreservationDetailViewModel> PreservationDetails { get; }

    public bool HasPreservationDetails => PreservationDetails.Count > 0;

    public string PreservationSummary { get; }

    public string DetailsLabel { get; }

    public string AccessibleDetail { get; private set; }

}

/// <summary>One localized display fact, formatted from an existing typed memory projection.</summary>
internal sealed record MemoryRegionFact(string Label, string Value);

/// <summary>Localized display-only projection of one canonical kept Diff NF range.</summary>
internal sealed class DiffDlmPreservationDetailViewModel
{
    internal DiffDlmPreservationDetailViewModel(
        MemoryLayoutPreservationDetail detail,
        ShellTextResources text)
    {
        IcLabel = text.FormatDiffDlmIcLabel(detail.BlockIndex);
        BlockLabel = text.FormatDiffDlmBlockLabel(detail.BlockIndex);
        ArtifactRangeLabel = text.FormatDiffDlmArtifactRangeLabel(
            detail.SourceSpaceId, FormatRange(detail.ArtifactRelativeRange));
        FlashRangeLabel = text.FormatDiffDlmFlashRangeLabel(FormatRange(detail.ResolvedRange));
        DispositionLabel = text.FormatDiffDlmKeptDisposition();
    }

    /// <summary>One-based physical IC label.</summary>
    public string IcLabel { get; }
    public string BlockLabel { get; }
    /// <summary>Source-artifact identity and half-open relative range.</summary>
    public string ArtifactRangeLabel { get; }
    /// <summary>Half-open resolved Flash range.</summary>
    public string FlashRangeLabel { get; }
    public string DispositionLabel { get; }

    private static string FormatRange(ByteRange range)
    {
        return FormattableString.Invariant($"[0x{range.Start:X}, 0x{range.EndExclusive:X})");
    }
}
