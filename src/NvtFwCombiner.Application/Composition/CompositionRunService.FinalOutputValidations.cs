using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private static List<FinalOutputValidationEvaluation> EvaluateFinalOutput(
        CompiledComposition compiledComposition,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        ReadOnlyMemory<byte> outputBytes)
    {
        List<FinalOutputValidationEvaluation> evaluations = [];
        FirmwareNvtEndFlagResolution endFlag = compiledComposition.V2Details.Provenance.Context is IPhysicalCompilationContext mapBound
            ? mapBound.NvtEndFlagResolution
            : FirmwareNvtEndFlagResolution.Unresolved;
        CompiledReferenceBank? previousBank = null;
        FirmwareConfigMetadata? backup = null;
        int markerCount = 0;
        foreach (CompiledValidationRequirement requirement in compiledComposition.V2Details.Provenance.ValidationRequirements.Where(
                     static requirement => requirement.Stage == CompiledValidationStage.FinalOutput))
        {
            CompiledBankScopedValidation? scoped = requirement as CompiledBankScopedValidation;
            CompiledReferenceBank? bank = scoped?.Bank;
            CompositionIssue? issue;
            if (bank is not null && (bank.OutputRange.EndExclusive > outputBytes.Length || !inputBytes.ContainsKey(bank.Reference.ArtifactId)))
            {
                issue = new CompositionIssue(requirement.IssueCode,
                    $"{bank.BankId} validation cannot read its complete output and captured Reference.", requirement.RuleId);
            }
            else
            {
                ReadOnlySpan<byte> image = bank is null ? outputBytes.Span
                    : outputBytes.Span.Slice(checked((int)bank.OutputRange.Start), checked((int)bank.OutputRange.Length));
                FirmwareNvtEndFlagResolution flag = bank?.LocalComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution ?? endFlag;
                // The compiler emits each bank's rules together. Share even a failed read, only within this final image.
                if (evaluations.Count == 0 || bank != previousBank)
                {
                    backup = FirmwareConfigMetadataReader.TryReadBackup(image, flag, out FirmwareConfigMetadata metadata, out markerCount)
                        ? metadata : null;
                    previousBank = bank;
                }

                issue = (scoped?.Local ?? requirement) switch
                {
                    CompiledFirmwareConfigBackupVersionValidation version => ValidateFirmwareConfigBackupVersion(backup, version),
                    CompiledFirmwareConfigBackupPlacementAuthorityValidation authority =>
                        ValidateFirmwareConfigBackupPlacementAuthority(bank is null ? inputBytes : BankValidationInputs(inputBytes, bank),
                            image, flag, backup, markerCount, authority),
                    CompiledFirmwareConfigBackupExpectedAddressValidation expected => ValidateFirmwareConfigBackupExpectedAddress(backup, expected),
                    _ => new CompositionIssue(requirement.IssueCode,
                        $"Final-output validation rule '{requirement.RuleId}' has no executable runtime evaluator.", requirement.RuleId),
                };
                if (bank is not null && issue is not null)
                {
                    issue = new CompositionIssue(issue.Code, $"{bank.BankId}: {issue.Message}", requirement.RuleId, issue.Severity);
                }
            }

            evaluations.Add(new FinalOutputValidationEvaluation(
                new ValidationRunSummary(
                    requirement.RuleId,
                    requirement.Stage,
                    issue is null ? ValidationRunStatus.Passed : ValidationRunStatus.Failed,
                    issue?.Code == FirmwareNvtEndFlag.FallbackWriteRefusalCode ? CompiledValidationSeverity.Error : requirement.Severity,
                    issue?.Code ?? requirement.IssueCode),
                issue));
        }

        return evaluations;
    }

    private static List<FinalOutputValidationEvaluation> CreateSkippedFinalOutputValidations(
        CompiledComposition compiledComposition)
    {
        return [
            .. compiledComposition.V2Details.Provenance.ValidationRequirements
                .Where(static requirement => requirement.Stage == CompiledValidationStage.FinalOutput)
                .Select(static requirement => new FinalOutputValidationEvaluation(
                    new ValidationRunSummary(
                        requirement.RuleId,
                        requirement.Stage,
                        ValidationRunStatus.Skipped,
                        requirement.Severity,
                        requirement.IssueCode),
                    Issue: null)),
        ];
    }

    private static CompositionIssue? ValidateFirmwareConfigBackupVersion(
        FirmwareConfigMetadata? backup,
        CompiledFirmwareConfigBackupVersionValidation requirement)
    {
        string severity = CompositionIssueSeverity.FromCompiled(requirement.Severity);
        return backup is not { IsFirmwareVersionBarValid: true } backupMetadata
            ? new CompositionIssue(requirement.InvalidIssueCode,
                "Final output has no valid TP FW version metadata in the canonical NVT FWConfig Backup.", requirement.RuleId, severity)
            : FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(backupMetadata, requirement.RuleId) ??
                (backupMetadata.FirmwareVersion != requirement.FirmwareVersion || backupMetadata.FirmwareSubVersion != requirement.FirmwareSubVersion
                    ? new CompositionIssue(requirement.IssueCode,
                        "Final output NVT FWConfig Backup version does not match the compiled TP FW version edit.", requirement.RuleId, severity)
                    : null);
    }

    private static CompositionIssue? ValidateFirmwareConfigBackupPlacementAuthority(
        IReadOnlyDictionary<string, byte[]> inputBytes,
        ReadOnlySpan<byte> outputBytes,
        FirmwareNvtEndFlagResolution endFlag,
        FirmwareConfigMetadata? backup,
        int markerCount,
        CompiledFirmwareConfigBackupPlacementAuthorityValidation requirement)
    {
        if (backup is not { } backupMetadata)
        {
            return new CompositionIssue(
                requirement.IssueCode,
                $"Expected exactly one NVT marker (00 4E 56 54), but found {markerCount}.",
                requirement.RuleId,
                CompositionIssueSeverity.Error);
        }

        if (FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(backupMetadata, requirement.RuleId) is { } outputRefusal)
        {
            return outputRefusal;
        }
        var backupEnvelope = new ByteRange(
            backupMetadata.StructureStart,
            requirement.BackupLength);
        if (!requirement.AuthorityRange.Contains(backupEnvelope))
        {
            return new CompositionIssue(
                requirement.IssueCode,
                $"Final output FWConfig Backup at 0x{backupMetadata.StructureStart:X} is outside compiled postbuild authority [0x{requirement.AuthorityRange.Start:X},0x{requirement.AuthorityRange.EndExclusive:X}).",
                requirement.RuleId,
                CompositionIssueSeverity.Error);
        }

        if (!inputBytes.TryGetValue(
                requirement.ReferenceAddressSpaceId,
                out byte[]? referenceBytes) ||
            requirement.AuthorityRange.EndExclusive > referenceBytes.LongLength ||
            requirement.AuthorityRange.EndExclusive > outputBytes.Length)
        {
            return new CompositionIssue(
                requirement.IssueCode,
                "Masked DiffDLM preservation audit cannot read the complete immutable Reference authority.",
                requirement.RuleId,
                CompositionIssueSeverity.Error);
        }

        if (!FirmwareConfigMetadataReader.TryReadBackup(
                referenceBytes,
                endFlag,
                out FirmwareConfigMetadata referenceBackupMetadata,
                out int referenceMarkerCount))
        {
            return new CompositionIssue(
                requirement.IssueCode,
                $"Expected exactly one NVT marker (00 4E 56 54), but found {referenceMarkerCount} in the immutable Reference.",
                requirement.RuleId,
                CompositionIssueSeverity.Error);
        }

        if (FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(referenceBackupMetadata, requirement.RuleId) is { } referenceRefusal)
        {
            return referenceRefusal;
        }
        var referenceBackupEnvelope = new ByteRange(
            referenceBackupMetadata.StructureStart,
            requirement.BackupLength);
        ByteRange[] permittedBackupMutations =
        [
            backupEnvelope,
            referenceBackupEnvelope,
        ];
        for (long offset = requirement.AuthorityRange.Start;
             offset < requirement.AuthorityRange.EndExclusive;
             offset++)
        {
            if (permittedBackupMutations.Any(range => range.Contains(offset)))
            {
                continue;
            }

            int index = checked((int)offset);
            if (referenceBytes[index] != outputBytes[index])
            {
                return new CompositionIssue(
                    requirement.InactiveMutationIssueCode,
                    $"Postbuild changed inactive masked DiffDLM byte 0x{offset:X} outside the permitted FWConfig Backup envelopes.",
                    requirement.RuleId,
                    CompositionIssueSeverity.Error);
            }
        }

        return null;
    }

    private static CompositionIssue? ValidateFirmwareConfigBackupExpectedAddress(
        FirmwareConfigMetadata? backup,
        CompiledFirmwareConfigBackupExpectedAddressValidation requirement)
    {
        return backup is not { } backupMetadata
            ? null
            : FirmwareConfigMetadataReader.CreateFallbackWriteRefusal(backupMetadata, requirement.RuleId) ??
                (backupMetadata.StructureStart == requirement.ExpectedStart ? null : new CompositionIssue(
                    requirement.IssueCode,
                    $"Postbuild placed FWConfig Backup at 0x{backupMetadata.StructureStart:X}; IC Count predicts 0x{requirement.ExpectedStart:X}. The actual address remains inside compiled authority.",
                    requirement.RuleId, CompositionIssueSeverity.Warning));
    }

    private sealed record FinalOutputValidationEvaluation(
        ValidationRunSummary Summary,
        CompositionIssue? Issue)
    {
        internal bool BlocksPublication =>
            Summary.Status == ValidationRunStatus.Failed &&
            Summary.Severity == CompiledValidationSeverity.Error;
    }
}
