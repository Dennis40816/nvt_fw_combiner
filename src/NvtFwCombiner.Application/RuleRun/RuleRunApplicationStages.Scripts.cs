// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunApplicationStages
{
    private async ValueTask<RuleRunStageResult<ExecutedRunRule>> ExecuteScriptsAsync(RuleRunContext context,
        CompiledRunRule compiled, RuleRunScripts declarations, CancellationToken token)
    {
        if (scripts is null || source is not IRuleRunScriptSource builder)
        {
            return Block<ExecutedRunRule>(context, "rule.script.host-required", compiled.Admission.Bound.Rule.Id);
        }
        if (compiled.Plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor))
        {
            return Block<ExecutedRunRule>(context, "rule.processor.host-required", compiled.Admission.Bound.Rule.Id);
        }
        bool applicable = !declarations.Pre.IsEmpty || !declarations.Post.IsEmpty ||
            declarations.Global.Any(step => !declarations.SkippedGlobals.Contains(step.Script));
        if (applicable && builder.ReadFinalIntegrity(compiled.Admission.Authority.Preparation.Handle, ReadOnlyMemory<byte>.Empty)
            .FirstOrDefault(static check => check.Kind == RuleRunIntegrityObservationKind.Unsupported) is { } unsupported)
        {
            return Block<ExecutedRunRule>(context, unsupported.FailureCode ?? "rule.saved.integrity-unsupported", unsupported.Id);
        }
        string runId = CompositionRunIdentity.Create("rule", true, clock.GetUtcNow(),
            builder.CreateRunNonce());
        ImmutableDictionary<string, RuleRunSnapshot> originals = compiled.Admission.Bound.Inputs.ToImmutableDictionary(
            static pair => pair.Key, static pair => new RuleRunSnapshot(pair.Value.Path, pair.Value.Bytes, pair.Value.Stamp.Sha256), StringComparer.Ordinal);
        // Callback state belongs only to this invocation; the sequence calls it once and sequentially.
        CompiledRunRule activeCompilation = compiled;
        CompositionExecutionResult? mapping = null;
        ImmutableDictionary<string, ReadOnlyMemory<byte>>? mappedInputs = null;
        async ValueTask<UserScriptMappingResult> MapInputsAsync(IReadOnlyDictionary<string, ReadOnlyMemory<byte>> inputs, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            mappedInputs = inputs.ToImmutableDictionary(StringComparer.Ordinal);
            if (inputs.Any(pair => pair.Value.Length != originals[pair.Key].Bytes.Length))
            {
                RuleRunSourceResult<RuleRunLoweredPlan> lowered = await RecompileScriptInputsAsync(context, compiled, originals, inputs, cancellation).ConfigureAwait(false);
                if (lowered is not { IsFailure: false, Code: null, Value: { } rebound })
                {
                    return UserScriptMappingResult.Refused(lowered.Code ?? "rule.script.recompile-failed");
                }
                activeCompilation = compiled with
                {
                    Plan = rebound.Plan,
                    Fingerprint = CompiledComposition.FingerprintRulePlan(rebound.Plan),
                    Validations = rebound.Validations,
                };
            }
            mapping = await CompositionEngine.ExecuteAsync(activeCompilation.Plan,
                new CompositionExecutionInput(inputs.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray(), StringComparer.Ordinal)),
                null, cancellation).ConfigureAwait(false);
            return mapping.Status == CompositionExecutionStatus.Succeeded
                ? UserScriptMappingResult.Success(mapping.OutputBytes)
                : UserScriptMappingResult.Refused(ProjectExecutionFailure(mapping, compiled.Admission.Bound.Rule.Id).Code);
        }
        UserScriptSequenceRequest sequence = new(UserScriptRuleKind.User, ReadOnlyMemory<byte>.Empty,
            declarations.Pre, declarations.Post, declarations.Global, declarations.SkippedGlobals,
            null, invocation => builder.CreateScriptRequest(compiled.Admission.Authority.Preparation.Handle,
                activeCompilation.Plan, invocation, originals, runId),
            originals.ToDictionary(static pair => pair.Key, static pair => new ReadOnlyMemory<byte>([.. pair.Value.Bytes]), StringComparer.Ordinal),
            MapInputsAsync, context.Request.AllowedScriptHashes);
        UserScriptSequenceResult result = await scripts.RunAsync(sequence, token).ConfigureAwait(false);
        RuleRunScriptAudit audit = new([.. result.Audit]);
        return result.Code == UserScriptSequenceCode.ApprovalRequired
            ? RuleRunStageResult<ExecutedRunRule>.Stop(context, new RuleRunResult.ConfirmationRequired(
                [.. result.Audit.Where(step => step.Disposition == UserScriptSequenceDisposition.NotStarted &&
                    result.MissingApprovalHashes.Contains(step.Script.Sha256, StringComparer.Ordinal))
                    .Select(static step => new RuleRunConfirmation("rule.script.approval-required", step.Script.Name)
                    { Sha256 = step.Script.Sha256 }).Distinct()]))
            : result.Code == UserScriptSequenceCode.Cancelled
            ? RuleRunStageResult<ExecutedRunRule>.Stop(context, new RuleRunResult.Cancelled() { UserScripts = audit })
            : result.Code == UserScriptSequenceCode.Complete && mapping is not null
            ? Ok(context, new ExecutedRunRule(activeCompilation, CompositionExecutionResult.Succeeded(
                result.OutputBytes.ToArray(), mapping.Mutations, mapping.Issues))
            {
                UserScripts = audit,
                ScriptInputs = mappedInputs,
            })
            : RuleRunStageResult<ExecutedRunRule>.Stop(context, new RuleRunResult.Failed(
                result.MappingFailureCode ?? ScriptFailureCode(result.Code),
                result.FailedScript?.Name ?? result.Audit.FirstOrDefault(static step => step.Disposition == UserScriptSequenceDisposition.Failed)?.Script.Name ?? compiled.Admission.Bound.Rule.Id)
            {
                UserScripts = audit,
                StoreFailure = result.StoreFailure,
                ExclusiveMergeOverlap = mapping is { Status: CompositionExecutionStatus.Failed }
                    ? ProjectExecutionFailure(mapping, compiled.Admission.Bound.Rule.Id).ExclusiveMergeOverlap : null,
            });
    }

    private static string ScriptFailureCode(UserScriptSequenceCode code)
    {
        return code switch
        {
            UserScriptSequenceCode.Complete => "rule.script.invalid-result",
            UserScriptSequenceCode.ApprovalRequired => "rule.script.approval-required",
            UserScriptSequenceCode.LibraryFailure => "rule.script.library-failure",
            UserScriptSequenceCode.ApprovalStoreFailure => "rule.script.approval-store-failure",
            UserScriptSequenceCode.ScriptFailed => "rule.script.script-failed",
            UserScriptSequenceCode.MappingFailed => "rule.script.mapping-failed",
            UserScriptSequenceCode.Cancelled => "rule.script.cancelled",
            UserScriptSequenceCode.BuiltInScriptsForbidden => "rule.script.built-in-scripts-forbidden",
            UserScriptSequenceCode.InvalidStageRequest => "rule.script.invalid-stage-request",
            _ => "rule.script.invalid-result",
        };
    }

    private async ValueTask<RuleRunSourceResult<RuleRunLoweredPlan>> RecompileScriptInputsAsync(RuleRunContext context,
        CompiledRunRule compiled, ImmutableDictionary<string, RuleRunSnapshot> originals,
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>> inputs, CancellationToken token)
    {
        RuleRunSourceResult<RuleRunPreparation> preparation = await source.PrepareAsync(context.Request,
            ((SourceRunRule)compiled.Admission.Bound.Rule).Declaration,
            inputs.ToImmutableDictionary(static pair => pair.Key, pair => new RuleRunSnapshot(originals[pair.Key].Path,
                [.. pair.Value.Span], Convert.ToHexStringLower(SHA256.HashData(pair.Value.Span))), StringComparer.Ordinal),
            token).ConfigureAwait(false);
        return preparation is { IsFailure: false, Code: null, Value: { } prepared }
            ? await source.CompileAsync(prepared.Handle, token).ConfigureAwait(false)
            : new(null, preparation.Code ?? "rule.script.rebind-failed", preparation.Subject, preparation.IsFailure);
    }
}
