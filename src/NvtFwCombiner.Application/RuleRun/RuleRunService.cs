// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunService(IRuleRunStages stages, TimeProvider clock) : IRuleRunService, IDisposable
{
    // The same gate protects revision adoption and the entire publication. A new
    // run cannot supersede a commit which has already crossed this boundary.
    private readonly SemaphoreSlim _adoption = new(1, 1);
    private AuthoringRevision _current = new(0);

    public async ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            await _adoption.WaitAsync(cancellationToken).ConfigureAwait(false);
            RuleRunContext context;
            try
            {
                _current = _current.Next();
                context = new(request, _current, clock.GetUtcNow());
            }
            finally
            {
                _ = _adoption.Release();
            }
            return await RunStagesAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new RuleRunResult.Cancelled();
        }
    }

    private async ValueTask<RuleRunResult> RunStagesAsync(RuleRunContext context, CancellationToken token)
    {
        RuleRunStageResult<ResolvedRunRule> resolved = await stages.ResolveAsync(context, token).ConfigureAwait(false);
        if (await RefusalAsync(context, resolved, token).ConfigureAwait(false) is { } resolveStop) { return resolveStop; }
        RuleRunStageResult<BoundRunRule> bound = await stages.BindAsync(context, resolved.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, bound, token).ConfigureAwait(false) is { } bindStop) { return bindStop; }
        RuleRunStageResult<AdmittedRunRule> admitted = await stages.AdmitAsync(context, bound.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, admitted, token).ConfigureAwait(false) is { } admitStop) { return admitStop; }
        RuleRunConfirmation[] missing = [.. admitted.Value!.Confirmations.Distinct()
            .Where(item => !context.Request.ConfirmAll && context.Request.Confirmations?.Contains(item.Code) != true)];
        if (missing.Length > 0) { return new RuleRunResult.ConfirmationRequired([.. missing]); }
        RuleRunStageResult<CompiledRunRule> compiled = await stages.CompileAsync(context, admitted.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, compiled, token).ConfigureAwait(false) is { } compileStop) { return compileStop; }
        RuleRunStageResult<ExecutedRunRule> executed = await stages.ExecuteAsync(context, compiled.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, executed, token).ConfigureAwait(false) is { } executeStop) { return executeStop; }
        RuleRunStageResult<CheckedRunRule> checkedRun = await stages.CheckAsync(context, executed.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, checkedRun, token).ConfigureAwait(false) is { } checkStop) { return checkStop; }
        if (checkedRun.Value!.Blocker is { } checkBlocker) { return checkBlocker; }
        RuleRunStageResult<NamedRunRule> named = await stages.NameAsync(context, checkedRun.Value!, token).ConfigureAwait(false);
        if (await RefusalAsync(context, named, token).ConfigureAwait(false) is { } nameStop) { return nameStop; }
        RuleRunStageResult<ReportedRunRule> report = await stages.ReportAsync(context, named.Value!, token).ConfigureAwait(false);
        return await RefusalAsync(context, report, token).ConfigureAwait(false) ??
            await PublishAsync(context, report.Value!, token).ConfigureAwait(false);
    }

    private async ValueTask<RuleRunResult?> RefusalAsync<T>(RuleRunContext context, RuleRunStageResult<T> result,
        CancellationToken token) where T : class
    {
        await _adoption.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return result.Generation != context.Generation || _current != context.Generation
                ? new RuleRunResult.Cancelled("rule.run.superseded")
                : result.Outcome ?? (result.Value is null
                    ? new RuleRunResult.Failed("rule.stage.invalid-result", typeof(T).Name) : null);
        }
        finally
        {
            _ = _adoption.Release();
        }
    }

    private async ValueTask<RuleRunResult> PublishAsync(RuleRunContext context, ReportedRunRule report, CancellationToken token)
    {
        await _adoption.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (_current != context.Generation) { return new RuleRunResult.Cancelled("rule.run.superseded"); }
            RuleRunStageResult<CompositionOutputCommitReceipt> result =
                await stages.PublishAsync(context, report, token).ConfigureAwait(false);
            if (result.Generation != context.Generation)
            {
                return new RuleRunResult.Cancelled("rule.run.superseded");
            }
            // Publication is the linearization point. A correlated receipt must
            // not become cancellation when its token is cancelled after commit.
            return result.Value is { } receipt
                ? new RuleRunResult.Completed(report.Report, receipt)
                : result.Outcome ?? new RuleRunResult.Failed("rule.publish.invalid-result", report.Named.FileName);
        }
        finally
        {
            _ = _adoption.Release();
        }
    }

    public void Dispose()
    {
        _adoption.Dispose();
    }
}
