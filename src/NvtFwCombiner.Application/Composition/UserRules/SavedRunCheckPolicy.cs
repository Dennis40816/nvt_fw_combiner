// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

internal sealed class SavedRunCheckPolicy : IRuleRunSavedCheckPolicy
{
    public CheckedRunRule Check(ExecutedRunRule executed, RuleRunSavedFacts facts,
        ImmutableArray<CompositionIssue> notices)
    {
        CompositionPlan plan = executed.Compilation.Plan;
        UserRuleResolvedLayout layout = new(plan.OutputSpaceId, plan.OutputInitialization.Capacity, facts.Sizes,
            [.. facts.Regions.Select(static region => new UserRuleRegion(region.Id, region.Location, region.Access))],
            [.. facts.Integrity.Select(static integrity => new UserRuleIntegrity(integrity.Id, Integrity(integrity.Kind), integrity.Coverage))]);
        HashSet<string> stepIds = plan.OrderedOperations.Select(static operation => operation.OperationId).ToHashSet(StringComparer.Ordinal);
        ImmutableArray<UserRuleStepFacts> scripts = UserRuleCheckClassifier.ScriptFacts(executed.UserScripts, plan.OutputSpaceId, stepIds);
        bool generalMerge = executed.Compilation.Admission.Authority.Preparation.ExperienceId == ExperienceIds.GeneralMerge;
        UserRuleCheckRequest request = new(layout,
            [.. scripts.Where(static step => step.ScriptInputSlot is not null),
                .. plan.OrderedOperations.Select(operation => StepFacts(operation, executed)),
                .. scripts.Where(static step => step.ScriptInputSlot is null)],
            RequestedOutputLength: plan.OutputInitialization.Capacity,
            DpVersion: facts.RequiresDpVersion ? UserRuleDpVersionStatus.Unreadable : UserRuleDpVersionStatus.NotApplicable,
            FinalOutputLength: executed.Execution.OutputBytes.Length,
            CheckDeclaredOutputLength: !generalMerge);
        UserRuleCheckResult checks = UserRuleCheckClassifier.Classify(request);
        CompositionIssue? failure = checks.CanProduceOutput ? null
            : ((CompositionIssueUserRuleDetail)checks.Failures[0].Detail).Issue;
        Dictionary<string, byte[]> inputs = executed.Compilation.Admission.Bound.Inputs.ToDictionary(
            static pair => pair.Key, static pair => pair.Value.Bytes.ToArray(), StringComparer.Ordinal);
        if (executed.ScriptInputs is { } scriptInputs)
        {
            inputs = scriptInputs.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray(), StringComparer.Ordinal);
        }
        List<CompositionIssue> explicitChecks = [];
        foreach (CompiledValidationRequirement requirement in executed.Compilation.Validations)
        {
            if (requirement is not CompiledUniformInputRangeValidation uniform)
            {
                CompositionIssue unsupported = new("rule.saved.check-not-supported", "The explicit saved check has no evaluator.", requirement.RuleId);
                failure ??= unsupported;
                explicitChecks.Add(unsupported);
                continue;
            }
            CompositionIssue? issue = CompiledInputLoadValidationEvaluator.Evaluate(inputs, uniform).Issue;
            if (issue is not null)
            {
                explicitChecks.Add(issue);
                if (uniform.Severity == CompiledValidationSeverity.Error) { failure ??= issue; }
            }
        }
        foreach (RuleRunIntegrityObservation observation in facts.FinalIntegrity)
        {
            if (FinalIntegrityIssue(observation) is { } issue)
            {
                explicitChecks.Add(issue);
                if (issue.Severity == CompositionIssueSeverity.Error) { failure ??= issue; }
            }
        }
        return new CheckedRunRule(executed, [.. notices, .. executed.Execution.Issues, .. explicitChecks,
            .. checks.Issues.Select(static issue => ((CompositionIssueUserRuleDetail)issue.Detail).Issue)])
        {
            Blocker = Blocker(failure, executed),
            CheckEvidence = checks.Issues,
        };
    }

    private static CompositionIssue? FinalIntegrityIssue(RuleRunIntegrityObservation observation)
    {
        bool invalid = !Enum.IsDefined(observation.Kind) || (observation.Kind == RuleRunIntegrityObservationKind.Calculated &&
            (observation.Stored.IsDefaultOrEmpty || observation.Calculated.IsDefaultOrEmpty || observation.FailureCode is not null));
        bool unsupported = observation.Kind == RuleRunIntegrityObservationKind.Unsupported || invalid;
        string? code = invalid ? "rule.saved.integrity-observation-invalid" : observation.Kind switch
        {
            RuleRunIntegrityObservationKind.Calculated => observation.Stored.AsSpan().SequenceEqual(observation.Calculated.AsSpan())
                ? null : "rule.saved.integrity-mismatch",
            RuleRunIntegrityObservationKind.Unreadable => observation.FailureCode ?? "rule.saved.integrity-unreadable",
            RuleRunIntegrityObservationKind.Unsupported => observation.FailureCode ?? "rule.saved.integrity-unsupported",
            _ => "rule.saved.integrity-observation-invalid",
        };
        return code is null ? null : new CompositionIssue(code,
            "The final image integrity check failed or could not be evaluated.", observation.Id,
            unsupported ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning);
    }

    private static RuleRunResult.Blocked? Blocker(CompositionIssue? issue, ExecutedRunRule executed)
    {
        return issue is null ? null : new RuleRunResult.Blocked(issue.Code,
            issue.OperationId ?? executed.Compilation.Admission.Bound.Rule.Id);
    }

    private static UserRuleStepFacts StepFacts(CompositionOperation operation, ExecutedRunRule executed)
    {
        CompiledRunRule compilation = executed.Compilation;
        AddressSpace? source = compilation.Plan.AddressSpaces.FirstOrDefault(space => space.AddressSpaceId == operation.SourceSpaceId);
        long? length = source is null ? null : source.Mutability == AddressSpaceMutability.Immutable
            ? executed.ScriptInputs is { } inputs && inputs.TryGetValue(source.AddressSpaceId, out ReadOnlyMemory<byte> bytes)
                ? bytes.Length : compilation.Admission.Bound.Inputs.GetValueOrDefault(source.AddressSpaceId)?.Stamp.AcceptedLength
            : source.Length;
        return new UserRuleStepFacts(operation.OperationId)
        {
            Writes = [new FirmwareAddressedRange(operation.TargetSpaceId, operation.TargetRange)],
            Reads = operation.SourceRange is { } range && source is not null
                ? [new UserRuleRead(source.AddressSpaceId, new FirmwareAddressedRange(source.AddressSpaceId, range), length, source.InputPaddingByte)] : [],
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
}
