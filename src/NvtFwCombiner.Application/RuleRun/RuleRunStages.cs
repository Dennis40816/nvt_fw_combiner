// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed record RuleRunContext(RuleRunRequest Request, AuthoringRevision Generation, DateTimeOffset StartedAtLocal)
{
    internal DateTimeOffset StartedAtUtc => StartedAtLocal.ToUniversalTime();
}
internal abstract record ResolvedRunRule(string Id);
internal sealed record RuleRunInput(string Path, ImmutableArray<byte> Bytes, FileStamp Stamp);
internal sealed record BoundRunRule(ResolvedRunRule Rule, ImmutableDictionary<string, RuleRunInput> Inputs);
internal sealed record AdmittedRunRule(BoundRunRule Bound, RuleRunAdmissionState Authority,
    ImmutableArray<RuleRunConfirmation> Confirmations);
internal sealed record CompiledRunRule(AdmittedRunRule Admission, CompositionPlan Plan, string Fingerprint)
{
    internal ImmutableArray<CompiledValidationRequirement> Validations { get; init; } = [];
}
internal sealed record ExecutedRunRule(CompiledRunRule Compilation, CompositionExecutionResult Execution)
{
    internal ImmutableDictionary<string, IReadOnlyList<ExternalProcessInvocation>> Commands { get; init; } = [];
    internal RuleRunScriptAudit? UserScripts { get; init; }
    internal ImmutableDictionary<string, ReadOnlyMemory<byte>>? ScriptInputs { get; init; }
}
internal sealed record CheckedRunRule(ExecutedRunRule Executed, ImmutableArray<CompositionIssue> Issues)
{
    internal RuleRunResult.Blocked? Blocker { get; init; }
    internal ImmutableArray<CompositionIssueReference> CheckEvidence { get; init; } = [];
    internal ImmutableArray<ValidationRunSummary> Validations { get; init; } = [];
    internal ImmutableArray<OutputDifferenceSummary> Differences { get; init; } = [];
}
internal sealed record NamedRunRule(CheckedRunRule Checked, string FileName, OutputNameResolution? Resolution = null);
internal sealed record ReportedRunRule(NamedRunRule Named, RuleRunReport Report);

internal sealed record RuleRunStageResult<T>(AuthoringRevision Generation, T? Value, RuleRunResult? Outcome)
    where T : class
{
    internal static RuleRunStageResult<T> Success(RuleRunContext context, T value)
    {
        return new(context.Generation, value, null);
    }

    internal static RuleRunStageResult<T> Stop(RuleRunContext context, RuleRunResult outcome)
    {
        return new(context.Generation, null, outcome);
    }
}

// Each call owns one phase. Report preparation precedes the irreversible commit;
// a successful publisher returns its receipt even if cancellation arrives later.
internal interface IRuleRunStages
{
    ValueTask<RuleRunStageResult<ResolvedRunRule>> ResolveAsync(RuleRunContext context, CancellationToken token);
    ValueTask<RuleRunStageResult<BoundRunRule>> BindAsync(RuleRunContext context, ResolvedRunRule rule, CancellationToken token);
    ValueTask<RuleRunStageResult<AdmittedRunRule>> AdmitAsync(RuleRunContext context, BoundRunRule bound, CancellationToken token);
    ValueTask<RuleRunStageResult<CompiledRunRule>> CompileAsync(RuleRunContext context, AdmittedRunRule admitted, CancellationToken token);
    ValueTask<RuleRunStageResult<ExecutedRunRule>> ExecuteAsync(RuleRunContext context, CompiledRunRule compiled, CancellationToken token);
    ValueTask<RuleRunStageResult<CheckedRunRule>> CheckAsync(RuleRunContext context, ExecutedRunRule executed, CancellationToken token);
    ValueTask<RuleRunStageResult<NamedRunRule>> NameAsync(RuleRunContext context, CheckedRunRule checks, CancellationToken token);
    ValueTask<RuleRunStageResult<ReportedRunRule>> ReportAsync(RuleRunContext context, NamedRunRule named, CancellationToken token);
    ValueTask<RuleRunStageResult<CompositionOutputCommitReceipt>> PublishAsync(RuleRunContext context, ReportedRunRule report, CancellationToken token);
}
