// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.RuleRun;

internal sealed class RuleRunFakeStages : IRuleRunStages
{
    internal static readonly string[] StageNames = ["resolve", "bind", "admission", "compile", "execute", "check", "name", "report", "publish"];
    internal List<string> Calls { get; } = [];
    internal string? FailAt { get; init; }
    internal string? StaleAt { get; init; }
    internal string? CancelAt { get; init; }
    internal CancellationTokenSource? Cancellation { get; init; }
    internal ImmutableArray<RuleRunConfirmation> Confirmations { get; init; } = [];
    internal string? PauseAt { get; init; }
    internal RuleRunResult.Blocked? CheckBlocker { get; init; }
    internal bool CancelAfterPublication { get; init; }
    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal int Publications { get; private set; }
    internal Func<RuleRunContext, string, CancellationToken, ValueTask>? BeforeStepAsync { get; init; }

    public ValueTask<RuleRunStageResult<ResolvedRunRule>> ResolveAsync(RuleRunContext context, CancellationToken token)
    {
        return StepAsync<ResolvedRunRule>(context, "resolve", new FakeRule(), token);
    }
    public ValueTask<RuleRunStageResult<BoundRunRule>> BindAsync(RuleRunContext context, ResolvedRunRule rule, CancellationToken token)
    {
        return StepAsync(context, "bind", new BoundRunRule(rule, []), token);
    }
    public ValueTask<RuleRunStageResult<AdmittedRunRule>> AdmitAsync(RuleRunContext context, BoundRunRule bound, CancellationToken token)
    {
        return StepAsync(context, "admission", new AdmittedRunRule(bound, AdmissionState(), Confirmations), token);
    }
    public ValueTask<RuleRunStageResult<CompiledRunRule>> CompileAsync(RuleRunContext context, AdmittedRunRule admitted, CancellationToken token)
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output", 1, 0xFF),
            [new AddressSpace("output", 1, AddressSpaceMutability.Mutable)], []);
        return StepAsync(context, "compile", new CompiledRunRule(admitted, plan, "fingerprint"), token);
    }
    public ValueTask<RuleRunStageResult<ExecutedRunRule>> ExecuteAsync(RuleRunContext context, CompiledRunRule compiled, CancellationToken token)
    {
        return StepAsync(context, "execute", new ExecutedRunRule(compiled, CompositionExecutionResult.Succeeded([1], [])), token);
    }
    public ValueTask<RuleRunStageResult<CheckedRunRule>> CheckAsync(RuleRunContext context, ExecutedRunRule executed, CancellationToken token)
    {
        return StepAsync(context, "check", new CheckedRunRule(executed, []) { Blocker = CheckBlocker }, token);
    }
    public ValueTask<RuleRunStageResult<NamedRunRule>> NameAsync(RuleRunContext context, CheckedRunRule checks, CancellationToken token)
    {
        return StepAsync(context, "name", new NamedRunRule(checks, "output.bin"), token);
    }
    public ValueTask<RuleRunStageResult<ReportedRunRule>> ReportAsync(RuleRunContext context, NamedRunRule named, CancellationToken token)
    {
        return StepAsync(context, "report", new ReportedRunRule(named, new RuleRunReport("test", context.Generation.Value,
            named.Checked.Executed.Compilation.Fingerprint, named.FileName, [], [], context.StartedAtUtc)), token);
    }
    public async ValueTask<RuleRunStageResult<CompositionOutputCommitReceipt>> PublishAsync(RuleRunContext context, ReportedRunRule report, CancellationToken token)
    {
        RuleRunStageResult<CompositionOutputCommitReceipt> result = await StepAsync(context, "publish",
            CompositionOutputCommitReceipt.CreateLoose("output.bin", report.Named.FileName, [1]), token);
        Publications += result.Value is null || result.Generation != context.Generation ? 0 : 1;
        if (CancelAfterPublication) { Cancellation!.Cancel(); }
        return result;
    }

    private async ValueTask<RuleRunStageResult<T>> StepAsync<T>(RuleRunContext context, string stage, T value, CancellationToken token) where T : class
    {
        Calls.Add(stage);
        if (BeforeStepAsync is not null) { await BeforeStepAsync(context, stage, token); }
        if (context.Generation.Value == 1 && PauseAt == stage)
        {
            Entered.SetResult();
            await Resume.Task.WaitAsync(token);
        }
        if (CancelAt == stage) { Cancellation!.Cancel(); }
        token.ThrowIfCancellationRequested();
        return FailAt == stage ? RuleRunStageResult<T>.Stop(context, new RuleRunResult.Failed("test." + stage + ".failed", stage))
            : new RuleRunStageResult<T>(StaleAt == stage ? context.Generation.Next() : context.Generation, value, null);
    }

    private sealed record FakeRule() : ResolvedRunRule("test");
    private static RuleRunAdmissionState AdmissionState()
    {
        RuleRunPreparation preparation = new(new FakeHandle(), "ic", "test", "binding", "layout", null,
            new RuleRunNaming("name", "output.bin", false, []), [], null, false, null);
        return new RuleRunAdmissionState(preparation, null, null);
    }

    private sealed record FakeHandle : RuleRunHandle;
}
