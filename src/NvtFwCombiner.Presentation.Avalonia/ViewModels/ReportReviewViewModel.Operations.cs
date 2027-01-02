using System.Text;
using System.Text.Json;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static List<ReportOperationRead> ParseOperations(
        JsonElement root,
        CancellationToken cancellationToken)
    {
        return !root.TryGetProperty(nameof(Operations), out JsonElement operations) ||
            operations.ValueKind != JsonValueKind.Array
            ? []
            : ReportReadModel.Map(operations.EnumerateArray(), ParseOperation, cancellationToken);
    }

    private static ReportOperationRead ParseOperation(JsonElement operation)
    {
        string targetSpace = GetString(operation, "TargetSpaceId");
        return new(
            GetString(operation, "OperationId"),
            GetLong(operation, "Sequence"),
            Codes: null,
            GetStringOrNull(operation, "SourceSpaceId"),
            GetRangeOrNull(operation, "SourceRange"),
            targetSpace,
            GetRangeOrNull(operation, "TargetRange"),
            GetStringOrNull(operation, "ProcessorId"),
            GetStringOrNull(operation, "ToolBindingId"),
            GetString(operation, "Reason"),
            ParseOperationProvenance(operation),
            ParseProcessorRanges(operation, "ProcessorAllowedReadRanges", targetSpace),
            ParseProcessorRanges(operation, "ProcessorAllowedWriteRanges", targetSpace),
            ParseRuntimeCommands(operation),
            (GetString(operation, "Kind"), GetString(operation, nameof(Status)), GetString(operation, "OverlapPolicy")));
    }

    private static ReportLineViewModel CreateOperationLine(
        ReportOperationRead operation,
        string kind,
        string name,
        bool isProcessor,
        ShellTextResources text)
    {
        string status = operation.RecordedLabels?.Status ?? operation.Codes?.Status.ToString() ?? string.Empty;
        bool hasStatus = !string.IsNullOrWhiteSpace(status);
        string? overlap = operation.RecordedLabels?.OverlapPolicy ?? operation.Codes?.OverlapPolicy.ToString();
        (string target, List<ReportRangeTableRowViewModel> ranges) = CreateOperationRangeRows(operation, text);
        string provenance = operation.Provenance is { } source
            ? FormatProvenance(source.Kind, source.SourceId, source.SourceVersion) : text.Get("ReportSourceUnknown");
        (string reasonSummary, string commandBlock) = ExtractCombinerCommand(operation.Reason);
        List<ReportLineFactViewModel> facts =
        [
            new(text.Get("ReportOperationSource"), provenance, isTechnical: true),
            new(text.Get("ReportReason"), reasonSummary),
        ];
        if (operation.ProcessorId is { } processorId)
        {
            facts.Add(new ReportLineFactViewModel(text.Get("ReportProcessor"), processorId, isTechnical: true));
            if (operation.ToolBindingId is { } toolBindingId)
            {
                facts.Add(new ReportLineFactViewModel(text.Get("ReportTool"), toolBindingId, isTechnical: true));
            }
        }

        return new ReportLineViewModel(
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{operation.Sequence}. {name}"),
            isProcessor ? FormatProcessorDetail(operation, target, text) : target,
            reasonSummary,
            commandBlock,
            [
                new ReportLineBadgeViewModel(hasStatus ? status : text.Get("ReportStatusUnknown")),
                new ReportLineBadgeViewModel(string.IsNullOrWhiteSpace(overlap)
                    ? text.Get("ReportOverlapUnknown") : text.Format("ReportOverlap", overlap)),
                new ReportLineBadgeViewModel(string.IsNullOrWhiteSpace(provenance)
                    ? text.Get("ReportSourceUnknown")
                    : provenance),
            ],
            facts,
            ranges,
            operationKind: kind,
            operationTarget: target,
            operationStatus: hasStatus ? status : "unknown",
            codeBlockLabel: string.IsNullOrWhiteSpace(commandBlock)
                ? string.Empty
                : text.Get("ReportCombinerPlan"),
            runtimeCommands: CreateRuntimeCommands(operation.Commands, text));
    }

    private static string FormatProvenance(string kind, string? sourceId, string? sourceVersion)
    {
        return string.IsNullOrWhiteSpace(sourceId)
            ? kind
            : string.IsNullOrWhiteSpace(sourceVersion) ? $"{kind}: {sourceId}" : $"{kind}: {sourceId}@{sourceVersion}";
    }

    private static IReadOnlyList<ReportCommandRead> ParseRuntimeCommands(JsonElement operation)
    {
        return !operation.TryGetProperty("ExecutedCommands", out JsonElement commands) ||
               commands.ValueKind != JsonValueKind.Array
            ? []
            : [
                .. commands.EnumerateArray().Select(command => new ReportCommandRead(
                    GetString(command, "ExecutablePath"),
                    GetString(command, "WorkingDirectory"),
                    !command.TryGetProperty("Arguments", out JsonElement arguments) ||
                    arguments.ValueKind != JsonValueKind.Array
                        ? []
                        : [.. arguments.EnumerateArray().Select(static argument => argument.GetString() ?? string.Empty)])),
            ];
    }

    private static IReadOnlyList<ReportRuntimeCommandViewModel> CreateRuntimeCommands(
        IReadOnlyList<ReportCommandRead> commands,
        ShellTextResources text)
    {
        return
        [
            .. commands.Select((command, index) => new ReportRuntimeCommandViewModel(
                text.Format("ReportRuntimeInvocationNumber", index + 1),
                FormatRuntimeArgumentList(command),
                text.Format("ReportWorkingDirectory", FirmwarePathDisplay.Normalize(command.WorkingDirectory)))),
        ];
    }

    private static string FormatRuntimeArgumentList(ReportCommandRead command)
    {
        var builder = new StringBuilder($"exe: {FirmwarePathDisplay.Normalize(command.ExecutablePath)}");
        for (int index = 0; index < command.Arguments.Count; index++)
        {
            _ = builder
                .AppendLine()
                .Append("argv[")
                .Append(index)
                .Append("]: ")
                .Append(command.Arguments[index]);
        }

        return builder.ToString();
    }

    private static string FormatProcessorDetail(ReportOperationRead operation, string target, ShellTextResources text)
    {
        string tool = string.IsNullOrWhiteSpace(operation.ToolBindingId) ? text.Get("ReportApprovedTool") : operation.ToolBindingId;
        string processor = string.IsNullOrWhiteSpace(operation.ProcessorId) ? string.Empty : text.Format("ReportViaProcessor", operation.ProcessorId);
        return text.Format("ReportUpdatesTarget", tool, processor, target);
    }

    private static (string Target, List<ReportRangeTableRowViewModel> Rows) CreateOperationRangeRows(
        ReportOperationRead operation, ShellTextResources text)
    {
        List<ReportRangeTableRowViewModel> rows = [];
        if (!string.IsNullOrWhiteSpace(operation.SourceSpaceId) && operation.SourceRange is { } sourceRange)
        {
            rows.Add(new(text.SourceLabel, operation.SourceSpaceId, FormatRange(sourceRange), text.Get("ReportOperationInput")));
        }
        string target = operation.TargetSpaceId;
        if (string.IsNullOrWhiteSpace(target))
        {
            return ("(none)", rows);
        }
        string targetRange = FormatRange(operation.TargetRange);
        if (operation.TargetRange is not null)
        {
            rows.Add(new(text.Get("ReportTarget"), target, targetRange, text.Get("ReportWorkImage")));
        }
        foreach (ReportRange range in operation.AllowedReadRanges)
        {
            rows.Add(new(text.Get("ReportProcessorRead"), target, FormatRange(range), text.Get("ReportReadPolicy")));
        }
        foreach (ReportRange range in operation.AllowedWriteRanges)
        {
            rows.Add(new(text.Get("ReportProcessorWrite"), target, FormatRange(range), text.Get("ReportWritePolicy")));
        }

        return ($"{target} {targetRange}".Trim(), rows);
    }

    private static List<ReportRange> ParseProcessorRanges(JsonElement operation, string propertyName, string targetSpace)
    {
        return string.IsNullOrWhiteSpace(targetSpace) ||
            !operation.TryGetProperty(propertyName, out JsonElement ranges) ||
            ranges.ValueKind != JsonValueKind.Array
            ? []
            : [.. ranges.EnumerateArray().Select(ReadRange)];
    }

    private static (string Kind, string? SourceId, string? SourceVersion)? ParseOperationProvenance(JsonElement operation)
    {
        return !operation.TryGetProperty("Provenance", out JsonElement provenance) ||
            provenance.ValueKind != JsonValueKind.Object
            ? null
            : (
                GetString(provenance, "Kind"),
                GetStringOrNull(provenance, "SourceId"),
                GetStringOrNull(provenance, "SourceVersion"));
    }

    private static (string ReasonSummary, string CommandBlock) ExtractCombinerCommand(string reason)
    {
        const string marker = "Combiner command: ";
        int markerIndex = reason.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            return (reason, string.Empty);
        }

        string summary = reason[..markerIndex].Trim();
        string command = reason[(markerIndex + marker.Length)..].Trim();
        if (command.EndsWith('.'))
        {
            command = command[..^1];
        }

        return (summary, command);
    }
}
