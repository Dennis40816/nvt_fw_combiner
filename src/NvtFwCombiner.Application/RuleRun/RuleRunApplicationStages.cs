// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed record SourceRunRule(RuleRunDeclaration Declaration) : ResolvedRunRule(Declaration.Id);
internal sealed record RuleRunAdmissionState(RuleRunPreparation Preparation,
    CompositionRuleRunBridge? Runner, BoundInputs? Inputs);

internal interface IRuleRunSavedCheckPolicy
{
    CheckedRunRule Check(ExecutedRunRule executed, RuleRunSavedFacts facts, ImmutableArray<CompositionIssue> notices);
}

internal sealed partial class RuleRunApplicationStages(
    IRuleRunSource source, ISelectedFileContentInspector inspector,
    ICompositionExecutionDestinationProvider destinations, TimeProvider clock,
    IRuleRunSavedCheckPolicy savedChecks, UserScriptSequence? scripts = null) : IRuleRunStages
{
    public ValueTask<RuleRunStageResult<ResolvedRunRule>> ResolveAsync(RuleRunContext context, CancellationToken token)
    {
        return BoundaryAsync(context, "resolve", async () =>
        {
            RuleRunSourceResult<RuleRunDeclaration> result = await source.ResolveAsync(context.Request, token).ConfigureAwait(false);
            return result is { IsFailure: false, Code: null, Value: { } rule } ? Ok<ResolvedRunRule>(context, new SourceRunRule(rule)) : Stop<ResolvedRunRule, RuleRunDeclaration>(context, result);
        });
    }

    public ValueTask<RuleRunStageResult<BoundRunRule>> BindAsync(RuleRunContext context, ResolvedRunRule rule, CancellationToken token)
    {
        return BoundaryAsync(context, "bind", async () =>
        {
            RuleRunSourceResult<ImmutableDictionary<string, RuleRunSnapshot>> result = await source.BindAsync(
                context.Request, ((SourceRunRule)rule).Declaration, token).ConfigureAwait(false);
            return result is { IsFailure: false, Code: null, Value: { } inputs } ? Ok(context, new BoundRunRule(rule, inputs.ToImmutableDictionary(
                static pair => pair.Key, static pair => new RuleRunInput(pair.Value.Path, pair.Value.Bytes,
                    new FileStamp(pair.Value.Bytes.Length, pair.Value.Sha256)), StringComparer.Ordinal)))
                : Stop<BoundRunRule, ImmutableDictionary<string, RuleRunSnapshot>>(context, result);
        });
    }

    public ValueTask<RuleRunStageResult<AdmittedRunRule>> AdmitAsync(RuleRunContext context, BoundRunRule bound, CancellationToken token)
    {
        return BoundaryAsync(context, "admission", async () =>
        {
            RuleRunDeclaration rule = ((SourceRunRule)bound.Rule).Declaration;
            RuleRunSourceResult<RuleRunPreparation> result = await source.PrepareAsync(context.Request, rule,
                bound.Inputs.ToImmutableDictionary(static pair => pair.Key,
                    static pair => new RuleRunSnapshot(pair.Value.Path, pair.Value.Bytes, pair.Value.Stamp.Sha256), StringComparer.Ordinal), token).ConfigureAwait(false);
            if (result is not { IsFailure: false, Code: null, Value: { } preparation }) { return Stop<AdmittedRunRule, RuleRunPreparation>(context, result); }
            if (!rule.IsSaved && preparation.HostAdmission is null)
            {
                return Block<AdmittedRunRule>(context, "rule.builtin.admission-required", rule.Id);
            }
            CompositionRuleRunBridge? runner = null;
            BoundInputs? inputs = null;
            if (preparation.HostAdmission is { } host)
            {
                RuleRunResult.Blocked? mismatch = ValidateRuntimeInputs(context, preparation, bound, host);
                if (mismatch is not null) { return RuleRunStageResult<AdmittedRunRule>.Stop(context, mismatch); }
                Dictionary<string, byte[]> artifacts = preparation.Slots.Select(slot => KeyValuePair.Create(
                    host.Request.ArtifactBindings[slot.BindingId].ArtifactId, bound.Inputs[slot.SlotId].Bytes.ToArray()))
                    .GroupBy(static pair => pair.Key, StringComparer.Ordinal).ToDictionary(static group => group.Key,
                        static group => group.First().Value, StringComparer.Ordinal);
                runner = new CompositionRunService(AcceptedSessionCompositionExecution.CreateRuleSnapshotReader(artifacts),
                    new RuleClock(clock), null, host.Processor).ForRuleRun();
                inputs = await runner.ReadInputs(host.Request, token).ConfigureAwait(false);
                if (inputs.Issues.FirstOrDefault(static issue => issue.Severity == CompositionIssueSeverity.Error) is { } issue)
                {
                    return Block<AdmittedRunRule>(context, issue.Code, issue.OperationId ?? rule.Id);
                }
            }
            return Ok(context, new AdmittedRunRule(bound, new RuleRunAdmissionState(preparation, runner, inputs),
                preparation.HostAdmission?.Confirmations ?? []));
        });
    }

    public ValueTask<RuleRunStageResult<CompiledRunRule>> CompileAsync(RuleRunContext context, AdmittedRunRule admitted, CancellationToken token)
    {
        return BoundaryAsync(context, "compile", async () =>
        {
            RuleRunPreparation preparation = admitted.Authority.Preparation;
            if (UnknownIntegrityBlocker(preparation, ((SourceRunRule)admitted.Bound.Rule).Declaration.IsSaved) is { } unknown)
            {
                return RuleRunStageResult<CompiledRunRule>.Stop(context, unknown);
            }
            if (preparation.HostAdmission is null && preparation.HasIntegritySteps)
            {
                return Block<CompiledRunRule>(context, "rule.saved.processor-admission-required", admitted.Bound.Rule.Id);
            }
            RuleRunSourceResult<RuleRunLoweredPlan> result = await source.CompileAsync(preparation.Handle, token).ConfigureAwait(false);
            if (result is not { IsFailure: false, Code: null, Value: { } compiled }) { return Stop<CompiledRunRule, RuleRunLoweredPlan>(context, result); }
            if (preparation.HostAdmission is { } host &&
                (preparation.Naming.Template != host.Request.CompiledComposition.V2Details.OutputNamingRequirement.FileNameTemplate ||
                 preparation.Naming.Locked == host.Request.CompiledComposition.V2Details.OutputNamingRequirement.AllowOverride))
            {
                return Block<CompiledRunRule>(context, "rule.naming.contract-mismatch", preparation.Naming.Id);
            }
            string fingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan);
            return preparation.HostAdmission is { } current &&
                fingerprint != CompiledComposition.FingerprintRulePlan(current.Request.CompiledComposition.Plan)
                ? Block<CompiledRunRule>(context, "rule.compile.current-plan-mismatch", admitted.Bound.Rule.Id)
                : Ok(context, new CompiledRunRule(admitted, compiled.Plan, fingerprint)
                {
                    Validations = compiled.Validations,
                });
        });
    }

    // A built-in rule with an accepted host plan may keep an unknown integrity declaration,
    // because the fingerprint gate below admits only that same plan. Every other rule stops here.
    // Delete this exception when the IC files declare that the rule preserves the original value.
    private static RuleRunResult.Blocked? UnknownIntegrityBlocker(RuleRunPreparation preparation, bool isSaved)
    {
        return preparation.UnknownIntegrityId is { } id && (isSaved || preparation.HostAdmission is null)
            ? new RuleRunResult.Blocked("rule.integrity.unknown", id) : null;
    }

    private static RuleRunResult.Blocked? ValidateRuntimeInputs(RuleRunContext context, RuleRunPreparation preparation,
        BoundRunRule bound, RuleRunHostAdmission host)
    {
        CompiledComposition current = host.Request.CompiledComposition;
        if (context.Request.Rule is not RuleReference.BuiltIn reference ||
            current.V2Details.Provenance.Context.MemberId != reference.IcId || current.V2Details.ExperienceId != preparation.ExperienceId ||
            host.BindingId != preparation.BindingId || host.LayoutId != preparation.LayoutId)
        {
            return new RuleRunResult.Blocked("rule.admission.route-mismatch", bound.Rule.Id);
        }
        if (preparation.IcCount is { } count && current.V2Details.Provenance.Context is IPhysicalCompilationContext map &&
            (map.TopologySelection is { } topology ? count != topology.ChipCount : current.V2Details.Provenance.IcIdentity is not null))
        {
            return new RuleRunResult.Blocked("rule.admission.topology-mismatch", bound.Rule.Id);
        }
        foreach (RuleRunSlot slot in preparation.Slots)
        {
            if (!bound.Inputs.TryGetValue(slot.SlotId, out RuleRunInput? snapshot) || snapshot.Bytes.Length != slot.Length ||
                !host.Request.ArtifactBindings.TryGetValue(slot.BindingId, out InputArtifactBinding? binding) ||
                binding.AcceptedContentStamp != snapshot.Stamp ||
                !string.Equals(Path.GetFullPath(binding.ArtifactId), snapshot.Path, StringComparison.OrdinalIgnoreCase))
            {
                return new RuleRunResult.Blocked("rule.admission.input-mismatch", slot.SlotId);
            }
        }
        return null;
    }

    private static RuleRunStageResult<T> Ok<T>(RuleRunContext context, T value) where T : class
    {
        return RuleRunStageResult<T>.Success(context, value);
    }

    private static RuleRunStageResult<T> Block<T>(RuleRunContext context, string code, string subject) where T : class
    {
        return RuleRunStageResult<T>.Stop(context, new RuleRunResult.Blocked(code, subject));
    }

    private static RuleRunStageResult<T> Stop<T, TSource>(RuleRunContext context, RuleRunSourceResult<TSource> result)
        where T : class where TSource : class
    {
        string code = result.Code ?? "rule.stage.invalid-result";
        string subject = result.Subject ?? typeof(TSource).Name;
        return RuleRunStageResult<T>.Stop(context, (result.IsFailure || result.Code is null)
            ? new RuleRunResult.Failed(code, subject) : new RuleRunResult.Blocked(code, subject));
    }

    private static InputArtifactBinding[] Bindings(BoundRunRule bound, RuleRunAdmissionState authority)
    {
        return authority.Preparation.HostAdmission is { } host ? [.. host.Request.ArtifactBindings.Values]
            : [.. bound.Inputs.Select(static pair => new InputArtifactBinding(pair.Key, pair.Key, pair.Value.Path,
                acceptedContentStamp: pair.Value.Stamp))];
    }

    private sealed class RuleClock(TimeProvider time) : ISystemClock
    {
        public DateTimeOffset UtcNow => time.GetUtcNow();

        public DateTimeOffset ToLocalTime(DateTimeOffset instant)
        {
            return TimeZoneInfo.ConvertTime(instant, time.LocalTimeZone);
        }
    }
}
