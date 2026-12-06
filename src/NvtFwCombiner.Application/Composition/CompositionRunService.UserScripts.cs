// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private async ValueTask<(CompositionExecutionResult Execution, CompositionExecutionResult? Mapping,
        CompositionUserScriptRunSummary? Summary)> ExecuteWithUserScriptsAsync(
        CompositionRunRequest request, BoundInputs inputs,
        IDictionary<string, IReadOnlyList<ExternalProcessInvocation>> commands,
        CompositionRunProgressPublisher progress, CancellationToken token)
    {
        UserScriptRunPreparationResult? preparation = null;
        CompositionExecutionResult? mapping = null;
        if (request.CompiledComposition.V2Details.ExperienceId != ExperienceIds.GeneralMerge ||
            request.CompiledComposition.V2Details.CompositionKind != CompositionKind.Merge)
        {
            return (RefuseScripts("composition.script.route-unsupported"), null, new(null, null));
        }
        if (_userScriptPreparation is null || _userScripts is null)
        {
            return (RefuseScripts("composition.script.host-required"), null, new(null, null));
        }
        try
        {
            UserScriptRunPreparationRequest intent = request.UserScriptRequest!;
            preparation = await _userScriptPreparation.PrepareRunAsync(new(intent.ExpectedRevision, intent.AllowedScriptHashes,
                request.UserScriptInputs.Select(static binding => binding.BindingId)), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (preparation is not UserScriptRunPreparationResult.Ready ready)
            {
                return (preparation is UserScriptRunPreparationResult.UnsupportedInput input
                    ? CompositionExecutionResult.Failed([new CompositionIssue("composition.script.input-binding-unsupported",
                        $"Input binding '{input.BindingId}' cannot be represented by the script input-slot protocol.", input.BindingId)])
                    : RefuseScripts("composition.script.preparation-required"), null, new(preparation, null));
            }
            if (ready.Preparation.Globals.IsEmpty) { return (await ExecutePlanAsync(request, inputs, commands, progress, token).ConfigureAwait(false), null, null); }

            // Invocation-local callback state is written once, sequentially, by the existing sequence.
            async ValueTask<UserScriptMappingResult> MapAsync(ReadOnlyMemory<byte> unused, CancellationToken cancellation)
            {
                preparation = await _userScriptPreparation.PrepareRunAsync(
                    new(ready.Preparation.Revision, intent.AllowedScriptHashes), cancellation).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                if (preparation is not UserScriptRunPreparationResult.Ready)
                {
                    return UserScriptMappingResult.Refused("composition.script.settings-changed");
                }
                mapping = await ExecutePlanAsync(request, inputs, commands, progress, cancellation).ConfigureAwait(false);
                return mapping.Status == CompositionExecutionStatus.Succeeded
                    ? UserScriptMappingResult.Success(mapping.OutputBytes)
                    : UserScriptMappingResult.Refused("composition.script.mapping-failed");
            }

            UserScriptSequenceRequest sequence = new(UserScriptRuleKind.User, ReadOnlyMemory<byte>.Empty,
                [], [], ready.Preparation.Globals, [], MapAsync,
                invocation => CreateGlobalScriptRequest(request, inputs, invocation, ready.Preparation.Revision),
                allowedScriptHashes: intent.AllowedScriptHashes);
            UserScriptSequenceResult result = await _userScripts.RunAsync(sequence, token).ConfigureAwait(false);
            CompositionExecutionResult execution = result.Code == UserScriptSequenceCode.Complete && mapping is not null
                ? CompositionExecutionResult.Succeeded(result.OutputBytes.ToArray(), mapping.Mutations, mapping.Issues)
                : CompositionExecutionResult.Failed([.. mapping?.Issues ?? [],
                    new CompositionIssue(result.MappingFailureCode ?? "composition.script.sequence-refused",
                        "Global scripts did not complete; no output was published.")]);
            return (execution, mapping, new(preparation, result));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return (RefuseScripts("composition.script.cancelled"), mapping,
                new(preparation, new(UserScriptSequenceCode.Cancelled, ReadOnlyMemory<byte>.Empty, [])));
        }
    }

    private static CompositionExecutionResult RefuseScripts(string code)
    {
        return CompositionExecutionResult.Failed([new CompositionIssue(code,
            "Global scripts require an admitted Customized Merge run and current settings consent.")]);
    }

    private static UserScriptRequest CreateGlobalScriptRequest(CompositionRunRequest request, BoundInputs inputs,
        UserScriptSequenceInvocation invocation, long revision)
    {
        CompositionPlan plan = request.CompiledComposition.Plan;
        long length = invocation.WorkBytes.Length;
        // Compiled writes grant logical work access; resizing adds no access or physical region facts.
        UserScriptRange[] writable = [.. plan.OrderedOperations
            .Where(operation => operation.TargetSpaceId == plan.OutputSpaceId)
            .SelectMany(static operation => operation.DeclaredWriteRanges)
            .Where(range => range.Start < length)
            .Select(range => new UserScriptRange("work", range.Start, Math.Min(range.EndExclusive, length)))
            .Distinct()];
        return new(request.RunId, request.CompiledComposition.V2Details.Provenance.Context.MemberId,
            new(ExperienceIds.GeneralMerge, request.OutputFileName), invocation.StepNumber, invocation.Phase,
            invocation.Step.Parameters, invocation.Step.Script, invocation.Step.Language, invocation.ScriptBytes,
            invocation.WorkBytes, [], [], request.UserScriptInputs
                .OrderBy(static binding => binding.BindingId, StringComparer.Ordinal)
                .Select(binding => new UserScriptInput(binding.BindingId, inputs.InputBytes[binding.AddressSpaceId])),
            writable, invocation.Step.TimeoutSeconds, invocation.AllowedScriptHashes, revision);
    }
}
