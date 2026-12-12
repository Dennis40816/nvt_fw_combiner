using System.Security.Cryptography;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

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
/// Fixed-workflow Build revalidates this accepted immutable snapshot through its exact compiled binding.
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

    /// <summary>Number of immutable source bytes excluded from the execution snapshot.</summary>
    public long IgnoredTrailingBytes => IgnoredTrailingRange?.Length ?? 0;
}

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
        return Math.Min(MaximumContentReadBytes, declaredMaximum);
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
        ArgumentNullException.ThrowIfNull(composition);
        V2CompiledCompositionDetails details = composition.V2Details;
        (CompiledInputSpaceBinding binding, CompiledInputSlotRequirement slot) =
            ResolveBinding(details.InputContract, addressSpaceId);
        AddressSpace addressSpace = composition.Plan.AddressSpaces.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.AddressSpaceId, binding.AddressSpaceId));
        CompiledInputArtifactInspectionResult inspection =
            slot.Normalization is CompiledTruncateCtrlRamInputNormalization truncation &&
            slot.LengthRequirement is
                CompiledBoundedInputLengthRequirement or
                CompiledExactBytesInputLengthRequirement
            ? InspectTruncatedCtrlRam(
                binding,
                slot,
                truncation,
                addressSpace,
                sourceBytes)
            : slot.LengthRequirement switch
            {
                CompiledSourceViewCoverageInputLengthRequirement { RequiredEndExclusive: not null } sourceView =>
                    InspectDeclaredPrefix(binding, slot, sourceView, sourceBytes),
                CompiledSourceViewCoverageInputLengthRequirement sourceView =>
                    InspectSourceView(binding, slot, sourceView, addressSpace, sourceBytes),
                CompiledExactBytesInputLengthRequirement exact =>
                    InspectExact(binding, slot, exact.Bytes, sourceBytes),
                CompiledExactResolvedMapCapacityInputLengthRequirement exact =>
                    InspectExact(binding, slot, exact.Bytes, sourceBytes),
                _ => throw new ArgumentException(
                    $"Compiled input address space '{addressSpaceId}' has no supported inspection projection.",
                    nameof(addressSpaceId)),
            };
        inspection = ApplySourceEnvelopeWarning(details, slot, inspection) with
        {
            IssueOperationId = inspection.ActualLength < inspection.RequiredEndExclusive ? null : addressSpaceId,
        };
        inspection = PublishSummary(inspection);
        if (!inspection.BlocksBuild && slot.ArtifactClass == CompiledInputArtifactClass.TpFirmware &&
            inspection.AcceptedSnapshotRange is { } accepted)
        {
            CompositionIssue? countIssue = FirmwareConfigChipCountDiagnostics.AssessPositive(
                sourceBytes.Span.Slice(checked((int)accepted.Start), checked((int)accepted.Length)),
                CompiledInputArtifactObservationService.DeclaredNvtEndFlag(composition), addressSpaceId, out _,
                out InputDiagnosticEvidence? countEvidence, out FirmwareConfigMetadata metadata);
            if (countIssue is not null)
            {
                inspection = inspection with
                {
                    Severity = CompiledInputArtifactInspectionSeverity.Blocking,
                    IssueCode = countIssue.Code,
                    AdmissionIssue = countIssue,
                    DiagnosticEvidence = countEvidence,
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

    private static CompiledInputArtifactInspectionResult InspectDeclaredPrefix(
        CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot,
        CompiledSourceViewCoverageInputLengthRequirement requirement,
        ReadOnlyMemory<byte> sourceBytes)
    {
        return InspectDeclaredPrefix(
            binding,
            slot,
            requirement.RequiredEndExclusive!.Value,
            requirement.ExpectedOuterLengths,
            requirement.ShortInputIssueCode!,
            requirement.UnexpectedOuterLengthIssueCode!,
            sourceBytes);
    }

    private static CompiledInputArtifactInspectionResult InspectTruncatedCtrlRam(
        CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot,
        CompiledTruncateCtrlRamInputNormalization truncation,
        AddressSpace addressSpace,
        ReadOnlyMemory<byte> sourceBytes)
    {
        return slot.ArtifactClass != CompiledInputArtifactClass.CtrlRamReplacement ||
            addressSpace.InputOversizePolicy != InputOversizePolicy.TruncateWithWarning
                ? throw new ArgumentException(
                    "CtrlRAM prefix inspection requires the compiled CtrlRAM truncation contract.",
                    nameof(addressSpace))
                : InspectDeclaredPrefix(
                    binding,
                    slot,
                    addressSpace.Length,
                    [addressSpace.Length],
                    CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                    truncation.WarningIssueCode,
                    sourceBytes);
    }

    private static CompiledInputArtifactInspectionResult InspectDeclaredPrefix(
        CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot,
        long requiredEndExclusive,
        IEnumerable<long> expectedOuterLengths,
        string shortInputIssueCode,
        string unexpectedOuterLengthIssueCode,
        ReadOnlyMemory<byte> sourceBytes)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(requiredEndExclusive, int.MaxValue);
        byte[] actualSnapshot = sourceBytes.ToArray();
        string actualSha256 = Convert.ToHexStringLower(SHA256.HashData(actualSnapshot));
        IReadOnlyList<long> expectedOuterLengthSnapshot =
            Array.AsReadOnly([.. expectedOuterLengths]);
        if (actualSnapshot.LongLength < requiredEndExclusive)
        {
            return new CompiledInputArtifactInspectionResult(
                binding.AddressSpaceId,
                slot.SlotId,
                actualSnapshot.LongLength,
                actualSha256,
                requiredEndExclusive,
                expectedOuterLengthSnapshot,
                AcceptedSnapshotRange: null,
                AcceptedSnapshotSha256: null,
                IgnoredTrailingRange: null,
                CompiledInputArtifactInspectionSeverity.Blocking,
                shortInputIssueCode,
                BlocksBuild: true,
                CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
            {
                DiagnosticEvidence = CreateLengthMismatchEvidence(
                    binding.AddressSpaceId, actualSnapshot.LongLength, requiredEndExclusive),
            };
        }

        int acceptedLength = checked((int)requiredEndExclusive);
        var acceptedRange = new ByteRange(0, requiredEndExclusive);
        string acceptedSha256 = Convert.ToHexStringLower(SHA256.HashData(
            actualSnapshot.AsSpan(0, acceptedLength)));
        ByteRange? ignoredTrailingRange = actualSnapshot.LongLength > requiredEndExclusive
            ? ByteRange.FromStartEndExclusive(requiredEndExclusive, actualSnapshot.LongLength)
            : null;
        bool expectedOuterLength = expectedOuterLengthSnapshot.Contains(actualSnapshot.LongLength);
        return new CompiledInputArtifactInspectionResult(
            binding.AddressSpaceId,
            slot.SlotId,
            actualSnapshot.LongLength,
            actualSha256,
            requiredEndExclusive,
            expectedOuterLengthSnapshot,
            acceptedRange,
            acceptedSha256,
            ignoredTrailingRange,
            expectedOuterLength
                ? CompiledInputArtifactInspectionSeverity.Valid
                : CompiledInputArtifactInspectionSeverity.Warning,
            expectedOuterLength
                ? InputArtifactInspectionIssueCodes.Ready
                : unexpectedOuterLengthIssueCode,
            BlocksBuild: false,
            expectedOuterLength
                ? CompiledInputArtifactInspectionNextAction.None
                : ignoredTrailingRange.HasValue
                    ? CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes
                    : CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength);
    }

    private static CompiledInputArtifactInspectionResult ApplyInputLoadValidation(
        CompiledComposition composition,
        string addressSpaceId,
        ReadOnlyMemory<byte> sourceBytes,
        CompiledInputArtifactInspectionResult inspection)
    {
        InputLoadValidationEvaluationResult[] evaluations = [.. composition.V2Details.Provenance.ValidationRequirements
            .OfType<CompiledUniformInputRangeValidation>()
            .Where(requirement => StringComparer.Ordinal.Equals(
                requirement.AddressSpaceId,
                addressSpaceId))
            .OrderByDescending(static requirement => requirement.Severity)
            .Select(requirement => CompiledInputLoadValidationEvaluator.Evaluate(sourceBytes.Span, requirement))
        ];
        inspection = inspection with
        {
            Findings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>(
            [
                .. inspection.Findings,
                .. evaluations.SelectMany(static evaluation => evaluation.RangeFindings)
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

        InputLoadValidationEvaluationResult? failed = evaluations.FirstOrDefault(static evaluation =>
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

    private static CompiledInputArtifactInspectionResult InspectExact(
        CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot,
        long expectedLength,
        ReadOnlyMemory<byte> sourceBytes)
    {
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes.Span));
        bool matches = sourceBytes.Length == expectedLength;
        return new CompiledInputArtifactInspectionResult(
            binding.AddressSpaceId,
            slot.SlotId,
            sourceBytes.Length,
            sha256,
            expectedLength,
            [expectedLength],
            matches ? new ByteRange(0, expectedLength) : null,
            matches ? sha256 : null,
            IgnoredTrailingRange: null,
            matches
                ? CompiledInputArtifactInspectionSeverity.Valid
                : CompiledInputArtifactInspectionSeverity.Blocking,
            matches
                ? InputArtifactInspectionIssueCodes.Ready
                : CompositionIssueCodes.InputAddressSpaceLengthMismatch,
            BlocksBuild: !matches,
            matches
                ? CompiledInputArtifactInspectionNextAction.None
                : CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
        {
            DiagnosticEvidence = CreateLengthMismatchEvidence(
                binding.AddressSpaceId, sourceBytes.Length, expectedLength),
        };
    }

    private static CompiledInputArtifactInspectionResult InspectSourceView(
        CompiledInputSpaceBinding binding,
        CompiledInputSlotRequirement slot,
        CompiledSourceViewCoverageInputLengthRequirement requirement,
        AddressSpace addressSpace,
        ReadOnlyMemory<byte> sourceBytes)
    {
        string actualSha256 = Convert.ToHexStringLower(SHA256.HashData(sourceBytes.Span));
        long requiredEndExclusive = addressSpace.Length;
        bool tooLong = requirement.MaximumBytes is { } maximumBytes && sourceBytes.Length > maximumBytes;
        if (sourceBytes.Length < requiredEndExclusive || tooLong)
        {
            return new CompiledInputArtifactInspectionResult(
                binding.AddressSpaceId,
                slot.SlotId,
                sourceBytes.Length,
                actualSha256,
                requiredEndExclusive,
                requirement.ExpectedOuterLengths,
                AcceptedSnapshotRange: null,
                AcceptedSnapshotSha256: null,
                IgnoredTrailingRange: null,
                CompiledInputArtifactInspectionSeverity.Blocking,
                tooLong
                    ? CompositionIssueCodes.InputAddressSpaceLengthMismatch
                    : CompositionIssueCodes.InputSourceViewIncomplete,
                BlocksBuild: true,
                CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
            {
                DiagnosticEvidence = tooLong
                    ? null
                    : CreateLengthMismatchEvidence(
                        binding.AddressSpaceId, sourceBytes.Length, requiredEndExclusive),
            };
        }

        var acceptedRange = new ByteRange(0, requiredEndExclusive);
        string acceptedSha256 = Convert.ToHexStringLower(SHA256.HashData(
            sourceBytes.Span[..checked((int)requiredEndExclusive)]));
        ByteRange? ignoredTrailingRange = sourceBytes.Length > requiredEndExclusive
            ? new ByteRange(requiredEndExclusive, sourceBytes.Length - requiredEndExclusive)
            : null;
        bool unexpectedOuterLength = requirement.ExpectedOuterLengths.Count > 0 &&
            !requirement.ExpectedOuterLengths.Contains(sourceBytes.Length);
        return new CompiledInputArtifactInspectionResult(
            binding.AddressSpaceId,
            slot.SlotId,
            sourceBytes.Length,
            actualSha256,
            requiredEndExclusive,
            requirement.ExpectedOuterLengths,
            acceptedRange,
            acceptedSha256,
            ignoredTrailingRange,
            unexpectedOuterLength
                ? CompiledInputArtifactInspectionSeverity.Warning
                : CompiledInputArtifactInspectionSeverity.Valid,
            unexpectedOuterLength
                ? requirement.UnexpectedOuterLengthIssueCode!
                : InputArtifactInspectionIssueCodes.Ready,
            BlocksBuild: false,
            unexpectedOuterLength
                ? CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength
                : CompiledInputArtifactInspectionNextAction.None);
    }

}
