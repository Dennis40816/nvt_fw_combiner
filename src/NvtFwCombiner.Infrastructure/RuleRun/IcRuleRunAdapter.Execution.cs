// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public ValueTask<RuleRunStageResult<CompiledRunRule>> CompileAsync(RuleRunContext context, AdmittedRunRule admitted, CancellationToken token)
    {
        return BoundaryAsync(context, "compile", () =>
        {
            token.ThrowIfCancellationRequested();
            IcRunAuthority authority = (IcRunAuthority)admitted.Authority;
            if (authority.Selection.Layout.Integrity.FirstOrDefault(static item => item.Kind == "unknown") is { } unknown)
            {
                return ValueTask.FromResult(Block<CompiledRunRule>(context, "rule.integrity.unknown", unknown.Id));
            }
            if (authority.Runtime is null && authority.Selection.Plan.Pre.Concat(authority.Selection.Plan.Steps)
                .Concat(authority.Selection.Plan.Post).Any(static step => step.Kind == IcStepKind.Integrity))
            {
                return ValueTask.FromResult(Block<CompiledRunRule>(context, "rule.saved.processor-admission-required", admitted.Bound.Rule.Id));
            }
            IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, authority.Selection, authority.Compilation);
            if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
            {
                return ValueTask.FromResult(Block<CompiledRunRule>(context, "rule.compile." + failure.Error.Code.ToString(), failure.Error.Subject ?? admitted.Bound.Rule.Id));
            }
            IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
            if (authority.Runtime is { } runtime && (compiled.Naming.Template != runtime.Request.CompiledComposition.V2Details.OutputNamingRequirement.FileNameTemplate ||
                compiled.Naming.Locked == runtime.Request.CompiledComposition.V2Details.OutputNamingRequirement.AllowOverride))
            {
                return ValueTask.FromResult(Block<CompiledRunRule>(context, "rule.naming.contract-mismatch", compiled.Naming.Id));
            }
            string fingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan);
            if (authority.Runtime is { } current && fingerprint != CompiledComposition.FingerprintRulePlan(current.Request.CompiledComposition.Plan))
            {
                // The migration bridge can reuse current admission only for the
                // same executable contract, never a nearby map or processor plan.
                return ValueTask.FromResult(Block<CompiledRunRule>(context, "rule.compile.current-plan-mismatch", admitted.Bound.Rule.Id));
            }
            return ValueTask.FromResult(Ok(context, new CompiledRunRule(admitted, compiled.Plan,
                fingerprint)
            { Validations = compiled.Validations }));
        });
    }

    public ValueTask<RuleRunStageResult<ExecutedRunRule>> ExecuteAsync(RuleRunContext context, CompiledRunRule compiled, CancellationToken token)
    {
        return BoundaryAsync(context, "execute", async () =>
        {
            IcRunAuthority authority = (IcRunAuthority)compiled.Admission.Authority;
            InputArtifactBinding[] bindings = Bindings(compiled.Admission.Bound, authority);
            // Reuse the fixed-route whole-file identity owner. It reopens inputs
            // for identity only; execution continues to use the captured bytes.
            ImmutableArray<CompositionIssue> changes = await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(bindings, inspector, token).ConfigureAwait(false);
            if (!changes.IsEmpty)
            {
                return Block<ExecutedRunRule>(context, changes[0].Code, changes[0].OperationId ?? compiled.Admission.Bound.Rule.Id);
            }
            token.ThrowIfCancellationRequested();
            Dictionary<string, IReadOnlyList<ExternalProcessInvocation>> commands = new(StringComparer.Ordinal);
            CompositionExecutionResult execution;
            if (authority is { Runtime: { Processor: not null } runtime, Runner: { } runner, BuiltInInputs: { } inputs })
            {
                execution = await runner.ExecutePlanAsync(runtime.Request, inputs, commands,
                    new CompositionRunProgressPublisher(runtime.Request, false, null), token, compiled.Plan).ConfigureAwait(false);
            }
            else
            {
                if (compiled.Plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor))
                {
                    return Block<ExecutedRunRule>(context, "rule.processor.host-required", compiled.Admission.Bound.Rule.Id);
                }
                IReadOnlyDictionary<string, byte[]> bytes = authority.BuiltInInputs?.InputBytes ??
                    compiled.Admission.Bound.Inputs.ToDictionary(static pair => pair.Key, static pair => pair.Value.Bytes.ToArray(), StringComparer.Ordinal);
                execution = await CompositionEngine.ExecuteAsync(compiled.Plan, new CompositionExecutionInput(bytes), null, token).ConfigureAwait(false);
            }
            CompositionIssue? issue = execution.Issues.Count > 0 ? execution.Issues[0] : null;
            return execution.Status == CompositionExecutionStatus.Succeeded
                ? Ok(context, new ExecutedRunRule(compiled, execution) { Commands = commands.ToImmutableDictionary(StringComparer.Ordinal) })
                : RuleRunStageResult<ExecutedRunRule>.Stop(context, new RuleRunResult.Failed(
                    issue?.Code ?? "rule.execute.failed",
                    issue?.OperationId ?? compiled.Admission.Bound.Rule.Id));
        });
    }

    public ValueTask<RuleRunStageResult<CheckedRunRule>> CheckAsync(RuleRunContext context, ExecutedRunRule executed, CancellationToken token)
    {
        return BoundaryAsync(context, "check", () =>
        {
            token.ThrowIfCancellationRequested();
            IcRunAuthority authority = (IcRunAuthority)executed.Compilation.Admission.Authority;
            CheckedRunRule result = authority.Runtime is { } runtime && authority.BuiltInInputs is { } inputs
                ? RuleRunService.CheckBuiltIn(executed, runtime.Request, inputs) : CheckSaved(executed, authority);
            return ValueTask.FromResult(Ok(context, result));
        });
    }

    private static CheckedRunRule CheckSaved(ExecutedRunRule executed, IcRunAuthority authority)
    {
        IcLayout layout = authority.Selection.Layout;
        UserRuleResolvedLayout facts = new(executed.Compilation.Plan.OutputSpaceId,
            executed.Compilation.Plan.OutputInitialization.Capacity, authority.Selection.Ic.Sizes,
            [.. layout.Regions.Values.Where(static region => region.Origin == "map").Select(static region => new UserRuleRegion(region.Id,
                new FirmwareAddressedRange(region.Space, region.Range), Access(region.Access)))],
            [.. layout.Integrity.Select(static integrity => new UserRuleIntegrity(integrity.Id, Integrity(integrity.Kind),
                [.. integrity.ReadLocations.Select(static range => new FirmwareAddressedRange(range.Space, range.Range))]))]);
        UserRuleCheckRequest request = new(facts,
            [.. executed.Compilation.Plan.OrderedOperations.Select(operation => StepFacts(operation, executed.Compilation))],
            DpVersion: authority.Selection.Naming.Tokens.Any(static token => token.Formatter == "dpcmi-version")
                ? UserRuleDpVersionStatus.Unreadable : UserRuleDpVersionStatus.NotApplicable);
        ResolvedIcRunRule resolved = (ResolvedIcRunRule)executed.Compilation.Admission.Bound.Rule;
        return RuleRunService.CheckSaved(executed, request, resolved.Notices);
    }

    private static UserRuleStepFacts StepFacts(CompositionOperation operation, CompiledRunRule compilation)
    {
        AddressSpace? source = compilation.Plan.AddressSpaces.FirstOrDefault(space => space.AddressSpaceId == operation.SourceSpaceId);
        long? length = source is null ? null : source.Mutability == AddressSpaceMutability.Immutable
            ? compilation.Admission.Bound.Inputs.GetValueOrDefault(source.AddressSpaceId)?.Stamp.AcceptedLength : source.Length;
        return new UserRuleStepFacts(operation.OperationId)
        {
            Writes = [new FirmwareAddressedRange(operation.TargetSpaceId, operation.TargetRange)],
            Reads = operation.SourceRange is { } range && source is not null
                ? [new UserRuleRead(source.AddressSpaceId, new FirmwareAddressedRange(source.AddressSpaceId, range), length, source.InputPaddingByte)] : [],
        };
    }

    private static RegionAccessKind Access(string? access)
    {
        return access switch
        {
            "hidden" => RegionAccessKind.Hidden,
            "read-only" => RegionAccessKind.ReadOnly,
            "whole" => RegionAccessKind.Whole,
            "parts" => RegionAccessKind.Parts,
            "explicit" => RegionAccessKind.ExplicitRange,
            _ => throw new ArgumentException("An access declaration is required.", nameof(access)),
        };
    }

    private static UserRuleIntegrityKind Integrity(string? kind)
    {
        return kind switch
        {
            "none" => UserRuleIntegrityKind.None,
            "crc" => UserRuleIntegrityKind.Crc,
            "checksum" => UserRuleIntegrityKind.Checksum,
            _ => UserRuleIntegrityKind.Unknown,
        };
    }

    private static InputArtifactBinding[] Bindings(BoundRunRule bound, IcRunAuthority authority)
    {
        return authority.Runtime is { } runtime ? [.. runtime.Request.ArtifactBindings.Values]
            : [.. bound.Inputs.Select(static pair => new InputArtifactBinding(pair.Key, pair.Key, pair.Value.Path,
                acceptedContentStamp: pair.Value.Stamp))];
    }
}
