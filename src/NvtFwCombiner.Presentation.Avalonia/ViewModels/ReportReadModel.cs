using System.Globalization;
using NvtFwCombiner.Application.Authoring;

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
    string CompositionKind,
    string RunId,
    string StartedAtUtc,
    ReportOutputRead? Output,
    IReadOnlyList<ReportInputRead> Inputs,
    IReadOnlyList<ReportOperationRead> Operations,
    IReadOnlyList<ReportMutationRead> Mutations,
    ReportDifferencesRead Differences,
    IReadOnlyList<ReportIssueRead> Issues,
    CapabilityRunSummary? Capability,
    IReadOnlyList<(string Disposition, string? Name, long? Before, long? After)> Scripts,
    bool IsOutcomeUnknown = false)
{
    /// <summary>Reads a typed report without traversing its durable JSON representation.</summary>
    internal static ReportReadModel FromReport(
        CompositionRunReport report,
        bool suppressOutput,
        CancellationToken cancellationToken)
    {
        OutputArtifactSummary? output = suppressOutput ? null : report.Output;
        var diagnostics = (report.InputDiagnostics ?? []).ToDictionary(entry => entry.IssueIndex, entry => entry.Evidence);
        SourceEnvelopeRunSummary? envelope = report.SourceEnvelope;
        return new(
            report.ProfileId,
            report.IcId,
            report.ModeId,
            report.ExperienceId,
            report.CompositionKind.ToString(),
            report.RunId,
            report.StartedAtUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture),
            output is null ? null : new(output.FileName, output.Size, output.Committed, output.Sha256),
            Map(report.Inputs, input => new ReportInputRead(input.AddressSpaceId, input.ArtifactId, input.Size, input.OriginalFileName),
                cancellationToken),
            Map(report.Operations, ReadOperation, cancellationToken),
            Map(report.Mutations, mutation => new ReportMutationRead(
                mutation.OperationId,
                mutation.TargetSpaceId,
                AuthoringByteRangeCodec.FormatRange(mutation.TargetRange),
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
                    issue.Item.ExclusiveMergeOverlap?.Ranges.FirstOrDefault() is { } first
                        ? (first.Range.Start, first.Range.EndExclusive, first.SlotIds) : null);
            }, cancellationToken),
            report.Capability,
            [.. (report.UserScripts?.Audit ?? []).Select(step =>
                (step.Disposition.ToString(), step.Script.Name, step.OriginalLength, step.ResultLength))]);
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

    internal static string FormatProvenance(string kind, string? sourceId, string? sourceVersion)
    {
        return string.IsNullOrWhiteSpace(sourceId)
            ? kind
            : string.IsNullOrWhiteSpace(sourceVersion) ? $"{kind}: {sourceId}" : $"{kind}: {sourceId}@{sourceVersion}";
    }

    private static ReportOperationRead ReadOperation(OperationRunSummary operation)
    {
        return new(
            operation.OperationId,
            operation.Sequence,
            operation.Kind.ToString(),
            operation.Status.ToString(),
            operation.SourceSpaceId,
            operation.SourceRange is { } sourceRange ? AuthoringByteRangeCodec.FormatRange(sourceRange) : null,
            operation.TargetSpaceId,
            AuthoringByteRangeCodec.FormatRange(operation.TargetRange),
            operation.OverlapPolicy.ToString(),
            operation.ProcessorId,
            operation.ToolBindingId,
            operation.Reason,
            FormatProvenance(operation.Provenance.Kind, operation.Provenance.SourceId, operation.Provenance.SourceVersion),
            [.. operation.ProcessorAllowedReadRanges.Select(AuthoringByteRangeCodec.FormatRange)],
            [.. operation.ProcessorAllowedWriteRanges.Select(AuthoringByteRangeCodec.FormatRange)],
            [.. operation.ExecutedCommands.Select(command =>
                new ReportCommandRead(command.ExecutablePath, command.WorkingDirectory, command.Arguments))]);
    }
}

internal sealed record ReportOutputRead(string FileName, long Size, bool? Committed, string Sha256);

internal sealed record ReportInputRead(string AddressSpaceId, string ArtifactId, long Size, string? FileName);

/// <summary>Ranges are already formatted; a null provenance means the report recorded none.</summary>
internal sealed record ReportOperationRead(
    string OperationId,
    long Sequence,
    string Kind,
    string Status,
    string? SourceSpaceId,
    string? SourceRange,
    string TargetSpaceId,
    string? TargetRange,
    string OverlapPolicy,
    string? ProcessorId,
    string? ToolBindingId,
    string Reason,
    string? Provenance,
    IReadOnlyList<string> AllowedReadRanges,
    IReadOnlyList<string> AllowedWriteRanges,
    IReadOnlyList<ReportCommandRead> Commands);

internal sealed record ReportCommandRead(string ExecutablePath, string WorkingDirectory, IReadOnlyList<string> Arguments);

internal sealed record ReportMutationRead(
    string OperationId,
    string TargetSpaceId,
    string TargetRange,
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
                    AuthoringByteRangeCodec.FormatRange(difference.Range),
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
    string Range,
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
