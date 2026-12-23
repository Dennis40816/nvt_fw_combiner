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
            GetString(operation, "Kind"),
            GetString(operation, nameof(Status)),
            GetStringOrNull(operation, "SourceSpaceId"),
            GetRangeOrNull(operation, "SourceRange"),
            targetSpace,
            GetRangeOrNull(operation, "TargetRange"),
            GetString(operation, "OverlapPolicy"),
            GetStringOrNull(operation, "ProcessorId"),
            GetStringOrNull(operation, "ToolBindingId"),
            GetString(operation, "Reason"),
            ParseOperationProvenance(operation),
            ParseProcessorRanges(operation, "ProcessorAllowedReadRanges", targetSpace),
            ParseProcessorRanges(operation, "ProcessorAllowedWriteRanges", targetSpace),
            ParseRuntimeCommands(operation));
    }

    private static ReportLineViewModel CreateOperationLine(
        ReportOperationRead operation,
        ShellTextResources text)
    {
        bool hasStatus = !string.IsNullOrWhiteSpace(operation.Status);
        string status = hasStatus ? operation.Status : "unknown";
        string processor = operation.ProcessorId ?? operation.ToolBindingId ?? "-";
        string source = FormatEndpoint(operation.SourceSpaceId, operation.SourceRange);
        string target = FormatEndpoint(operation.TargetSpaceId, operation.TargetRange);
        string provenance = operation.Provenance ?? text.Get("ReportSourceUnknown");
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
            FormatOperationTitle(operation.Sequence, operation.Kind, operation.OperationId, text),
            FormatOperationDetail(
                operation.Kind,
                target,
                operation.ProcessorId,
                operation.ToolBindingId,
                text),
            reasonSummary,
            commandBlock,
            [
                new ReportLineBadgeViewModel(hasStatus ? status : text.Get("ReportStatusUnknown")),
                new ReportLineBadgeViewModel(string.IsNullOrWhiteSpace(operation.OverlapPolicy)
                    ? text.Get("ReportOverlapUnknown")
                    : text.Format("ReportOverlap", operation.OverlapPolicy)),
                new ReportLineBadgeViewModel(string.IsNullOrWhiteSpace(provenance)
                    ? text.Get("ReportSourceUnknown")
                    : provenance),
            ],
            facts,
            CreateOperationRangeRows(operation, text),
            operationKind: operation.Kind,
            operationSource: source,
            operationTarget: target,
            operationProcessor: processor,
            operationStatus: status,
            codeBlockLabel: string.IsNullOrWhiteSpace(commandBlock)
                ? string.Empty
                : text.Get("ReportCombinerPlan"),
            runtimeCommands: CreateRuntimeCommands(operation.Commands, text));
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

    private static string FormatOperationTitle(long sequence, string kind, string operationId, ShellTextResources text)
    {
        string title = string.Equals(kind, "RunExternalProcessor", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(kind, "run-external-processor", StringComparison.OrdinalIgnoreCase)
            ? text.Get("ReportPostbuildRefresh")
            : string.IsNullOrWhiteSpace(operationId) ? kind : operationId;

        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{sequence}. {title}");
    }

    private static string FormatOperationDetail(
        string kind,
        string target,
        string? processorId,
        string? toolBindingId,
        ShellTextResources text)
    {
        if (!string.Equals(kind, "RunExternalProcessor", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(kind, "run-external-processor", StringComparison.OrdinalIgnoreCase))
        {
            return target;
        }

        string tool = string.IsNullOrWhiteSpace(toolBindingId) ? text.Get("ReportApprovedTool") : toolBindingId;
        string processor = string.IsNullOrWhiteSpace(processorId) ? string.Empty : text.Format("ReportViaProcessor", processorId);
        return text.Format("ReportUpdatesTarget", tool, processor, target);
    }

    private static List<ReportRangeTableRowViewModel> CreateOperationRangeRows(ReportOperationRead operation, ShellTextResources text)
    {
        List<ReportRangeTableRowViewModel> rows = [];
        AddRangeRow(rows, text.SourceLabel, operation.SourceSpaceId, operation.SourceRange,
            text.Get("ReportOperationInput"));
        AddRangeRow(rows, text.Get("ReportTarget"), operation.TargetSpaceId, operation.TargetRange,
            text.Get("ReportWorkImage"));
        foreach (string range in operation.AllowedReadRanges)
        {
            AddRangeRow(rows, text.Get("ReportProcessorRead"), operation.TargetSpaceId, range, text.Get("ReportReadPolicy"));
        }
        foreach (string range in operation.AllowedWriteRanges)
        {
            AddRangeRow(rows, text.Get("ReportProcessorWrite"), operation.TargetSpaceId, range, text.Get("ReportWritePolicy"));
        }

        return rows;
    }

    private static void AddRangeRow(
        List<ReportRangeTableRowViewModel> rows,
        string kind,
        string? addressSpace,
        string? range,
        string source)
    {
        if (string.IsNullOrWhiteSpace(addressSpace) || range is null)
        {
            return;
        }

        rows.Add(new ReportRangeTableRowViewModel(kind, addressSpace, range, source));
    }

    private static List<string> ParseProcessorRanges(JsonElement operation, string propertyName, string targetSpace)
    {
        return string.IsNullOrWhiteSpace(targetSpace) ||
            !operation.TryGetProperty(propertyName, out JsonElement ranges) ||
            ranges.ValueKind != JsonValueKind.Array
            ? []
            : [.. ranges.EnumerateArray().Select(FormatRange)];
    }

    private static string? ParseOperationProvenance(JsonElement operation)
    {
        return !operation.TryGetProperty("Provenance", out JsonElement provenance) ||
            provenance.ValueKind != JsonValueKind.Object
            ? null
            : ReportReadModel.FormatProvenance(
                GetString(provenance, "Kind"),
                GetStringOrNull(provenance, "SourceId"),
                GetStringOrNull(provenance, "SourceVersion"));
    }

    private static string FormatEndpoint(string? addressSpaceId, string? range)
    {
        return string.IsNullOrWhiteSpace(addressSpaceId)
            ? "(none)"
            : $"{addressSpaceId} {range ?? string.Empty}".Trim();
    }

    private static int CountRuntimeInvocations(IEnumerable<ReportLineViewModel> operations)
    {
        ArgumentNullException.ThrowIfNull(operations);
        return operations.Sum(operation => operation.RuntimeCommands.Count);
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
