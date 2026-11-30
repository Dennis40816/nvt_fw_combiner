// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunService(IRuleRunStages stages, TimeProvider clock) : IRuleRunService, IDisposable
{
    // Publication and revision adoption share this gate; lifetime bookkeeping
    // uses _stateGate so a cancelled waiter never waits for another publication.
    private readonly SemaphoreSlim _adoption = new(1, 1);
    private readonly Lock _stateGate = new();
    // Protected by _stateGate, including semaphore retirement after the last caller.
    private ServiceLifetime _lifetime = new(new(new(0), null), 0, false);
    private sealed record ActiveRun(AuthoringRevision Revision, CancellationTokenSource? Cancellation);
    private sealed record ServiceLifetime(ActiveRun Current, int Running, bool Disposed);

    public async ValueTask<RuleRunResult> RunAsync(RuleRunRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AllowedScriptHashes is null || request.AllowedScriptHashes.Any(static hash =>
            !NvtFwCombiner.Application.UserScripts.UserScriptIdentity.IsValidSha256(hash)))
        {
            return new RuleRunResult.Blocked("rule.script.hash-invalid", "allow-script");
        }
        using CancellationTokenSource runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_stateGate)
        {
            if (_lifetime.Disposed) { return new RuleRunResult.Blocked("rule.run.disposed", "run"); }
            _lifetime = _lifetime with { Running = _lifetime.Running + 1 };
        }
        try
        {
            await _adoption.WaitAsync(cancellationToken).ConfigureAwait(false);
            RuleRunContext context;
            CancellationTokenSource? previous;
            try
            {
                lock (_stateGate)
                {
                    previous = _lifetime.Current.Cancellation;
                    ActiveRun current = new(_lifetime.Current.Revision.Next(), runCancellation);
                    _lifetime = _lifetime with { Current = current };
                    DateTimeOffset startedAtUtc = clock.GetUtcNow();
                    context = new(request, current.Revision,
                        TimeZoneInfo.ConvertTime(startedAtUtc, clock.LocalTimeZone));
                }
            }
            finally
            {
                _ = _adoption.Release();
            }
            CancelPrevious(previous);
            return await RunStagesAsync(context, runCancellation.Token, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (runCancellation.IsCancellationRequested)
        {
            return new RuleRunResult.Cancelled(cancellationToken.IsCancellationRequested ? "rule.run.cancelled" : "rule.run.superseded");
        }
        finally
        {
            lock (_stateGate)
            {
                ActiveRun current = ReferenceEquals(_lifetime.Current.Cancellation, runCancellation)
                    ? _lifetime.Current with { Cancellation = null } : _lifetime.Current;
                _lifetime = _lifetime with { Current = current, Running = _lifetime.Running - 1 };
                if (_lifetime is { Disposed: true, Running: 0 }) { _adoption.Dispose(); }
            }
        }
    }

    private static void CancelPrevious(CancellationTokenSource? previous)
    {
        try
        {
            previous?.Cancel();
        }
        catch (AggregateException)
        {
            // Cancellation observers belong to the old run. Their exceptions
            // cannot invalidate the already adopted replacement run.
        }
        catch (ObjectDisposedException)
        {
            // The superseded invocation finished and retired its source first.
        }
    }

    private async ValueTask<RuleRunResult> RunStagesAsync(RuleRunContext context, CancellationToken token, CancellationToken callerCancellation)
    {
        RuleRunScriptAudit? audit = null;
        // Each invocation owns this audit; stage callbacks are sequential.
        async ValueTask<RuleRunResult> ExecuteStagesAsync()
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
            audit = executed.Value?.UserScripts ?? (executed.Outcome as RuleRunResult.Failed)?.UserScripts ??
                (executed.Outcome as RuleRunResult.Cancelled)?.UserScripts;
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
        try
        {
            RuleRunResult result = await ExecuteStagesAsync().ConfigureAwait(false);
            return result switch
            {
                RuleRunResult.Cancelled cancelled => cancelled with
                {
                    Code = callerCancellation.IsCancellationRequested ? "rule.run.cancelled" : cancelled.Code,
                    UserScripts = cancelled.UserScripts ?? audit,
                },
                RuleRunResult.Failed failed => failed with { UserScripts = failed.UserScripts ?? audit },
                _ => result,
            };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return callerCancellation.IsCancellationRequested
                ? new RuleRunResult.Cancelled() { UserScripts = audit } : Cancelled(context, audit);
        }
    }

    private async ValueTask<RuleRunResult?> RefusalAsync<T>(RuleRunContext context, RuleRunStageResult<T> result,
        CancellationToken token) where T : class
    {
        if (result.Outcome is RuleRunResult.Cancelled cancelled)
        {
            return Cancelled(context, cancelled.UserScripts);
        }
        await _adoption.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return result.Generation != context.Generation || !IsCurrent(context)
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
            if (!IsCurrent(context)) { return new RuleRunResult.Cancelled("rule.run.superseded"); }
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

    private bool IsCurrent(RuleRunContext context)
    {
        lock (_stateGate) { return _lifetime.Current.Revision == context.Generation; }
    }

    private RuleRunResult.Cancelled Cancelled(RuleRunContext context, RuleRunScriptAudit? audit)
    {
        return new(IsCurrent(context) ? "rule.run.cancelled" : "rule.run.superseded") { UserScripts = audit };
    }

    public void Dispose()
    {
        lock (_stateGate)
        {
            if (_lifetime.Disposed) { return; }
            _lifetime = _lifetime with { Disposed = true };
            // In-flight calls retain their result and retire the gate on exit.
            if (_lifetime.Running == 0) { _adoption.Dispose(); }
        }
    }
}
