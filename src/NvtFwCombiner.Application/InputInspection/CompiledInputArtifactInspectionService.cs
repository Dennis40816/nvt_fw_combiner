using System.Security.Cryptography;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Stable generic issue codes emitted by compiled input inspection.</summary>
public static class InputArtifactInspectionIssueCodes
{
    /// <summary>A canonical TP FWConfig declares a zero IC Count.</summary>
    public const string TpChipCountRequired = FirmwareConfigChipCountDiagnostics.RequiredIssueCode;

    /// <summary>A canonical TP FWConfig IC Count cannot be read.</summary>
    public const string TpChipCountUnreadable = FirmwareConfigChipCountDiagnostics.UnreadableIssueCode;

    /// <summary>The source matches one compiler-owned expected outer length.</summary>
    public const string Ready = "input.inspection.ready";

    /// <summary>The selected source could not be materialized for inspection.</summary>
    public const string SourceUnreadable = "input.inspection.source-unreadable";

    /// <summary>The required input or its bytes are unavailable for exact authoring compilation.</summary>
    public const string CompilationPrerequisiteUnavailable = "input.inspection.compilation-prerequisite-unavailable";

    /// <summary>The selected file name does not satisfy the compiler-owned extension contract.</summary>
    public const string ExtensionNotAccepted = "input.inspection.extension-not-accepted";

    /// <summary>An accepted AB input has no readable informational version metadata.</summary>
    public const string AbVersionMetadataUnknown = "ab.input.version-unknown";
}

/// <summary>Stable health priority for one input inspected against a compiled contract.</summary>
public enum CompiledInputArtifactInspectionSeverity
{
    /// <summary>The selected source satisfies the compiled input policy.</summary>
    Valid,

    /// <summary>The source is accepted, but the diagnostic must remain visible.</summary>
    Warning,

    /// <summary>The source cannot be used by Build.</summary>
    Blocking,
}

/// <summary>Typed corrective action for a compiled input diagnostic.</summary>
public enum CompiledInputArtifactInspectionNextAction
{
    /// <summary>No corrective action is required.</summary>
    None,

    /// <summary>Select a readable local input source.</summary>
    SelectReadableInput,

    /// <summary>Select an input that reaches the compiled required end.</summary>
    SelectCompatibleInput,

    /// <summary>Review the ignored half-open trailing range before Build.</summary>
    ReviewIgnoredTrailingBytes,

    /// <summary>Review an unexpected accepted outer length.</summary>
    ReviewUnexpectedOuterLength,

    /// <summary>Review informational version metadata that could not be decoded.</summary>
    ReviewUnknownVersion,
}

/// <summary>
/// Path-free diagnostic for one immutable source inspected against one compiled input-space binding.
/// Fixed workflows retain this result with the accepted bytes and their exact compiled binding.
/// </summary>
public sealed record CompiledInputArtifactInspectionResult(
    string AddressSpaceId,
    string SlotId,
    long ActualLength,
    string ActualSha256,
    long RequiredEndExclusive,
    IReadOnlyList<long> ExpectedOuterLengths,
    ByteRange? AcceptedSnapshotRange,
    string? AcceptedSnapshotSha256,
    ByteRange? IgnoredTrailingRange,
    CompiledInputArtifactInspectionSeverity Severity,
    string IssueCode,
    bool BlocksBuild,
    CompiledInputArtifactInspectionNextAction NextAction)
{
    /// <summary>All evaluated findings in stable publication order, independently of the legacy summary.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionFinding> Findings { get; internal init; } = [];

    /// <summary>Optional path-free evidence from the same compiled validation evaluation.</summary>
    public InputDiagnosticEvidence? DiagnosticEvidence { get; init; }

    /// <summary>Typed blocking TP admission cause, retaining source geometry for diagnostics only.</summary>
    public CompositionIssue? AdmissionIssue { get; init; }

    /// <summary>Operation identity published by the inspection or its compiled validation owner.</summary>
    public string? IssueOperationId { get; init; }

    internal InputArtifactExecutionSnapshotSummary? ExecutionSnapshot =>
        AcceptedSnapshotRange is { } range && AcceptedSnapshotSha256 is { } sha256
            ? new InputArtifactExecutionSnapshotSummary(range, sha256, IgnoredTrailingRange)
            : null;

    /// <summary>Returns the decoded Backup when the display reads the same full TP view and declaration.</summary>
    public FirmwareConfigMetadata? GetFullImageTpBackup(FirmwareNvtEndFlagResolution endFlag)
    {
        return Tp is { Issue: null } tp && tp.PrefixLength == ActualLength && tp.EndFlag == endFlag
            ? tp.Metadata : null;
    }

    internal TpInputInspection? Tp { get; init; }
    /// <summary>Declared footer method of the accepted input, whose last 16 bytes are then not payload; null without a footer.</summary>
    public VendorFooterIntent? ReferenceFooter { get; internal init; }
    /// <summary>Every declared field of that footer, in the stored order, for display.</summary>
    public VendorFooterParseResult? FooterFields { get; internal init; }
    /// <summary>Identity of the bytes before that footer, which are what the run consumes.</summary>
    internal FileStamp? PayloadStamp { get; private init; }

    /// <summary>Restates an inspection of the payload for the whole source file, whose remaining bytes are ignored.</summary>
    internal CompiledInputArtifactInspectionResult ForSource(FileStamp source)
    {
        return this with
        {
            ActualLength = source.AcceptedLength,
            ActualSha256 = source.Sha256,
            PayloadStamp = new FileStamp(ActualLength, ActualSha256),
            IgnoredTrailingRange = ByteRange.FromStartEndExclusive(IgnoredTrailingRange?.Start ?? ActualLength, source.AcceptedLength),
        };
    }
    internal TpPairInspection? AcceptedPair { get; init; }
    internal IReadOnlyList<(string RuleId, InputLoadValidationEvaluationResult Result)> InputLoad { get; init; } = [];
    internal IReadOnlyList<CompiledReferenceBankObservation> ReferenceBanks { get; init; } = [];

    /// <summary>Number of immutable source bytes excluded from the execution snapshot.</summary>
    public long IgnoredTrailingBytes => IgnoredTrailingRange?.Length ?? 0;
}

internal sealed record TpPairInspection(AbMergeTopologyAdmissionResult Topology, AbMergeFormatSelection? Format);

internal sealed record TpInputInspection(
    int PrefixLength, FirmwareNvtEndFlagResolution EndFlag, byte? ChipCount, FirmwareConfigMetadata Metadata,
    InputDiagnosticEvidence? Evidence, CompositionIssue? Issue);

/// <summary>
/// Inspects an immutable source using only one compiler-owned input contract. Informational IC,
/// filename, PID, version, and hash values cannot select or modify the policy.
/// </summary>
public static class CompiledInputArtifactInspectionService
{
    /// <summary>Inclusive fixed-workflow complete-file read ceiling (decimal 100 MB).</summary>
    public const long MaximumContentReadBytes = 100_000_000;

    /// <summary>
    /// Resolves the inclusive complete-file read ceiling from one compiler-owned input binding.
    /// Resource admission remains distinct from firmware geometry and normalization.
    /// </summary>
    public static long ResolveMaximumContentReadBytes(
        CompiledComposition composition,
        string addressSpaceId)
    {
        ArgumentNullException.ThrowIfNull(composition);
        (CompiledInputSpaceBinding _, CompiledInputSlotRequirement slot) = ResolveBinding(
            composition.V2Details.InputContract,
            addressSpaceId);
        if (slot.Normalization is CompiledTruncateCtrlRamInputNormalization)
        {
            return MaximumContentReadBytes;
        }

        long declaredMaximum = slot.LengthRequirement switch
        {
            CompiledExactBytesInputLengthRequirement exact => exact.Bytes,
            CompiledExactResolvedMapCapacityInputLengthRequirement exact => exact.Bytes,
            CompiledBoundedInputLengthRequirement bounded => bounded.MaximumBytes,
            CompiledSourceViewCoverageInputLengthRequirement { MaximumBytes: { } maximum } => maximum,
            CompiledSourceViewCoverageInputLengthRequirement => MaximumContentReadBytes,
            _ => throw new InvalidOperationException(
                "Unknown compiled input length requirement for content-read admission."),
        };
        long ceiling = Math.Min(MaximumContentReadBytes, declaredMaximum);
        string experienceId = composition.V2Details.ExperienceId;
        return experienceId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge ||
            (addressSpaceId == CompositionAddressSpaceIds.ReferenceBase && experienceId == ExperienceIds.CtrlRamReplace)
                ? Math.Min(MaximumContentReadBytes, checked(ceiling + VendorFooterReader.Length)) : ceiling;
    }

    /// <summary>Returns the strictest read ceiling for one logical path across its exact non-AB bindings.</summary>
    public static long ResolveMaximumContentReadBytes(
        string path,
        IEnumerable<FirmwareInspectionSnapshotInput> inputs)
    {
        long maximum = MaximumContentReadBytes;
        foreach (FirmwareInspectionSnapshotInput input in inputs.Where(input =>
                     StringComparer.Ordinal.Equals(path, input.Path)))
        {
            string? addressSpaceId = ResolveCompiledAddressSpaceId(input);
            if (input.ExactCapability is null || addressSpaceId is null || input.AbMergeAddressSpaceId is not null)
            {
                continue;
            }

            maximum = Math.Min(
                maximum,
                ResolveMaximumContentReadBytes(
                    input.ExactCapability.CompiledComposition,
                    addressSpaceId));
        }

        return maximum;
    }

    private static string? ResolveCompiledAddressSpaceId(FirmwareInspectionSnapshotInput input)
    {
        string?[] candidates =
        [
            input.AbMergeAddressSpaceId,
            input.StandardMergeAddressSpaceId,
            input.CtrlRamReplaceAddressSpaceId,
        ];
        string[] declared = [.. candidates.OfType<string>()];
        return declared.Length switch
        {
            0 => null,
            1 => declared[0],
            _ => throw new InvalidOperationException(
                "A firmware inspection input cannot declare multiple compiled address-space bindings."),
        };
    }

    /// <summary>
    /// Returns whether one original file name satisfies the compiled slot's extension contract.
    /// This is admission policy; picker filters remain presentation-only guidance.
    /// </summary>
    internal static bool AcceptsOriginalFileName(
        CompiledComposition composition,
        string addressSpaceId,
        string originalFileName)
    {
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        (_, CompiledInputSlotRequirement slot) = ResolveBinding(
            composition.V2Details.InputContract,
            addressSpaceId);
        string extension = Path.GetExtension(originalFileName);
        return slot.AcceptedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Inspects one immutable source using its complete compiled contract and compiler-derived
    /// address-space projection.
    /// </summary>
    public static CompiledInputArtifactInspectionResult Inspect(
        CompiledComposition composition,
        string addressSpaceId,
        ReadOnlyMemory<byte> sourceBytes)
    {
        return Inspect(composition, addressSpaceId, sourceBytes, null);
    }

    internal static CompiledInputArtifactInspectionResult Inspect(
        CompiledComposition composition, string addressSpaceId, ReadOnlyMemory<byte> sourceBytes,
        TpPairInspection? pair)
    {
        ArgumentNullException.ThrowIfNull(composition);
        V2CompiledCompositionDetails details = composition.V2Details;
        (CompiledInputSpaceBinding binding, CompiledInputSlotRequirement slot) =
            ResolveBinding(details.InputContract, addressSpaceId);
        CompiledInputArtifactInspectionResult inspection = InspectLength(composition, binding, slot, sourceBytes);
        if (!inspection.BlocksBuild && slot.ArtifactClass == CompiledInputArtifactClass.TpFirmware &&
            inspection.AcceptedSnapshotRange is { } accepted)
        {
            ReadOnlySpan<byte> prefix = sourceBytes.Span.Slice(checked((int)accepted.Start), checked((int)accepted.Length));
            FirmwareNvtEndFlagResolution endFlag = CompiledInputArtifactObservationService.DeclaredNvtEndFlag(composition);
            TpInputInspection? captured = pair?.Topology.ForInput(addressSpaceId);
            bool reuse = captured is not null && captured.PrefixLength == prefix.Length && captured.EndFlag == endFlag;
            TpInputInspection tp = reuse ? captured! : InspectTp(prefix, endFlag, addressSpaceId);
            inspection = inspection with { Tp = tp, AcceptedPair = reuse ? pair : null };
            FirmwareConfigMetadata metadata = tp.Metadata;
            CompositionIssue? countIssue = tp.Issue;
            if (countIssue is not null)
            {
                inspection = inspection with
                {
                    Severity = CompiledInputArtifactInspectionSeverity.Blocking,
                    IssueCode = countIssue.Code,
                    AdmissionIssue = countIssue,
                    DiagnosticEvidence = tp.Evidence,
                    IssueOperationId = countIssue.OperationId,
                    BlocksBuild = true,
                    NextAction = CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
                };
                inspection = PublishSummary(inspection);
            }
            else if (FirmwareConfigMetadataReader.CreateFallbackNotice(metadata, addressSpaceId) is { } notice)
            {
                long found = checked(metadata.StructureStart - FirmwareNvtEndFlag.BackupStartOffsetFromMarker);
                inspection = inspection with
                {
                    Findings = [.. inspection.Findings, new CompiledInputArtifactInspectionFinding(
                        new CompiledInputArtifactFindingIdentity(inspection.SlotId, addressSpaceId, notice.Code,
                            new ByteRange(found, FirmwareNvtEndFlag.MarkerBytes.Length), addressSpaceId),
                        CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.None, null, notice)],
                };
            }
        }
        return CompiledReferenceBankInspection.Inspect(composition, addressSpaceId, sourceBytes,
            ApplyInputLoadValidation(composition, addressSpaceId, sourceBytes, inspection));
    }

    internal static TpInputInspection InspectTp(
        ReadOnlySpan<byte> prefix, FirmwareNvtEndFlagResolution endFlag, string addressSpaceId)
    {
        CompositionIssue? issue = FirmwareConfigChipCountDiagnostics.AssessPositive(prefix, endFlag, addressSpaceId,
            out byte? count, out InputDiagnosticEvidence? evidence, out FirmwareConfigMetadata metadata);
        return new(prefix.Length, endFlag, count, metadata, evidence, issue);
    }

    internal static (long RequiredEnd, IReadOnlyList<long> Expected, long? Maximum) ResolveSourceExtent(
        CompiledComposition composition, CompiledInputSlotRequirement slot, string addressSpaceId)
    {
        AddressSpace space = composition.Plan.AddressSpaces.Single(candidate => candidate.AddressSpaceId == addressSpaceId);
        if (slot.Normalization is CompiledTruncateCtrlRamInputNormalization &&
            slot.LengthRequirement is CompiledBoundedInputLengthRequirement or CompiledExactBytesInputLengthRequirement)
        {
            return slot.ArtifactClass != CompiledInputArtifactClass.CtrlRamReplacement ||
                space.InputOversizePolicy != InputOversizePolicy.TruncateWithWarning
                ? throw new ArgumentException("CtrlRAM prefix inspection requires the compiled CtrlRAM truncation contract.", nameof(slot))
                : ((long RequiredEnd, IReadOnlyList<long> Expected, long? Maximum))(space.Length, [space.Length], null);
        }

        return slot.LengthRequirement switch
        {
            CompiledExactBytesInputLengthRequirement exact => (exact.Bytes, [exact.Bytes], exact.Bytes),
            CompiledExactResolvedMapCapacityInputLengthRequirement exact => (exact.Bytes, [exact.Bytes], exact.Bytes),
            CompiledSourceViewCoverageInputLengthRequirement view =>
                (view.RequiredEndExclusive ?? space.Length, view.ExpectedOuterLengths, view.MaximumBytes),
            _ => throw new ArgumentException(
                $"Compiled input address space '{addressSpaceId}' has no supported inspection projection.", nameof(addressSpaceId)),
        };
    }

    // Candidate layouts need only the common source view. Hash and publish the selected input once.
    internal static int? AcceptedPrefixLength(CompiledComposition composition, string addressSpaceId, int length)
    {
        (_, CompiledInputSlotRequirement slot) = ResolveBinding(composition.V2Details.InputContract, addressSpaceId);
        (long end, _, long? maximum) = ResolveSourceExtent(composition, slot, addressSpaceId);
        return AcceptedPrefixLength(end, maximum, length);
    }

    private static int? AcceptedPrefixLength(long end, long? maximum, int length)
    {
        return length < end || length > maximum ? null : checked((int)end);
    }

    private static CompiledInputArtifactInspectionResult InspectLength(
        CompiledComposition composition, CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot, ReadOnlyMemory<byte> sourceBytes)
    {
        string id = binding.AddressSpaceId;
        (long end, IReadOnlyList<long> expected, long? maximum) = ResolveSourceExtent(composition, slot, id);
        int actual = sourceBytes.Length;
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes.Span));
        CompiledSourceViewCoverageInputLengthRequirement? view = slot.LengthRequirement as CompiledSourceViewCoverageInputLengthRequirement;
        if (AcceptedPrefixLength(end, maximum, actual) is not { } length)
        {
            string code = actual < end && view is not null
                ? view.ShortInputIssueCode ?? CompositionIssueCodes.InputSourceViewIncomplete
                : CompositionIssueCodes.InputAddressSpaceLengthMismatch;
            return PublishSummary(new CompiledInputArtifactInspectionResult(
                id, slot.SlotId, actual, sha256, end, expected, null, null, null,
                CompiledInputArtifactInspectionSeverity.Blocking, code, true,
                CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
            {
                IssueOperationId = actual < end ? null : id,
                DiagnosticEvidence = CreateLengthMismatchEvidence(id, actual, end),
            });
        }

        ByteRange? tail = actual > length ? ByteRange.FromStartEndExclusive(length, actual) : null;
        string acceptedSha256 = tail is null ? sha256 : Convert.ToHexStringLower(SHA256.HashData(sourceBytes.Span[..length]));
        CompiledTruncateCtrlRamInputNormalization? truncation = slot.Normalization as CompiledTruncateCtrlRamInputNormalization;
        bool unexpected = expected.Count > 0 && !expected.Contains(actual);
        bool declaredPrefix = truncation is not null || view?.RequiredEndExclusive is not null;
        CompiledInputArtifactInspectionResult inspection = new(
            id, slot.SlotId, actual, sha256, end, expected, new ByteRange(0, end), acceptedSha256, tail,
            unexpected ? CompiledInputArtifactInspectionSeverity.Warning : CompiledInputArtifactInspectionSeverity.Valid,
            unexpected ? truncation?.WarningIssueCode ?? view!.UnexpectedOuterLengthIssueCode! : InputArtifactInspectionIssueCodes.Ready,
            false,
            !unexpected ? CompiledInputArtifactInspectionNextAction.None
                : declaredPrefix && tail is not null ? CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes
                : CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength)
        {
            IssueOperationId = id,
        };
        return PublishSummary(ApplySourceEnvelopeWarning(composition.V2Details, slot, inspection));
    }

    /// <summary>Preserves evaluated findings and publishes a missing non-Valid primary exactly once.</summary>
    internal static CompiledInputArtifactInspectionResult PublishSummary(
        CompiledInputArtifactInspectionResult inspection)
    {
        return inspection.Severity == CompiledInputArtifactInspectionSeverity.Valid ||
            inspection.Findings.Any(finding => finding.MatchesSummary(inspection))
            ? inspection
            : inspection with
            {
                Findings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>(
                    [.. inspection.Findings, CompiledInputArtifactInspectionFinding.FromSummary(inspection)]),
            };
    }

    private static CompiledInputArtifactInspectionResult ApplySourceEnvelopeWarning(
        V2CompiledCompositionDetails details,
        CompiledInputSlotRequirement slot,
        CompiledInputArtifactInspectionResult inspection)
    {
        SourceEnvelopeExtent? envelope = details.Provenance.Context is RuntimeReferenceBankReplaceV2CompilationContext
            ? null : (details.Provenance.Context as IPhysicalCompilationContext)?.SourceEnvelope;
        return envelope is null ||
            !StringComparer.Ordinal.Equals(slot.SlotId, envelope.SourceSlotId) ||
            inspection.Severity != CompiledInputArtifactInspectionSeverity.Valid ||
            envelope.ExpectedOuterLengths.Contains(inspection.ActualLength)
            ? inspection
            : inspection with
            {
                ExpectedOuterLengths = envelope.ExpectedOuterLengths,
                Severity = CompiledInputArtifactInspectionSeverity.Warning,
                IssueCode = envelope.UnexpectedLengthIssueCode,
                NextAction = CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength,
            };
    }

    private static CompiledInputArtifactInspectionResult ApplyInputLoadValidation(
        CompiledComposition composition,
        string addressSpaceId,
        ReadOnlyMemory<byte> sourceBytes,
        CompiledInputArtifactInspectionResult inspection)
    {
        (string RuleId, InputLoadValidationEvaluationResult Result)[] evaluations =
        [
            .. composition.V2Details.Provenance.ValidationRequirements
            .OfType<CompiledUniformInputRangeValidation>()
            .Where(requirement => StringComparer.Ordinal.Equals(
                requirement.AddressSpaceId,
                addressSpaceId))
            .OrderByDescending(static requirement => requirement.Severity)
            .Select(requirement => (requirement.RuleId, CompiledInputLoadValidationEvaluator.Evaluate(sourceBytes.Span, requirement)))
        ];
        if (evaluations.Length == 0)
        {
            return inspection;
        }

        inspection = inspection with
        {
            InputLoad = evaluations,
            Findings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>(
            [
                .. inspection.Findings,
                .. evaluations.SelectMany(static evaluation => evaluation.Result.RangeFindings)
                    .Select(finding =>
                    {
                        CompositionIssue issue = finding.Issue;
                        InputDiagnosticEvidence evidence = finding.DiagnosticEvidence;
                        return new CompiledInputArtifactInspectionFinding(
                            new CompiledInputArtifactFindingIdentity(inspection.SlotId, addressSpaceId,
                                issue.Code, evidence.SourceRange, issue.OperationId),
                            issue.Severity, CompiledInputArtifactInspectionNextAction.None, evidence, issue);
                    }),
            ]),
        };
        if (inspection.BlocksBuild)
        {
            return inspection;
        }

        InputLoadValidationEvaluationResult? failed = evaluations.Select(static evaluation => evaluation.Result).FirstOrDefault(static evaluation =>
            evaluation.Issue is { Severity: not CompositionIssueSeverity.Info });
        bool blocksBuild = failed?.Issue?.Severity == CompositionIssueSeverity.Error;
        return PublishSummary(failed is null || (!blocksBuild &&
                inspection.Severity != CompiledInputArtifactInspectionSeverity.Valid)
            ? inspection
            : inspection with
            {
                Severity = blocksBuild
                    ? CompiledInputArtifactInspectionSeverity.Blocking
                    : CompiledInputArtifactInspectionSeverity.Warning,
                IssueCode = failed.Issue!.Code,
                IssueOperationId = failed.Issue.OperationId,
                AdmissionIssue = blocksBuild ? failed.Issue : null,
                BlocksBuild = blocksBuild,
                NextAction = CompiledInputArtifactInspectionNextAction.None,
                DiagnosticEvidence = failed.DiagnosticEvidence,
            });
    }

    private static (CompiledInputSpaceBinding Binding, CompiledInputSlotRequirement Slot) ResolveBinding(
        CompiledInputContract inputContract,
        string addressSpaceId)
    {
        ArgumentNullException.ThrowIfNull(inputContract);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        CompiledInputSpaceBinding binding = inputContract.SpaceBindings.SingleOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.AddressSpaceId, addressSpaceId)) ??
            throw new ArgumentException(
                $"Compiled input contract does not declare address space '{addressSpaceId}'.",
                nameof(addressSpaceId));
        CompiledInputSlotRequirement slot = inputContract.Slots.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.SlotId, binding.SlotId));
        return (binding, slot);
    }

    /// <summary>Publishes the complete required source view only for a short input.</summary>
    internal static InputDiagnosticEvidence? CreateLengthMismatchEvidence(
        string addressSpaceId, long actualLength, long requiredEndExclusive)
    {
        return actualLength < requiredEndExclusive
            ? new InputDiagnosticEvidence(addressSpaceId, actualLength, requiredEndExclusive,
                new ByteRange(0, requiredEndExclusive), null)
            : null;
    }
}
