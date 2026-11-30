// Copyright (c) 2026. All rights reserved.

using System.Collections.Frozen;

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Pure user-rule orchestration over the library, approval and existing staged-host ports.</summary>
public sealed class UserScriptSequence
{
    private readonly IUserScriptHost _host;
    private readonly IUserScriptLibrary _library;
    private readonly IUserScriptApprovalRepository _approvals;

    /// <summary>Reuses the staged host; this type never starts a process or publishes output.</summary>
    public UserScriptSequence(IUserScriptHost host, IUserScriptLibrary library, IUserScriptApprovalRepository approvals)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(approvals);
        _host = host;
        _library = library;
        _approvals = approvals;
    }

    // Preparation seam only: delete the unselected-route guard when the user-rule adapter is
    // integrated with accepted ADR 0086 policy amendments and executable built-in exclusion tests.
    /// <summary>Verifies every applicable source/approval before pre, mapping, post and global stages.</summary>
    public async ValueTask<UserScriptSequenceResult> RunAsync(UserScriptSequenceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PlannedStep[] plan = CreatePlan(request);
        // Invocation-local state is mutated sequentially only by this invocation.
        List<UserScriptSequenceAudit> audit = [.. plan.Select(step => new UserScriptSequenceAudit(
            step.Step, step.Phase, step.Number, step.Disposition))];
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (request.RuleKind == UserScriptRuleKind.BuiltIn && (request.Pre.Count > 0 || request.Post.Count > 0))
            {
                return Finish(UserScriptSequenceCode.BuiltInScriptsForbidden, audit);
            }

            if (request.InputSlots is { } inputs && request.Pre.Any(step =>
                step.InputSlot is not { } slot || !inputs.ContainsKey(slot)))
            {
                return Finish(UserScriptSequenceCode.InvalidStageRequest, audit);
            }
            if (request.Post.Concat(request.RuleKind == UserScriptRuleKind.User ? request.Global : [])
                .Any(static step => step.InputSlot is not null))
            {
                return Finish(UserScriptSequenceCode.InvalidStageRequest, audit);
            }

            Dictionary<UserScriptIdentity, ReadOnlyMemory<byte>> sources = [];
            UserScriptSequenceResult? refusal = await PrepareAsync(request, plan, sources, audit, cancellationToken).ConfigureAwait(false);
            if (refusal is not null)
            {
                return refusal;
            }

            Dictionary<string, ReadOnlyMemory<byte>>? slots = request.InputSlots?.ToDictionary(StringComparer.Ordinal);
            StageResult pre = await RunPhaseAsync(UserScriptPhase.Pre, request.InitialBytes, request, plan, sources,
                audit, cancellationToken, slots).ConfigureAwait(false);
            if (pre.Code is { } preFailure)
            {
                return Finish(preFailure, audit);
            }

            cancellationToken.ThrowIfCancellationRequested();
            UserScriptMappingResult mapped;
            try
            {
                mapped = request.MapInputsAsync is { } mapInputs
                    ? await mapInputs(slots!.ToFrozenDictionary(StringComparer.Ordinal), cancellationToken).ConfigureAwait(false)
                    : await request.MapAsync!(pre.Bytes, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
            {
                // Match the RuleRun boundary's supported port failures while retaining completed script evidence.
                return new(UserScriptSequenceCode.MappingFailed, ReadOnlyMemory<byte>.Empty, audit,
                    mappingFailureCode: "rule.execute.failed");
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (mapped.FailureCode is { } mappingFailure)
            {
                return new(UserScriptSequenceCode.MappingFailed, ReadOnlyMemory<byte>.Empty, audit, mappingFailureCode: mappingFailure);
            }

            StageResult post = await RunPhaseAsync(UserScriptPhase.Post, mapped.Bytes, request, plan, sources,
                audit, cancellationToken).ConfigureAwait(false);
            if (post.Code is { } postFailure)
            {
                return Finish(postFailure, audit);
            }

            StageResult global = await RunPhaseAsync(UserScriptPhase.Global, post.Bytes, request, plan, sources,
                audit, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return global.Code is { } globalFailure
                ? Finish(globalFailure, audit)
                : new(UserScriptSequenceCode.Complete, global.Bytes, audit);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Finish(UserScriptSequenceCode.Cancelled, audit);
        }
    }

    private async ValueTask<UserScriptSequenceResult?> PrepareAsync(UserScriptSequenceRequest request, PlannedStep[] plan,
        Dictionary<UserScriptIdentity, ReadOnlyMemory<byte>> sources, List<UserScriptSequenceAudit> audit,
        CancellationToken cancellationToken)
    {
        List<string> missing = [];
        HashSet<string> checkedHashes = new(StringComparer.Ordinal);
        foreach (PlannedStep step in plan.Where(step => step.Disposition == UserScriptSequenceDisposition.NotStarted))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!sources.ContainsKey(step.Step.Script))
            {
                UserScriptLibraryResult source = await _library.ReadAsync(step.Step.Script, cancellationToken).ConfigureAwait(false);
                if (source.Failure is { } failure)
                {
                    return new(UserScriptSequenceCode.LibraryFailure, ReadOnlyMemory<byte>.Empty, audit,
                        storeFailure: failure, failedScript: step.Step.Script);
                }

                if (source.Identity != step.Step.Script)
                {
                    return new(UserScriptSequenceCode.LibraryFailure, ReadOnlyMemory<byte>.Empty, audit,
                        storeFailure: UserScriptStoreFailure.HashMismatch, failedScript: step.Step.Script);
                }

                sources.Add(step.Step.Script, source.Bytes.ToArray());
            }

            string hash = step.Step.Script.Sha256;
            if (!checkedHashes.Add(hash) || request.AllowedScriptHashes.Contains(hash))
            {
                continue;
            }

            UserScriptApprovalResult approval = await _approvals.ReadApprovalAsync(hash, cancellationToken).ConfigureAwait(false);
            if (approval.Failure is { } approvalFailure)
            {
                return new(UserScriptSequenceCode.ApprovalStoreFailure, ReadOnlyMemory<byte>.Empty, audit,
                    storeFailure: approvalFailure, failedScript: step.Step.Script);
            }

            if (!approval.Approved)
            {
                missing.Add(hash);
            }
        }

        return missing.Count == 0 ? null : new(UserScriptSequenceCode.ApprovalRequired, ReadOnlyMemory<byte>.Empty, audit, missing);
    }

    private async ValueTask<StageResult> RunPhaseAsync(UserScriptPhase phase, ReadOnlyMemory<byte> initialBytes,
        UserScriptSequenceRequest sequence, PlannedStep[] plan,
        Dictionary<UserScriptIdentity, ReadOnlyMemory<byte>> sources, List<UserScriptSequenceAudit> audit,
        CancellationToken cancellationToken, Dictionary<string, ReadOnlyMemory<byte>>? slots = null)
    {
        ReadOnlyMemory<byte> current = initialBytes;
        foreach (PlannedStep step in plan.Where(step => step.Phase == phase &&
            step.Disposition == UserScriptSequenceDisposition.NotStarted))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (phase == UserScriptPhase.Pre && slots is not null)
            {
                if (step.Step.InputSlot is not { } slot || !slots.TryGetValue(slot, out current))
                {
                    return new(ReadOnlyMemory<byte>.Empty, UserScriptSequenceCode.InvalidStageRequest);
                }
            }
            UserScriptSequenceInvocation invocation = new(step.Step, phase, step.Number, sources[step.Step.Script], current)
            {
                AllowedScriptHashes = sequence.AllowedScriptHashes,
            };
            UserScriptRequest request;
            try
            {
                request = sequence.CreateRequest(invocation);
            }
            catch (ArgumentException)
            {
                return new(ReadOnlyMemory<byte>.Empty, UserScriptSequenceCode.InvalidStageRequest);
            }

            if (!Matches(request, invocation))
            {
                return new(ReadOnlyMemory<byte>.Empty, UserScriptSequenceCode.InvalidStageRequest);
            }

            UserScriptOutcome outcome;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                outcome = await _host.RunUserScriptAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                audit[step.Number] = new(step.Step, phase, step.Number, UserScriptSequenceDisposition.Cancelled);
                throw;
            }

            bool usable = outcome.Kind == UserScriptOutcomeKind.Usable;
            audit[step.Number] = new(step.Step, phase, step.Number,
                usable ? UserScriptSequenceDisposition.Ran : UserScriptSequenceDisposition.Failed, outcome);
            cancellationToken.ThrowIfCancellationRequested();
            if (!usable)
            {
                // A concurrent revocation can still make the host refuse after aggregate preflight.
                return new(ReadOnlyMemory<byte>.Empty, UserScriptSequenceCode.ScriptFailed);
            }

            current = outcome.OutputBytes;
            if (phase == UserScriptPhase.Pre && slots is not null)
            {
                slots[step.Step.InputSlot!] = current;
            }
        }

        return new(current, null);
    }

    private static bool Matches(UserScriptRequest? request, UserScriptSequenceInvocation invocation)
    {
        return request is not null && request.Script == invocation.Step.Script && request.Phase == invocation.Phase &&
            request.StepNumber == invocation.StepNumber && request.Language == invocation.Step.Language &&
            request.TimeoutSeconds == invocation.Step.TimeoutSeconds &&
            string.Equals(request.Parameters.GetRawText(), invocation.Step.Parameters.GetRawText(), StringComparison.Ordinal) &&
            request.ScriptBytes.Span.SequenceEqual(invocation.ScriptBytes.Span) &&
            request.WorkBytes.Span.SequenceEqual(invocation.WorkBytes.Span);
    }

    private static PlannedStep[] CreatePlan(UserScriptSequenceRequest request)
    {
        List<PlannedStep> plan = [];
        foreach (UserScriptSequenceStep step in request.Pre)
        {
            plan.Add(new(step, UserScriptPhase.Pre, plan.Count, UserScriptSequenceDisposition.NotStarted));
        }

        foreach (UserScriptSequenceStep step in request.Post)
        {
            plan.Add(new(step, UserScriptPhase.Post, plan.Count, UserScriptSequenceDisposition.NotStarted));
        }

        foreach (UserScriptSequenceStep step in request.Global)
        {
            UserScriptSequenceDisposition disposition = request.RuleKind == UserScriptRuleKind.BuiltIn
                ? UserScriptSequenceDisposition.NotApplicable
                : request.SkippedGlobalScripts.Contains(step.Script)
                    ? UserScriptSequenceDisposition.SkippedByRule
                    : UserScriptSequenceDisposition.NotStarted;
            plan.Add(new(step, UserScriptPhase.Global, plan.Count, disposition));
        }

        return [.. plan];
    }

    private static UserScriptSequenceResult Finish(UserScriptSequenceCode code, List<UserScriptSequenceAudit> audit)
    {
        return new(code, ReadOnlyMemory<byte>.Empty, audit);
    }

    private sealed record PlannedStep(UserScriptSequenceStep Step, UserScriptPhase Phase, int Number,
        UserScriptSequenceDisposition Disposition);
    private sealed record StageResult(ReadOnlyMemory<byte> Bytes, UserScriptSequenceCode? Code);
}
