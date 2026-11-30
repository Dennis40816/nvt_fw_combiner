// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunApplicationStages
{
    public ValueTask<RuleRunStageResult<ExecutedRunRule>> ExecuteAsync(RuleRunContext context, CompiledRunRule compiled, CancellationToken token)
    {
        return BoundaryAsync(context, "execute", async () =>
        {
            RuleRunAdmissionState authority = compiled.Admission.Authority;
            ImmutableArray<CompositionIssue> changes = await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(
                Bindings(compiled.Admission.Bound, authority), inspector, token).ConfigureAwait(false);
            if (!changes.IsEmpty)
            {
                return Block<ExecutedRunRule>(context, changes[0].Code, changes[0].OperationId ?? compiled.Admission.Bound.Rule.Id);
            }
            token.ThrowIfCancellationRequested();
            if (((SourceRunRule)compiled.Admission.Bound.Rule).Declaration.IsSaved &&
                authority.Preparation.Scripts is { } scriptPlan &&
                (!scriptPlan.Pre.IsEmpty || !scriptPlan.Post.IsEmpty || !scriptPlan.Global.IsEmpty))
            {
                return await ExecuteScriptsAsync(context, compiled, scriptPlan, token).ConfigureAwait(false);
            }
            Dictionary<string, IReadOnlyList<ExternalProcessInvocation>> commands = new(StringComparer.Ordinal);
            CompositionExecutionResult execution;
            if (authority is { Preparation.HostAdmission: { Processor: not null } host, Runner: { } runner, Inputs: { } inputs })
            {
                execution = await runner.Execute(host.Request, inputs, commands,
                    new CompositionRunProgressPublisher(host.Request, false, null), token, compiled.Plan).ConfigureAwait(false);
            }
            else
            {
                if (compiled.Plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor))
                {
                    return Block<ExecutedRunRule>(context, "rule.processor.host-required", compiled.Admission.Bound.Rule.Id);
                }
                IReadOnlyDictionary<string, byte[]> bytes = authority.Inputs?.InputBytes ??
                    compiled.Admission.Bound.Inputs.ToDictionary(static pair => pair.Key, static pair => pair.Value.Bytes.ToArray(), StringComparer.Ordinal);
                execution = await CompositionEngine.ExecuteAsync(compiled.Plan, new CompositionExecutionInput(bytes), null, token).ConfigureAwait(false);
            }
            CompositionIssue? issue = execution.Issues.Count > 0 ? execution.Issues[0] : null;
            return execution.Status == CompositionExecutionStatus.Succeeded
                ? Ok(context, new ExecutedRunRule(compiled, execution) { Commands = commands.ToImmutableDictionary(StringComparer.Ordinal) })
                : RuleRunStageResult<ExecutedRunRule>.Stop(context, new RuleRunResult.Failed(
                    issue?.Code ?? "rule.execute.failed", issue?.OperationId ?? compiled.Admission.Bound.Rule.Id));
        });
    }

    public ValueTask<RuleRunStageResult<CheckedRunRule>> CheckAsync(RuleRunContext context, ExecutedRunRule executed, CancellationToken token)
    {
        return BoundaryAsync(context, "check", async () =>
        {
            token.ThrowIfCancellationRequested();
            RuleRunAdmissionState authority = executed.Compilation.Admission.Authority;
            RuleRunDeclaration rule = ((SourceRunRule)executed.Compilation.Admission.Bound.Rule).Declaration;
            if (!rule.IsSaved)
            {
                return authority is { Runner: { } runner, Inputs: { } inputs, Preparation.HostAdmission: { } host }
                    ? Ok(context, runner.Check(executed, host.Request, inputs))
                    : Block<CheckedRunRule>(context, "rule.builtin.admission-required", rule.Id);
            }
            RuleRunSourceResult<RuleRunSavedFacts> result = await source.ReadSavedFactsAsync(authority.Preparation.Handle, token).ConfigureAwait(false);
            if (result is not { IsFailure: false, Code: null, Value: { } facts })
            {
                return Stop<CheckedRunRule, RuleRunSavedFacts>(context, result);
            }
            if (executed.UserScripts is { ProcessedByUserScript: true } && source is IRuleRunScriptSource scriptSource)
            {
                facts = facts with { FinalIntegrity = scriptSource.ReadFinalIntegrity(authority.Preparation.Handle, executed.Execution.OutputBytes) };
            }
            return Ok(context, savedChecks.Check(executed, facts, rule.Notices));
        });
    }
}
