// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>The diagnostics one screen lists: an exact <see cref="CompositionIssueSnapshot"/>, or <see cref="PreCompilationDiagnostics"/>.</summary>
public abstract class DiagnosticPublication
{
    private protected DiagnosticPublication() { }
}

/// <summary>One read input and the authoring issues its slot adopted.</summary>
public sealed record DiagnosticInput(string SlotId, string FileName, FirmwareInspectionSnapshot? Inspection,
    IReadOnlyList<CompositionIssue> AuthoringIssues);

/// <summary>One producer finding and the input that published it.</summary>
public sealed record PreCompilationFinding(DiagnosticInput Input, CompiledInputArtifactInspectionFinding Finding);

/// <summary>One distinct refusal with the findings that carry it.</summary>
/// <param name="Issue">The first published issue of this refusal.</param>
/// <param name="Findings">Findings of exactly this issue, in input order.</param>
/// <param name="AffectedSlotIds">The inputs this refusal blocks, or null when only its own operation names one.</param>
/// <param name="IsInputRefusal">True when the inspection refused the input before any compilation was refused.</param>
public sealed record PreCompilationRefusal(CompositionIssue Issue, IReadOnlyList<PreCompilationFinding> Findings,
    IReadOnlyList<string>? AffectedSlotIds, bool IsInputRefusal)
{
    /// <summary>Refusals with equal keys are one refusal, across copied batch issues and later publications.</summary>
    public (string Code, string? OperationId, string Severity, string Message) Key => KeyOf(Issue);

    internal static (string Code, string? OperationId, string Severity, string Message) KeyOf(CompositionIssue issue)
    {
        return (issue.Code, issue.OperationId, issue.Severity, issue.Message);
    }
}

/// <summary>
/// Diagnostics published before an exact compilation exists. The publication has no snapshot or compiled identity of its
/// own, and the status inside an input's inspection must not be used as one.
/// </summary>
public sealed class PreCompilationDiagnostics : DiagnosticPublication
{
    private PreCompilationDiagnostics(IReadOnlyList<DiagnosticInput> inputs, IEnumerable<CompositionIssue> refusals,
        IEnumerable<string> errorSlotIds, Func<CompositionIssue, IEnumerable<string>>? affected = null, bool inputRefusals = false)
    {
        PreCompilationFinding[] findings = [.. inputs.SelectMany(static input =>
            (input.Inspection?.AuthoringCompilationFindings ?? []).Select(finding => new PreCompilationFinding(input, finding)))];
        CompositionIssue[] distinct = [.. refusals.DistinctBy(PreCompilationRefusal.KeyOf)];
        Inputs = inputs;
        ErrorSlotIds = [.. errorSlotIds];
        Refusals = [.. distinct.Where(static issue => IsListed(issue.Severity)).Select(issue => new PreCompilationRefusal(issue,
            [.. findings.Where(item => ReferenceEquals(item.Finding.Issue, issue))],
            affected is null ? null : [.. affected(issue)], inputRefusals))];
        Findings = [.. findings.Where(item => IsListed(item.Finding.Severity) && !distinct.Contains(item.Finding.Issue))];
    }

    /// <summary>Every read input, in card order.</summary>
    public IReadOnlyList<DiagnosticInput> Inputs { get; }
    /// <summary>Distinct error and warning refusals, listed before the findings.</summary>
    public IReadOnlyList<PreCompilationRefusal> Refusals { get; }
    /// <summary>Error and warning findings that no refusal already carries.</summary>
    public IReadOnlyList<PreCompilationFinding> Findings { get; }
    /// <summary>Inputs with a published error, so their cards need not repeat it.</summary>
    public IReadOnlyList<string> ErrorSlotIds { get; }

    /// <summary>Publishes a refused compilation; a refusal affects the inputs that adopted it or whose readiness reports its code.</summary>
    public static PreCompilationDiagnostics FromRefusedCompilation(
        IReadOnlyList<DiagnosticInput> inputs, IReadOnlyList<AuthoringInputSlotStatus> slotStatuses)
    {
        CompositionIssue[] refusals = [.. inputs.SelectMany(static input => input.Inspection?.AuthoringCompilationIssues ?? [])];
        return new(inputs, refusals, refusals.Where(static issue => issue.Severity == CompositionIssueSeverity.Error)
            .SelectMany(Affected).Distinct(), Affected);

        IEnumerable<string> Affected(CompositionIssue issue)
        {
            return inputs.Where(input => input.AuthoringIssues.Contains(issue) || slotStatuses.Any(status =>
                status.SlotId == input.SlotId && status.SelectionReadiness.IssueCode == issue.Code)).Select(static input => input.SlotId);
        }
    }

    /// <summary>Publishes inspected inputs that have no session yet; an issue that a finding carries is listed as that finding.</summary>
    public static PreCompilationDiagnostics FromInputs(IReadOnlyList<DiagnosticInput> inputs)
    {
        return new(inputs, inputs.SelectMany(static input => input.Inspection?.AuthoringCompilationIssues ?? [])
            .Where(issue => !inputs.Any(input => input.Inspection?.AuthoringCompilationFindings.Any(finding =>
                ReferenceEquals(finding.Issue, issue)) == true)),
            inputs.Where(static input => input.Inspection is { } inspection &&
                (inspection.AuthoringCompilationFindings.Any(static finding => finding.Severity == CompositionIssueSeverity.Error) ||
                inspection.AuthoringCompilationIssues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error)))
                .Select(static input => input.SlotId), inputRefusals: true);
    }

    /// <summary>Publishes refusals of a draft that has no inspected input.</summary>
    public static PreCompilationDiagnostics FromRefusals(IEnumerable<CompositionIssue> refusals)
    {
        return new([], refusals, []);
    }

    private static bool IsListed(string severity)
    {
        return severity is CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning;
    }
}
