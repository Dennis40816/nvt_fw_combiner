// Imported reports record all three coordinates independently, including the exclusive end.
global using ReportRange = (long Start, long EndExclusive, long Length);
using NvtFwCombiner.Domain.Composition;
using ScriptDisposition = NvtFwCombiner.Application.UserScripts.UserScriptSequenceDisposition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>
/// Language-neutral facts of one run report. An in-process typed result and persisted JSON are both read into this
/// shape, and one projection presents it.
/// </summary>
internal sealed record ReportReadModel(
    string ProfileId,
    string IcId,
    string ModeId,
    string ExperienceId,
    CompositionKind? Kind,
    string RunId,
    DateTimeOffset? StartedAt,
    ReportOutputRead? Output,
    IReadOnlyList<ReportInputRead> Inputs,
    IReadOnlyList<ReportOperationRead> Operations,
    IReadOnlyList<ReportMutationRead> Mutations,
    ReportDifferencesRead Differences,
    IReadOnlyList<ReportIssueRead> Issues,
    CapabilityRunSummary? Capability,
    IReadOnlyList<(ScriptDisposition? Disposition, string? Name, long? Before, long? After)> Scripts,
    bool IsOutcomeUnknown = false,
    (string Kind, string StartedAtUtc)? RecordedIdentity = null)
{
    internal bool IsReplace => Kind is { } kind
        ? kind == CompositionKind.Replace
        : string.Equals(RecordedIdentity?.Kind, nameof(CompositionKind.Replace), StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a typed report without traversing its durable JSON representation.</summary>
    internal static ReportReadModel FromReport(
        CompositionRunReport report,
        CancellationToken cancellationToken)
    {
        OutputArtifactSummary output = report.Output;
        var diagnostics = (report.InputDiagnostics ?? []).ToDictionary(entry => entry.IssueIndex, entry => entry.Evidence);
        SourceEnvelopeRunSummary? envelope = report.SourceEnvelope;
        return new(
            report.ProfileId,
            report.IcId,
            report.ModeId,
            report.ExperienceId,
            report.CompositionKind,
            report.RunId,
            report.StartedAtUtc,
            new(output.FileName, output.Size, output.Committed, output.Sha256),
            Map(report.Inputs, input => new ReportInputRead(input.AddressSpaceId, input.ArtifactId, input.Size, input.OriginalFileName),
                cancellationToken),
            Map(report.Operations, ReadOperation, cancellationToken),
            Map(report.Mutations, mutation => new ReportMutationRead(
                mutation.OperationId,
                mutation.TargetSpaceId,
                Coordinates(mutation.TargetRange),
                mutation.ChangedByteCount,
                mutation.BeforeSha256,
                mutation.AfterSha256), cancellationToken),
            ReportDifferencesRead.FromReport(report.OutputDifferences, cancellationToken),
            Map(report.Issues.Index(), issue =>
            {
                bool isLengthWarning = envelope is not null && issue.Item.Code == envelope.UnexpectedLengthIssueCode;
                return new ReportIssueRead(
                    issue.Item.Code,
                    issue.Item.Message,
                    issue.Item.OperationId ?? "run",
                    issue.Item.Severity,
                    diagnostics.GetValueOrDefault(issue.Index),
                    isLengthWarning ? envelope!.ActualSourceLength : null,
                    isLengthWarning ? envelope!.ExpectedOuterLengths : null,
                    isLengthWarning ? envelope!.SourceSlotId : null,
                    issue.Item.ExclusiveMergeOverlap?.Ranges is [var first, ..]
                        ? (first.Range.Start, first.Range.EndExclusive, first.SlotIds) : null);
            }, cancellationToken),
            report.Capability,
            [.. (report.UserScripts?.Audit ?? []).Select(step =>
                (step.Disposition, step.Script.Name, step.OriginalLength, step.ResultLength))]);
    }

    internal static List<TResult> Map<TSource, TResult>(
        IEnumerable<TSource> source,
        Func<TSource, TResult> map,
        CancellationToken cancellationToken)
    {
        List<TResult> results = [];
        foreach (TSource item in source)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(map(item));
        }

        return results;
    }

    internal static ReportRange Coordinates(ByteRange range)
    {
        return (range.Start, range.EndExclusive, range.Length);
    }

    private static ReportOperationRead ReadOperation(OperationRunSummary operation)
    {
        return new(
            operation.OperationId,
            operation.Sequence,
            (operation.Kind, operation.Status, operation.OverlapPolicy),
            operation.SourceSpaceId,
            operation.SourceRange is { } sourceRange ? Coordinates(sourceRange) : null,
            operation.TargetSpaceId,
            Coordinates(operation.TargetRange),
            operation.ProcessorId,
            operation.ToolBindingId,
            operation.Reason,
            (operation.Provenance.Kind, operation.Provenance.SourceId, operation.Provenance.SourceVersion),
            [.. operation.ProcessorAllowedReadRanges.Select(Coordinates)],
            [.. operation.ProcessorAllowedWriteRanges.Select(Coordinates)],
            [.. operation.ExecutedCommands.Select(command =>
                new ReportCommandRead(command.ExecutablePath, command.WorkingDirectory, command.Arguments))]);
    }
}

internal sealed record ReportOutputRead(string FileName, long Size, bool? Committed, string Sha256);

internal sealed record ReportInputRead(string AddressSpaceId, string ArtifactId, long Size, string? FileName);

/// <summary>Live operations carry enum values. Imported reports retain their original labels.</summary>
internal sealed record ReportOperationRead(
    string OperationId,
    long Sequence,
    (CompositionOperationKind Kind, OperationRunStatus Status, OverlapPolicy OverlapPolicy)? Codes,
    string? SourceSpaceId,
    ReportRange? SourceRange,
    string TargetSpaceId,
    ReportRange? TargetRange,
    string? ProcessorId,
    string? ToolBindingId,
    string Reason,
    (string Kind, string? SourceId, string? SourceVersion)? Provenance,
    IReadOnlyList<ReportRange> AllowedReadRanges,
    IReadOnlyList<ReportRange> AllowedWriteRanges,
    IReadOnlyList<ReportCommandRead> Commands,
    (string Kind, string Status, string OverlapPolicy)? RecordedLabels = null)
{
    internal bool IsProcessor => Codes is { } codes
        ? codes.Kind == CompositionOperationKind.RunExternalProcessor
        : string.Equals(RecordedLabels?.Kind, nameof(CompositionOperationKind.RunExternalProcessor), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(RecordedLabels?.Kind, "run-external-processor", StringComparison.OrdinalIgnoreCase);

    internal bool Succeeded => Codes is { } codes
        ? codes.Status == OperationRunStatus.Succeeded
        : string.Equals(RecordedLabels?.Status, nameof(OperationRunStatus.Succeeded), StringComparison.OrdinalIgnoreCase);
}

internal sealed record ReportCommandRead(string ExecutablePath, string WorkingDirectory, IReadOnlyList<string> Arguments);

internal sealed record ReportMutationRead(
    string OperationId,
    string TargetSpaceId,
    ReportRange? TargetRange,
    long ChangedByteCount,
    string BeforeSha256,
    string AfterSha256);

/// <summary>
/// Headers are read up front; one row's detail is read only when that row or its Hex view is shown. A null
/// <paramref name="RangeCheckSize"/> means the ranges came from typed values and need no check.
/// </summary>
internal sealed record ReportDifferencesRead(
    IReadOnlyList<ReportDifferenceRead> Headers,
    Func<int, bool, ReportDifferenceDetailRead> ReadDetail,
    long? RangeCheckSize)
{
    internal static ReportDifferencesRead Empty { get; } =
        new([], static (index, _) => throw new ArgumentOutOfRangeException(nameof(index)), null);

    internal static ReportDifferencesRead FromReport(
        IReadOnlyList<OutputDifferenceSummary> differences,
        CancellationToken cancellationToken)
    {
        return new(
            ReportReadModel.Map(differences, difference => new ReportDifferenceRead(
                difference.Classification,
                ReportDifferenceRead.SelectSectionLabel(
                    difference.Semantic?.ParentLabel,
                    string.IsNullOrWhiteSpace(difference.SectionLabel) ? null : difference.SectionLabel,
                    difference.Semantic?.CategoryLabel),
                difference.Range.Start,
                difference.Range.Length,
                difference.Range.EndExclusive,
                difference.ChangedByteCount,
                difference.IsAccepted), cancellationToken),
            (index, withReplay) =>
            {
                OutputDifferenceSummary difference = differences[index];
                return new(
                    difference.DifferenceId,
                    difference.Semantic?.SubjectLabel ?? string.Empty,
                    difference.Semantic?.SubjectId ?? string.Empty,
                    difference.Semantic?.Explanation ?? string.Empty,
                    difference.Explanation,
                    difference.Evidence,
                    ReportReadModel.Coordinates(difference.Range),
                    difference.BeforeSha256,
                    difference.AfterSha256,
                    withReplay ? difference.Replay : null);
            },
            RangeCheckSize: null);
    }
}

/// <summary>A null section label means the report names no section; the classification title applies.</summary>
internal sealed record ReportDifferenceRead(
    string Classification,
    string? SectionLabel,
    long Start,
    long Length,
    long EndExclusive,
    long ChangedByteCount,
    bool IsAccepted)
{
    internal static string? SelectSectionLabel(string? parentLabel, string? sectionLabel, string? categoryLabel)
    {
        return !string.IsNullOrWhiteSpace(parentLabel)
            ? parentLabel
            : sectionLabel ?? (string.IsNullOrWhiteSpace(categoryLabel) ? null : categoryLabel);
    }
}

internal sealed record ReportDifferenceDetailRead(
    string DifferenceId,
    string SubjectLabel,
    string SubjectId,
    string SemanticExplanation,
    string? Explanation,
    string Evidence,
    ReportRange? Range,
    string BeforeSha256,
    string AfterSha256,
    OutputDifferenceReplaySegment? Replay);

internal sealed record ReportIssueRead(
    string Code,
    string Message,
    string OperationId,
    string Severity,
    InputDiagnosticEvidence? Evidence,
    long? ActualLength,
    IReadOnlyList<long>? ExpectedOuterLengths,
    string? SourceSlotId,
    (long Start, long End, IReadOnlyList<string> Slots)? Overlap);
