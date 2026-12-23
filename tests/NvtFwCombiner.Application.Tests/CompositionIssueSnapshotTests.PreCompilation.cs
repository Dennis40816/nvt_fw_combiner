// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>A refused batch lists each refusal once, with its own findings and every input it blocks.</summary>
    [Fact]
    public void RefusedCompilationOwnsDuplicatesFindingsAndAffectedInputs()
    {
        CompositionIssue adopted = new("pair.refused", "Refused.");
        CompositionIssue reported = new("readiness.refused", "Refused.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue other = new("other.finding", "Advisory.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue[] batch = [adopted, new(adopted.Code, adopted.Message), reported, new("info", "Info.", severity: CompositionIssueSeverity.Info)];
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.Inspect(CreateCapability(ExperienceIds.StandardMerge),
            new AuthoringRevision(7), new InputSelectionMemberReadiness(SourceSlot, true, ResolvedChildReadiness.Ready, true, null, null, reported.Code),
            SourceSpace, null);
        DiagnosticInput first = PreCompilationInput("a", batch, [adopted, other], [adopted]);
        DiagnosticInput second = PreCompilationInput(SourceSlot, batch, [adopted], []);

        PreCompilationDiagnostics diagnostics = PreCompilationDiagnostics.FromRefusedCompilation([first, second], [status]);

        Assert.Equal([adopted, reported], diagnostics.Refusals.Select(static refusal => refusal.Issue));
        Assert.Equal([first, second], diagnostics.Refusals[0].Findings.Select(static item => item.Input));
        Assert.Equal(["a"], diagnostics.Refusals[0].AffectedSlotIds);
        Assert.Empty(diagnostics.Refusals[1].Findings);
        Assert.Equal([SourceSlot], diagnostics.Refusals[1].AffectedSlotIds);
        Assert.All(diagnostics.Refusals, static refusal => Assert.False(refusal.IsInputRefusal));
        Assert.Same(other, Assert.Single(diagnostics.Findings).Finding.Issue);
        Assert.Equal(["a"], diagnostics.ErrorSlotIds);
    }

    /// <summary>Before a session exists, a finding owns its issue and only an unowned issue is a refusal.</summary>
    [Fact]
    public void InspectedInputsListAnOwnedIssueOnlyAsItsFinding()
    {
        CompositionIssue owned = new("owned", "Refused.");
        CompositionIssue unowned = new("unowned", "Refused.");
        DiagnosticInput input = PreCompilationInput("a", [owned, unowned], [owned], []);
        DiagnosticInput valid = PreCompilationInput("b", [], [], []);

        PreCompilationDiagnostics diagnostics = PreCompilationDiagnostics.FromInputs([input, valid]);

        PreCompilationRefusal refusal = Assert.Single(diagnostics.Refusals);
        Assert.Same(unowned, refusal.Issue);
        Assert.True(refusal.IsInputRefusal);
        Assert.Null(refusal.AffectedSlotIds);
        Assert.Same(owned, Assert.Single(diagnostics.Findings).Finding.Issue);
        Assert.Equal(["a"], diagnostics.ErrorSlotIds);
    }

    private static DiagnosticInput PreCompilationInput(string slotId, IReadOnlyList<CompositionIssue> issues,
        CompositionIssue[] findings, IReadOnlyList<CompositionIssue> adopted)
    {
        return new(slotId, slotId + ".bin", new FirmwareInspectionSnapshot(null, null, null, null, null, null)
        {
            AuthoringCompilationIssues = issues,
            AuthoringCompilationFindings = [.. findings.Select(issue => CompiledInputArtifactInspectionFinding.FromIssue(issue, slotId, slotId))],
        }, adopted);
    }
}
