using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Composition;

/// <summary>Stable completed health priority for one selected input.</summary>
public enum FirmwareInputInspectionSeverity
{
    /// <summary>The input satisfies its compiled policy and metadata is readable.</summary>
    Valid,

    /// <summary>The input is accepted but requires user attention.</summary>
    Warning,

    /// <summary>The input blocks Build.</summary>
    Blocking,
}

/// <summary>Informational AB version facts decoded only from the canonical accepted source view.</summary>
public sealed record AbMergeInputFacts(
    string AddressSpaceId,
    IReadOnlyList<CompiledInputVersionObservation> Versions)
{
    /// <summary>Optional admitted format from this input's primary FWConfig, not a current-settings lookup.</summary>
    public EventBufferFormatObservation? EventBufferFormat { get; init; }

    /// <summary>
    /// Read-only TP SVN stamp of this accepted AB TP input from the exact compiled plan; independent of the
    /// Event Buffer format admission and never compared with the other TP input.
    /// </summary>
    public TpSvnObservation? TpSvn { get; init; }
}

/// <summary>Immutable display evidence from a successful AB format resolution; ranges remain in the source input.</summary>
public sealed record EventBufferFormatObservation(
    byte RawByte,
    string FormatId,
    string DisplayName,
    long ConfigurationGeneration,
    string ConfigurationSourceSha256,
    string PrimaryStructureId,
    FirmwareAddressedRange PrimaryRange,
    FirmwareArtifactIdentity ArtifactIdentity)
{
    /// <summary>Canonical name of this observed byte, separate from the effective format's DisplayName alias.</summary>
    public string? DetectedDisplayName => GetDetectedDisplayName(RawByte);

    /// <summary>Input name from the observed byte, falling back to the label captured at admission.</summary>
    public string PreferredDisplayName => DetectedDisplayName ?? DisplayName;

    internal static string? GetDetectedDisplayName(byte? rawByte)
    {
        return rawByte is byte value ? FirmwareEventBufferFormatDisplayNames.GetDisplayName(value) : null;
    }
}

/// <summary>Firmware facts read from the canonical NVT-located FWConfig Backup block.</summary>
public sealed record FirmwareConfigMetadataSnapshot(
    long FirmwareConfigBackupStart,
    string CommonFwVersion,
    byte FirmwareVersion,
    byte FirmwareVersionBar,
    bool IsFirmwareVersionBarValid,
    byte FirmwareSubVersion,
    byte ChipNumber,
    ushort ProjectId,
    string? PostbuildCategory,
    FirmwareConfigHardwareMetadata Hardware);

/// <summary>DP version token projected without exposing the application flash-map catalog type.</summary>
public readonly record struct DpVersionMetadata(string VersionToken)
{
    /// <summary>Human-readable DP version shared by every typed input surface.</summary>
    public string DisplayValue => FormatDisplayValue(VersionToken);

    /// <summary>Formats the canonical four-hex-digit DP token for client display.</summary>
    public static string FormatDisplayValue(string versionToken)
    {
        ArgumentNullException.ThrowIfNull(versionToken);
        return versionToken.Length == 4
            ? $"D{versionToken[..2]}-{versionToken[2..]}"
            : $"D{versionToken}";
    }
}

/// <summary>CMI DP facts projected for output naming and shell display.</summary>
public readonly record struct CmiDpCodeMetadata(
    byte MajorVersionByte,
    byte MinorVersionNibble,
    ushort JiraNumber,
    long Register16Offset)
{
    /// <summary>Four uppercase hex digits used by FlashCode naming: DP major byte then minor nibble.</summary>
    public string VersionToken => FormattableString.Invariant($"{MajorVersionByte:X2}{MinorVersionNibble:X2}");

    /// <summary>Technical AUTO_PRJ badge, or <see langword="null"/> when Jira is zero.</summary>
    public string? JiraBadge => JiraNumber == 0 ? null : $"AUTO_PRJ-{JiraNumber}";
}

/// <summary>
/// A verified NVT Backup FWConfig suggestion for the shared client IC-number selection.
/// It exists only when the selected image has exactly one valid NVT Backup location.
/// </summary>
public sealed record FirmwareContextSuggestion(
    string IcId,
    string NumberToken,
    byte ChipNumber,
    string CommonFwVersion,
    ushort ProjectId);

/// <summary>Compatibility shape for CtrlRAM naming; terminal artifact classification alone owns DP metadata applicability.</summary>
public enum BaseFirmwareArtifactKind
{
    /// <summary>The available bytes do not establish a declared TP-only or FlashCode shape.</summary>
    Unknown,

    /// <summary>A declared TP work prefix or a full container with only erased/cleared DP regions.</summary>
    TpFirmware,

    /// <summary>A declared full Flash container containing programmed DP bytes.</summary>
    FlashCode,
}

/// <summary>Non-terminal CtrlRAM Base discovery state before an exact replacement compilation exists.</summary>
public enum CtrlRamBaseDiscoveryReadiness
{
    /// <summary>The inspection did not establish a valid base-only discovery result.</summary>
    NotApplicable,

    /// <summary>The base was inspected and may declare replacement inputs, but no replacement is compiled yet.</summary>
    Inspected,
}

/// <summary>Immutable origin of the advisory IC marker attached to an inspection snapshot.</summary>
public enum FirmwareIcHintSource
{
    /// <summary>No provenance was supplied, so advisory consumers retain their existing behavior.</summary>
    Unknown,

    /// <summary>The marker came from the selected file name.</summary>
    FileName,

    /// <summary>The marker came from the bounded printable-header fallback scan.</summary>
    PrintableHeader,
}

/// <summary>One read-only client projection decoded from one immutable firmware image read.</summary>
public sealed partial record FirmwareInspectionSnapshot(
    string? DetectedIcId,
    FirmwareConfigMetadataSnapshot? FirmwareConfig,
    DpVersionMetadata? DpVersion,
    CmiDpCodeMetadata? CmiDpCode,
    FirmwareContextSuggestion? ContextSuggestion,
    CtrlRamInspectionDisplay? CtrlRamDisplay,
    BaseFirmwareArtifactKind BaseFirmwareArtifactKind = BaseFirmwareArtifactKind.Unknown)
{
    private const int FirmwareIcHintHeaderProbeLength = 256 * 1024;

    /// <summary>Whether the selected IC offers Event Buffer display names.</summary>
    public bool ShowEventBufferNames { get; init; } = true;
    /// <summary>Whether the selected IC offers TP SVN display.</summary>
    public bool ShowTpSvn { get; init; } = true;

    /// <summary>Typed advisory-marker provenance; defaults to Unknown for existing producers.</summary>
    public FirmwareIcHintSource DetectedIcHintSource { get; init; }

    /// <summary>Content identity captured from the same immutable bytes used by this inspection.</summary>
    public FileStamp? FileStamp { get; init; }

    /// <summary>Read-only same-inspection bytes for diagnostics, including blocked inputs; never Build admission.</summary>
    public FirmwareInspectionCapture? Capture { get; init; }

    /// <summary>Application-owned profile-declared artifact classification and its typed evidence.</summary>
    public CompiledFirmwareArtifactClassification? ArtifactClassification { get; init; }

    /// <summary>Optional canonical Event Buffer byte selected by this exact Standard input inspection.</summary>
    public byte? StandardEventBufferFormatVersion { get; init; }

    /// <summary>Canonical name of the Standard byte, if listed.</summary>
    public string? StandardEventBufferDisplayName =>
        EventBufferFormatObservation.GetDetectedDisplayName(StandardEventBufferFormatVersion);

    /// <summary>Optional read-only common Event Buffer display byte for one captured AB TP input.</summary>
    public byte? AbCommonEventBufferFormatVersion { get; init; }

    /// <summary>Admitted AB byte and name, or the common observation when no format was admitted.</summary>
    public (byte RawByte, string? DisplayName)? AbEventBufferDisplay =>
        AbMergeFacts?.EventBufferFormat is { } format
            ? (format.RawByte, format.PreferredDisplayName)
            : AbCommonEventBufferFormatVersion is byte raw
                ? (raw, EventBufferFormatObservation.GetDetectedDisplayName(raw)) : null;

    /// <summary>
    /// Optional read-only TP SVN stamp of this exact Standard TP input, or of a current Standard CtrlRAM
    /// Base, read from the same capture through the exact Standard plan; never a FWConfig field.
    /// </summary>
    public TpSvnObservation? StandardTpSvn { get; init; }

    /// <summary>Optional profile-selected BKL MCU version from this captured LDC input.</summary>
    public byte? LdcVersion { get; init; }

    /// <summary>AB-specific typed inspection when the request names one compiled AB input space.</summary>
    public AbMergeInputFacts? AbMergeFacts { get; init; }

    /// <summary>Shared Application-owned terminal slot health for the current compiled input.</summary>
    public AuthoringInputSlotStatus? InputSlotStatus { get; init; }

    /// <summary>Canonical catalog owning the attached coherent input-inspection batch.</summary>
    public AuthoringCapabilityCatalogSnapshot? InputSlotCatalog { get; init; }

    /// <summary>Exact canonical prerequisite blocking DP metadata projection, when one is pending.</summary>
    public FirmwareMetadataPrerequisite? DpMetadataPrerequisite { get; init; }

    /// <summary>Exact typed authoring issues that prevented this input batch from compiling.</summary>
    public IReadOnlyList<CompositionIssue> AuthoringCompilationIssues { get; init; } = [];

    /// <summary>Source-specific producer findings retained when exact compilation is refused.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionFinding> AuthoringCompilationFindings { get; init; } = [];

    /// <summary>Typed non-terminal CtrlRAM Base discovery result.</summary>
    public CtrlRamBaseDiscoveryReadiness CtrlRamBaseDiscoveryReadiness { get; init; }

    /// <summary>Complete same-capture CtrlRAM reference classification and bank facts.</summary>
    public CtrlRamBaseInspection? CtrlRamBaseInspection { get; init; }

    [GeneratedRegex(@"(?<!\d)(?:NT)?(?:(?<bt>51928(?:BT|JT))|(?<ic>519\d{2})(?:TT)?(?!\d))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FirmwareIcHintMarker();

    /// <summary>Prefers a file name marker over the bounded header hint. Neither selects an IC.</summary>
    public static (string? IcId, FirmwareIcHintSource Source) DetectIcHint(string path, ReadOnlySpan<byte> image)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Match marker = FirmwareIcHintMarker().Match(Path.GetFileNameWithoutExtension(path));
        return marker.Success
            ? (marker.Groups["bt"].Success ? "NT51928BT" : $"NT{marker.Groups["ic"].Value}", FirmwareIcHintSource.FileName)
            : DetectFirmwareIcHintFromHeader(image) is { } header
                ? (header, FirmwareIcHintSource.PrintableHeader) : (null, FirmwareIcHintSource.Unknown);
    }

    /// <summary>Only filename hints may be suppressed by a declared perfect family.</summary>
    public static bool IsIcMismatch([NotNullWhen(true)] string? detected, FirmwareIcHintSource source,
        string selected, IReadOnlyList<string> choices, ICompositionCapabilityExperience capabilities)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(capabilities);
        return !string.IsNullOrWhiteSpace(detected) && !StringComparer.OrdinalIgnoreCase.Equals(detected, selected) &&
            choices.Contains(detected, StringComparer.OrdinalIgnoreCase) &&
            (source != FirmwareIcHintSource.FileName || !capabilities.ArePerfectFamilyMembers(selected, detected));
    }

    private static string? DetectFirmwareIcHintFromHeader(ReadOnlySpan<byte> image)
    {
        int length = Math.Min(image.Length, FirmwareIcHintHeaderProbeLength);
        ReadOnlySpan<byte> probe = image[..length];
        for (int index = 0; index <= probe.Length - 5; index++)
        {
            if (probe[index] != (byte)'5' ||
                probe[index + 1] != (byte)'1' ||
                probe[index + 2] != (byte)'9' ||
                !IsAsciiDigit(probe[index + 3]) ||
                !IsAsciiDigit(probe[index + 4]))
            {
                continue;
            }

            if (index > 0 && IsAsciiDigit(probe[index - 1]))
            {
                continue;
            }

            int endExclusive = index + 5;
            // 51928BT/JT is its own IC, not NT51928; "| 0x20" folds the ASCII letter case.
            if (probe[index + 3] == (byte)'2' && probe[index + 4] == (byte)'8' &&
                endExclusive + 1 < probe.Length &&
                (probe[endExclusive] | 0x20) is 'b' or 'j' &&
                (probe[endExclusive + 1] | 0x20) == 't')
            {
                return "NT51928BT";
            }

            if (endExclusive < probe.Length && IsAsciiDigit(probe[endExclusive]))
            {
                continue;
            }

            return $"NT519{(char)probe[index + 3]}{(char)probe[index + 4]}";
        }

        return null;
    }

    private static bool IsAsciiDigit(byte value)
    {
        return value is >= (byte)'0' and <= (byte)'9';
    }
}

/// <summary>Diagnostic bytes owned by the inspection and bound to their complete-file identity.</summary>
public sealed record FirmwareInspectionCapture(FileStamp FileStamp, ReadOnlyMemory<byte> Bytes);

/// <summary>Optional CtrlRAM display context projected during firmware inspection.</summary>
public sealed record CtrlRamInspectionRequest(string NumberToken, CtrlRamAuthoringDraftState? Draft = null);

/// <summary>Materialized CtrlRAM shell projections derived from the inspected base firmware.</summary>
public sealed record CtrlRamInspectionDisplay(
    string NumberToken,
    IReadOnlyList<CtrlRamRegion> Regions,
    IReadOnlyList<ReplaceInputSlot> InputSlots,
    string? Issue = null)
{
    /// <summary>Declared Initial Code geometry for an unavailable, display-only input card.</summary>
    public CtrlRamLayoutSlotRegion? InitialCodeRegion { get; init; }

    /// <summary>Declared LDC geometry, including regions unavailable at the selected topology.</summary>
    public CtrlRamLayoutSlotRegion? LdcRegion { get; init; }
}

/// <summary>One declared flash-map region shown as a display-only input card.</summary>
public sealed record CtrlRamLayoutSlotRegion(string RegionId, ByteRange Range);

/// <summary>The one workflow that owns the compiled input bindings of an inspection batch.</summary>
public enum FirmwareInspectionWorkflow
{
    /// <summary>Files are read for metadata only; no input is bound.</summary>
    MetadataOnly,

    /// <summary>Normal Standard Merge input slots.</summary>
    StandardMerge,

    /// <summary>AB code merge input slots.</summary>
    AbMerge,

    /// <summary>CtrlRAM Replace Base and replacement inputs.</summary>
    CtrlRamReplace,
}

/// <summary>One named firmware projection requested from a shared distinct-path read batch.</summary>
public sealed record FirmwareInspectionSnapshotInput(
    string InspectionId,
    string Path,
    string? TpPath = null,
    CtrlRamInspectionRequest? CtrlRamRequest = null,
    string? AddressSpaceId = null,
    string? AbMergeTopologyToken = null,
    long AuthoringRevision = 1,
    ResolvedCapability? ExactCapability = null,
    AbMergeDpMode AbMergeDpMode = AbMergeDpMode.Normal)
{
    /// <summary>The batch workflow when this input is bound to one of its address spaces; otherwise only its file is read.</summary>
    public FirmwareInspectionWorkflow BindingIn(FirmwareInspectionWorkflow batch)
    {
        return AddressSpaceId is null ? FirmwareInspectionWorkflow.MetadataOnly : batch;
    }
}

/// <summary>One coherent compiled input-inspection batch mapped to client inspection ids.</summary>
public sealed record FirmwareInspectionStatusBatch(
    AuthoringCapabilityCatalogSnapshot? Catalog,
    IReadOnlyDictionary<string, AuthoringInputSlotStatus> Statuses,
    IReadOnlyList<CompositionIssue> Issues,
    CtrlRamBaseDiscoveryResult? CtrlRamBaseDiscovery = null)
{
    /// <summary>Optional BKL MCU version projected from this batch's metadata inspection.</summary>
    public byte? LdcVersion { get; init; }

    /// <summary>Complete reference facts and the effective authoring draft for this batch.</summary>
    public CtrlRamBaseInspection? CtrlRamBaseInspection { get; init; }

    /// <summary>Source-specific diagnostics from a refused exact compilation.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionFinding> Findings { get; init; } = [];

    public static FirmwareInspectionStatusBatch Empty { get; } =
        new(null, new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal), []);

    /// <summary>
    /// Gets the sole publication-bound metadata plan returned by a completed
    /// exact authoring inspection; discovery-only catalogs return null.
    /// </summary>
    public ResolvedMetadataPlan? ExactMetadataPlan =>
        Catalog?.Routes.Count == 1
            ? Catalog.Routes[0].ExactCapability?.MetadataPlan
            : null;
}

/// <summary>One Application-owned base-only discovery result keyed to the caller inspection identity.</summary>
public sealed record CtrlRamBaseDiscoveryResult(
    string InspectionId,
    CtrlRamBaseDiscoveryReadiness Readiness);

/// <summary>One coherent AB Merge inspection batch mapped to client inspection ids.</summary>
public sealed record AbMergeInspectionBatch(
    AuthoringCapabilityCatalogSnapshot? Catalog,
    IReadOnlyDictionary<string, AuthoringInputSlotStatus> Statuses,
    IReadOnlyDictionary<string, AbMergeInputFacts> Facts,
    IReadOnlyList<CompositionIssue> Issues)
{
    /// <summary>Optional BKL MCU version projected from this batch's metadata inspection.</summary>
    public byte? LdcVersion { get; init; }

    public static AbMergeInspectionBatch Empty { get; } =
        new(
            null,
            new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal),
            new Dictionary<string, AbMergeInputFacts>(StringComparer.Ordinal),
            []);
}

/// <summary>One named materialized result from a shared distinct-path read batch.</summary>
public sealed record FirmwareInspectionSnapshotResult(
    string InspectionId,
    FirmwareInspectionSnapshot Inspection);

/// <summary>One distinct-path inspection batch over coherent content reads.</summary>
public sealed class FirmwareInspectionBatchResult
{
    public FirmwareInspectionBatchResult(
        IReadOnlyDictionary<string, FirmwareInspectionSnapshot> inspectionsById,
        IReadOnlyDictionary<string, FileStamp?> fileStamps,
        IEnumerable<string> unstableFilePaths)
    {
        ArgumentNullException.ThrowIfNull(inspectionsById);
        ArgumentNullException.ThrowIfNull(fileStamps);
        ArgumentNullException.ThrowIfNull(unstableFilePaths);
        InspectionsById = new ReadOnlyDictionary<string, FirmwareInspectionSnapshot>(
            new Dictionary<string, FirmwareInspectionSnapshot>(inspectionsById, StringComparer.Ordinal));
        FileStamps = new ReadOnlyDictionary<string, FileStamp?>(
            new Dictionary<string, FileStamp?>(fileStamps, StringComparer.Ordinal));
        UnstableFilePaths = Array.AsReadOnly(
        [
            .. unstableFilePaths
                .Distinct(StringComparer.Ordinal)
                .OrderBy(static path => path, StringComparer.Ordinal),
        ]);
    }

    /// <summary>Inspection projections keyed by the caller-supplied inspection id.</summary>
    public IReadOnlyDictionary<string, FirmwareInspectionSnapshot> InspectionsById { get; }

    /// <summary>Accepted content identities keyed by path; unreadable or changing sources have null.</summary>
    public IReadOnlyDictionary<string, FileStamp?> FileStamps { get; }

    /// <summary>Paths whose content changed during their coherent read.</summary>
    public IReadOnlyList<string> UnstableFilePaths { get; }

    /// <summary>True when no source changed during its read; unreadable paths retain null stamps.</summary>
    public bool IsContentStable => UnstableFilePaths.Count == 0;
}

/// <summary>Typed Replace presentation group derived before the UI boundary.</summary>
public enum ReplaceRegionGroup
{
    /// <summary>Cascade-only or DiffDLM content.</summary>
    Cascade,
    /// <summary>Shared or unpartitioned content.</summary>
    Common,
    /// <summary>Master-controller content.</summary>
    Master,
    /// <summary>Right-slave content.</summary>
    SlaveRight,
    /// <summary>Left-slave content.</summary>
    SlaveLeft,
    /// <summary>Retained base-firmware content.</summary>
    Base,
    /// <summary>Content outside the reviewed grouping vocabulary.</summary>
    Other,
}

/// <summary>Typed workflow role used to admit a Replace input to canonical inspection.</summary>
public enum ReplaceInputRole
{
    /// <summary>No fixed Replace inspection workflow is declared.</summary>
    None,
    /// <summary>One DP Replace input selected by the exact compiled contract.</summary>
    Dp,
    /// <summary>One CtrlRAM Replace input selected by the exact compiled contract.</summary>
    CtrlRam,
}

/// <summary>One typed CtrlRAM section retained with an input discovery projection.</summary>
public sealed record CtrlRamInputDescriptionSection(
    string DisplayName,
    ReplaceRegionGroup RegionGroup,
    long MaximumLength,
    long TargetStart,
    string TitleStem);

/// <summary>One physical destination and the full source prefix consumed by its resolved input.</summary>
public sealed record CtrlRamInputGuidanceTarget(
    string RegionId,
    ReplaceRegionGroup RegionGroup,
    long TargetStart,
    long RequiredInputLength);

/// <summary>Structured CtrlRAM input facts retained independently from display text.</summary>
public sealed record CtrlRamInputDescriptionFacts
{
    /// <summary>Creates input facts with a nonempty list of distinct physical targets.</summary>
    public CtrlRamInputDescriptionFacts(
        string SourceFileName,
        IReadOnlyList<CtrlRamInputDescriptionSection> Sections,
        bool RequiresDiffNfMerge,
        string TitleStem,
        IReadOnlyList<CtrlRamInputGuidanceTarget> InputGuidanceTargets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(SourceFileName);
        ArgumentNullException.ThrowIfNull(Sections);
        ArgumentException.ThrowIfNullOrWhiteSpace(TitleStem);
        ArgumentNullException.ThrowIfNull(InputGuidanceTargets);
        if (InputGuidanceTargets.Count == 0 ||
            InputGuidanceTargets.Select(static target => target.RegionId).Distinct(StringComparer.Ordinal).Count() != InputGuidanceTargets.Count)
        {
            throw new ArgumentException("CtrlRAM guidance must identify each physical target exactly once.", nameof(InputGuidanceTargets));
        }
        foreach (CtrlRamInputGuidanceTarget target in InputGuidanceTargets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(target.RegionId);
            ArgumentOutOfRangeException.ThrowIfNegative(target.TargetStart);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(target.RequiredInputLength);
        }

        this.SourceFileName = SourceFileName;
        this.Sections = Sections;
        this.RequiresDiffNfMerge = RequiresDiffNfMerge;
        this.TitleStem = TitleStem;
        this.InputGuidanceTargets = Array.AsReadOnly(InputGuidanceTargets.ToArray());
    }

    public string SourceFileName { get; }

    public IReadOnlyList<CtrlRamInputDescriptionSection> Sections { get; }

    /// <summary>Full input requirements and distinct physical destinations, never processing-block slices.</summary>
    public IReadOnlyList<CtrlRamInputGuidanceTarget> InputGuidanceTargets { get; }

    public bool RequiresDiffNfMerge { get; }

    public string TitleStem { get; }

    /// <summary>Whether the input targets more than one distinct physical region.</summary>
    public bool IsShared => TargetRegionCount > 1;

    /// <summary>Positive count of distinct topology-resolved physical target region ids.</summary>
    public int TargetRegionCount => InputGuidanceTargets.Count;
}

/// <summary>Closed CtrlRAM family role used by detailed memory presentation.</summary>
public enum CtrlRamRegionRole
{
    /// <summary>NF CtrlRAM.</summary>
    Nf,
    /// <summary>Normal CtrlRAM.</summary>
    Normal,
    /// <summary>MP CtrlRAM.</summary>
    Mp,
    /// <summary>VN CtrlRAM.</summary>
    Vn,
    /// <summary>Vector CtrlRAM.</summary>
    Vector,
    /// <summary>DiffDLM or DIFF CtrlRAM.</summary>
    DiffDlm,
    /// <summary>CtrlRAM outside the approved detailed family vocabulary.</summary>
    Other,
}

/// <summary>One file slot declared by the selected Replace workflow.</summary>
public sealed record ReplaceInputSlot(
    string SlotId,
    string Title,
    string Description,
    bool IsOptional,
    string AddressSpaceId,
    string? RegionId,
    string CompiledSlotId,
    string? SelectionGroupId = null,
    ReplaceRegionGroup RegionGroup = ReplaceRegionGroup.Common,
    ReplaceInputRole InputRole = ReplaceInputRole.None,
    CtrlRamInputDescriptionFacts? CtrlRamDescription = null);

/// <summary>One CtrlRAM region row for shell display.</summary>
public sealed record CtrlRamRegion(
    string RegionId,
    string DisplayName,
    long Start,
    long Length,
    bool IsMultiChipOnly,
    ReplaceRegionGroup RegionGroup,
    CtrlRamRegionRole Role);
