// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

// Staged core only. CliApplication must not dispatch here until the switch PR
// deletes the old mode handlers and the production admission/parity gates pass.
internal static class RunCliCommandHandler
{
    internal const string Usage = "nfc run <built-in-binding | rule-file> [--ic <IC>] --input <slot>=<file> ... " +
        "[--option <id>=<value>] [--out <file | directory-with-trailing-separator>] [--name <filename>] [--report <file>] [--yes] " +
        "[--allow-script <sha256> (repeatable)]. Built-in bindings require --ic; omit --ic for rule files. " +
        "Exit codes: 0 completed; 10 completed with warnings; 1 failed; 2 invalid arguments; " +
        "3 blocked; 4 confirmation required; 130 cancelled.";

    internal static async Task<int> RunAsync(string[] args, IRuleRunService service, TextWriter output, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(output);
        RunCliParseResult parsed = RunCliArgumentParser.Parse(args);
        if (parsed is RunCliParseResult.Invalid invalid)
        {
            await output.WriteLineAsync(JsonSerializer.Serialize(new RunCliJsonResult("invalid", invalid.Code, invalid.Subject,
                null, null, [], [], Usage), RunCliJsonContext.Default.RunCliJsonResult)).ConfigureAwait(false);
            return 2;
        }
        RunCliArguments arguments = ((RunCliParseResult.Parsed)parsed).Arguments;
        RuleRunResult result = await service.RunAsync(arguments.Request, token).ConfigureAwait(false);
        await output.WriteLineAsync(Serialize(result)).ConfigureAwait(false);
        return ExitCode(result);
    }

    internal static int ExitCode(RuleRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result switch
        {
            RuleRunResult.Completed completed => completed.Report.Checks.Any(static issue => issue.Severity == CompositionIssueSeverity.Warning) ? 10 : 0,
            RuleRunResult.Blocked => 3,
            RuleRunResult.ConfirmationRequired => 4,
            RuleRunResult.Failed => 1,
            RuleRunResult.Cancelled => 130,
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    internal static string Serialize(RuleRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        RunCliJsonResult projection = result switch
        {
            RuleRunResult.Completed completed => new("completed", null, null, completed.Receipt.OutputId,
                completed.Receipt.OutputSha256, [], [.. completed.Report.Checks.Select(static issue =>
                    new RunCliJsonIssue(issue.Code, issue.Severity, issue.OperationId, issue.Message))], null)
            {
                UserScripts = completed.Report.UserScripts,
                Evidence = [.. completed.Report.CheckEvidence.Select(static item => new RunCliJsonEvidence(item.Cause.Code,
                    item.Severity, item.Cause.SubjectId, item.Cause.Variant, [.. item.Locations]))],
            },
            RuleRunResult.Blocked blocked => new("blocked", blocked.Code, blocked.Subject, null, null, [], [], null),
            RuleRunResult.ConfirmationRequired required => new("confirmation-required", "rule.confirmation.required", null,
                null, null, [.. required.Confirmations.Select(static item => new RunCliJsonConfirmation(item.Code, item.Subject) { Sha256 = item.Sha256 })], [], null),
            RuleRunResult.Failed failed => new("failed", failed.Code, failed.Subject, null, null, [], [], null) { UserScripts = failed.UserScripts, StoreFailure = failed.StoreFailure },
            RuleRunResult.Cancelled cancelled => new("cancelled", cancelled.Code, null, null, null, [], [], null) { UserScripts = cancelled.UserScripts },
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
        return JsonSerializer.Serialize(projection, RunCliJsonContext.Default.RunCliJsonResult);
    }
}

internal sealed record RunCliJsonResult(string Status, string? Code, string? Subject, string? Output,
    string? Sha256, RunCliJsonConfirmation[] Confirmations, RunCliJsonIssue[] Issues, string? Usage)
{
    public RunCliJsonEvidence[] Evidence { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RuleRunScriptAudit? UserScripts { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UserScriptStoreFailure? StoreFailure { get; init; }
}
internal sealed record RunCliJsonEvidence(string Code, string Severity, string Subject, string Variant, CompositionIssueLocation[] Locations);
internal sealed record RunCliJsonConfirmation(string Code, string Subject)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sha256 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Argument => Sha256 is { } hash ? "--allow-script " + hash : null;
}
internal sealed record RunCliJsonIssue(string Code, string Severity, string? Subject, string Message);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RunCliJsonResult))]
internal sealed partial class RunCliJsonContext : JsonSerializerContext;
