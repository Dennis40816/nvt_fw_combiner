using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Version decoded by the existing local Reference reader, bound to one selected bank.</summary>
public sealed record CompiledReferenceBankObservation(
    string BankId, FirmwareArtifactIdentity Reference, CompiledInputVersionObservation Version, NvtFwCombiner.Application.FlashMaps.FirmwareConfigMetadata? Backup = null);

internal static class CompiledReferenceBankInspection
{
    internal static CompiledInputArtifactInspectionResult Inspect(CompiledComposition composition,
        string addressSpaceId, ReadOnlyMemory<byte> bytes, CompiledInputArtifactInspectionResult inspection)
    {
        if (inspection.BlocksBuild || composition.V2Details.Provenance.Context is not IPhysicalCompilationContext { BankReference: { } context })
        {
            return inspection;
        }
        Dictionary<string, byte[]>? slices = null;
        if (addressSpaceId == context.Reference.ArtifactId)
        {
            slices = new(StringComparer.Ordinal) { [addressSpaceId] = bytes.ToArray() };
            var issues = new List<CompositionIssue>();
            VerifiedBankReferenceInputs.Add(composition, slices, issues);
            if (issues.Count != 0)
            {
                return CompiledInputArtifactInspectionService.PublishSummary(inspection with
                {
                    BlocksBuild = true,
                    Severity = CompiledInputArtifactInspectionSeverity.Blocking,
                    IssueCode = issues[0].Code,
                    AdmissionIssue = issues[0],
                    IssueOperationId = issues[0].OperationId,
                    NextAction = CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
                });
            }
        }
        List<CompiledReferenceBankObservation> observations = [];
        List<(string RuleId, InputLoadValidationEvaluationResult Result)> evaluations = [.. inspection.InputLoad];
        foreach (CompiledReferenceBank bank in context.Banks)
        {
            string localId = slices is null ? addressSpaceId : bank.LocalComposition.Plan.OutputInitialization.ReferenceSpaceId!;
            CompiledInputArtifactInspectionResult local = CompiledInputArtifactInspectionService.Inspect(
                bank.LocalComposition, localId, slices is null ? bytes : slices[bank.Reference.ArtifactId]);
            if (slices is not null && !local.BlocksBuild)
            {
                CompiledInputArtifactObservationResult observed = CompiledInputArtifactObservationService.Observe(
                    bank.LocalComposition, localId, slices[bank.Reference.ArtifactId], local);
                if (observed.Versions.SingleOrDefault() is { } version)
                {
                    observations.Add(new(bank.BankId, bank.Reference, version, observed.Backup));
                }
            }

            foreach ((string ruleId, InputLoadValidationEvaluationResult result) in local.InputLoad)
            {
                evaluations.Add((VerifiedBankReferenceInputs.ProjectOperationId(bank, ruleId), result));
            }

            inspection = local.Severity > inspection.Severity || local.BlocksBuild
                ? ProjectFinding(bank, local, inspection, context.Reference.LengthBytes)
                : ProjectFindings(bank, local, inspection, context.Reference.LengthBytes);
            if (inspection.BlocksBuild)
            {
                break;
            }
        }
        return inspection with { ReferenceBanks = observations, InputLoad = evaluations };
    }

    internal static CompiledInputArtifactInspectionResult ProjectFinding(CompiledReferenceBank bank,
        CompiledInputArtifactInspectionResult local, CompiledInputArtifactInspectionResult inspection, long referenceLength)
    {
        CompiledInputArtifactInspectionResult projected = inspection with
        {
            Severity = local.Severity,
            BlocksBuild = local.BlocksBuild,
            IssueCode = local.IssueCode,
            IssueOperationId = VerifiedBankReferenceInputs.ProjectOperationId(bank, local.IssueOperationId),
            NextAction = local.NextAction,
            DiagnosticEvidence = VerifiedBankReferenceInputs.ProjectDiagnostic(bank, local.DiagnosticEvidence, referenceLength),
            AdmissionIssue = VerifiedBankReferenceInputs.ProjectIssue(bank, local.AdmissionIssue),
        };
        return CompiledInputArtifactInspectionService.PublishSummary(
            ProjectFindings(bank, local, projected, referenceLength));
    }

    private static CompiledInputArtifactInspectionResult ProjectFindings(CompiledReferenceBank bank,
        CompiledInputArtifactInspectionResult local, CompiledInputArtifactInspectionResult inspection, long referenceLength)
    {
        return inspection with
        {
            Findings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>(
            [
                .. inspection.Findings,
                .. local.Findings.Select(finding =>
                {
                    InputDiagnosticEvidence? evidence = VerifiedBankReferenceInputs.ProjectDiagnostic(
                        bank, finding.DiagnosticEvidence, referenceLength);
                    return finding with
                    {
                        Identity = finding.Identity with
                        {
                            SlotId = inspection.SlotId,
                            SourceRange = evidence?.SourceRange ?? VerifiedBankReferenceInputs.ProjectSourceRange(
                                bank, finding.Identity.AddressSpaceId, finding.Identity.SourceRange),
                            SubjectId = VerifiedBankReferenceInputs.ProjectOperationId(bank,
                                finding.MatchesSummary(local) ? local.IssueOperationId : finding.Identity.SubjectId),
                        },
                        DiagnosticEvidence = evidence,
                        Issue = VerifiedBankReferenceInputs.ProjectIssue(bank, finding.Issue),
                    };
                }),
            ]),
        };
    }
}
