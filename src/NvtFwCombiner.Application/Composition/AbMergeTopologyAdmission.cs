using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Observed Backup counts and existing topology diagnostics, without retained input bytes.</summary>
internal sealed class AbMergeTopologyAdmissionResult(
    TpInputInspection? tpA, TpInputInspection? tpB, IEnumerable<CompositionIssue> issues,
    IEnumerable<CompiledInputArtifactInspectionFinding>? findings = null)
{
    internal byte? TpAChipCount => tpA?.ChipCount;
    internal byte? TpBChipCount => tpB?.ChipCount;

    internal TpInputInspection? ForInput(string addressSpaceId)
    {
        return addressSpaceId switch
        {
            CompositionAddressSpaceIds.TpAInput => tpA,
            CompositionAddressSpaceIds.TpBInput => tpB,
            _ => null,
        };
    }

    internal IReadOnlyList<CompositionIssue> Issues { get; } = Array.AsReadOnly(issues.ToArray());
    internal IReadOnlyList<CompiledInputArtifactInspectionFinding> Findings { get; } = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>([.. findings ?? []]);
    internal bool Succeeded => Issues.Count == 0;
}

/// <summary>One owner for AB pair count equality and optional single/cascade selector admission.</summary>
internal static class AbMergeTopologyAdmission
{
    internal static AbMergeTopologyAdmissionResult Assess(
        ReadOnlySpan<byte> tpA, ReadOnlySpan<byte> tpB, TopologySelection? selected, FirmwareNvtEndFlagResolution declaredEndFlag)
    {
        return AssessAcceptedPair(
            CompiledInputArtifactInspectionService.InspectTp(tpA, declaredEndFlag, CompositionAddressSpaceIds.TpAInput),
            CompiledInputArtifactInspectionService.InspectTp(tpB, declaredEndFlag, CompositionAddressSpaceIds.TpBInput),
            selected);
    }

    internal static AbMergeTopologyAdmissionResult AssessAcceptedPair(
        TpInputInspection tpA, TpInputInspection tpB, TopologySelection? selected)
    {
        List<CompositionIssue> issues = [];
        byte? countA = tpA.ChipCount;
        byte? countB = tpB.ChipCount;
        CompositionIssue? issueA = tpA.Issue;
        CompositionIssue? issueB = tpB.Issue;
        if (issueA is not null) { issues.Add(issueA); }
        if (issueB is not null) { issues.Add(issueB); }
        if (issues.Count != 0) { return WithFindings(); }

        bool tpASingle = countA!.Value == 1;
        if (countA!.Value != countB!.Value)
        {
            issues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.AbTpTopologyMismatch,
                $"TPA declares {countA!.Value} IC but TPB declares {countB!.Value} IC; AB Merge requires identical TP IC Counts.",
                CompositionAddressSpaceIds.TpBInput));
        }
        else if (selected is not null && selected.ChipCount == 1 != tpASingle)
        {
            issues.Add(new CompositionIssue(
                CompositionPlanningIssueCodes.AbTpTopologySelectionMismatch,
                $"The selected topology '{selected.Label}' does not match TPA/TPB FWConfig Backup topology {FormatTopology(countA!.Value)}.",
                "ab-topology"));
        }

        return WithFindings();

        AbMergeTopologyAdmissionResult WithFindings()
        {
            List<CompiledInputArtifactInspectionFinding> findings = [];
            foreach (CompositionIssue issue in issues)
            {
                if (issue.OperationId != CompositionAddressSpaceIds.TpBInput || issue.Code == CompositionPlanningIssueCodes.AbTpTopologyMismatch)
                {
                    AddFinding(issue, CompositionAddressSpaceIds.TpAInput, tpA.Evidence);
                }
                if (issue.OperationId != CompositionAddressSpaceIds.TpAInput)
                {
                    AddFinding(issue, CompositionAddressSpaceIds.TpBInput, tpB.Evidence);
                }
            }
            return new(tpA, tpB, issues, findings);

            void AddFinding(CompositionIssue issue, string space, InputDiagnosticEvidence? evidence)
            {
                findings.Add(CompiledInputArtifactInspectionFinding.FromIssue(issue, space, space, evidence));
            }
        }
    }

    internal static AbMergeTopologyAdmissionResult? AssessAcceptedPair(
        CompiledComposition composition, ReadOnlyMemory<byte> tpA, ReadOnlyMemory<byte> tpB, TopologySelection? selected)
    {
        return CompiledInputArtifactInspectionService.AcceptedPrefixLength(composition, CompositionAddressSpaceIds.TpAInput, tpA.Length) is { } a &&
            CompiledInputArtifactInspectionService.AcceptedPrefixLength(composition, CompositionAddressSpaceIds.TpBInput, tpB.Length) is { } b
            ? Assess(tpA.Span[..a], tpB.Span[..b], selected, CompiledInputArtifactObservationService.DeclaredNvtEndFlag(composition))
            : null;
    }

    internal static AbMergeTopologyAdmissionResult AssessCommonAcceptedPair(
        IReadOnlyList<CompiledComposition> candidates, ReadOnlyMemory<byte> tpA, ReadOnlyMemory<byte> tpB,
        TopologySelection? selected)
    {
        int? acceptedA = null;
        int? acceptedB = null;
        if (candidates.Count == 0) { return InvalidGeometry(); }
        // F-1: candidates that disagree resolve to Unresolved, so the counts are unreadable (existing issue codes).
        FirmwareNvtEndFlagResolution commonEndFlag = FirmwareNvtEndFlagResolution.Common(
            candidates.Select(CompiledInputArtifactObservationService.DeclaredNvtEndFlag));
        foreach (CompiledComposition candidate in candidates)
        {
            if (!candidate.IsV2AbMergeRuntimeRoute ||
                !candidate.V2Details.InputContract.SpaceBindings.Any(static binding => binding.AddressSpaceId == CompositionAddressSpaceIds.TpAInput) ||
                !candidate.V2Details.InputContract.SpaceBindings.Any(static binding => binding.AddressSpaceId == CompositionAddressSpaceIds.TpBInput))
            {
                return InvalidGeometry();
            }
            int? a = CompiledInputArtifactInspectionService.AcceptedPrefixLength(candidate, CompositionAddressSpaceIds.TpAInput, tpA.Length);
            int? b = CompiledInputArtifactInspectionService.AcceptedPrefixLength(candidate, CompositionAddressSpaceIds.TpBInput, tpB.Length);
            if (a is null || b is null || (acceptedA is not null && acceptedA != a) || (acceptedB is not null && acceptedB != b))
            {
                return InvalidGeometry();
            }
            acceptedA = a;
            acceptedB = b;
        }
        return Assess(tpA.Span[..acceptedA!.Value], tpB.Span[..acceptedB!.Value], selected, commonEndFlag);
    }

    private static AbMergeTopologyAdmissionResult InvalidGeometry()
    {
        return new(null, null, [new CompositionIssue(CompositionPlanningIssueCodes.AbTpSourceGeometryInvalid,
            "TP inputs must satisfy one common accepted source range across all current AB format candidates.")]);
    }

    private static string FormatTopology(byte chipCount)
    {
        return chipCount == 1 ? "1 IC" : $"Cascade ({chipCount} IC)";
    }
}
