// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcPublishedRouteAdmission
{
    private static IcPublishedStaticTrace? ReadStaticTrace(YamlNode profile)
    {
        if (Optional(profile, "static-trace") is not { } node)
        {
            return null;
        }
        IcPublishedStaticTrace trace = new(
            [.. Items(node, "operations").Select(operation => new IcPublishedOperationTrace(
                Text(operation, "operation-id"), checked((int)Integer(Required(operation, "sequence"))), Text(operation, "reason"))
                {
                    Layouts = Strings(operation, "layouts"),
                })],
            [.. Items(node, "validations").Select(validation => new IcPublishedValidationTrace(
                Text(validation, "rule-id"), Text(validation, "issue-code"), Text(validation, "view-id"))
                {
                    Layouts = Strings(validation, "layouts"),
                })]);
        return trace.Operations.Select(static item => item.OperationId).Distinct(StringComparer.Ordinal).Count() != trace.Operations.Length ||
            trace.Operations.Select(static item => item.Sequence).Distinct().Count() != trace.Operations.Length ||
            trace.Validations.Select(static item => item.RuleId).Distinct(StringComparer.Ordinal).Count() != trace.Validations.Length
            ? throw Error(node, IcFileErrorCode.DuplicateId, "static-trace")
            : trace;
    }

    internal static IcRuleSelection ApplyStaticTrace(IcRuleCatalog catalog, string icId, IcRuleSelection selection,
        IReadOnlyDictionary<string, IcFactValue> requestedFacts)
    {
        ImmutableDictionary<string, IcFactValue> requested = requestedFacts.ToImmutableDictionary(StringComparer.Ordinal);
        IcPublishedRoute[] routes = [.. catalog.PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Selections.Any(declaration =>
                declaration.SourcePath == selection.Ic.SourcePath && declaration.BindingId == selection.Binding.Id &&
                ((selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty) ||
                 (declaration.LayoutId == selection.Layout.Id && declaration.PlanId == selection.Plan.Id)) &&
                (selection.Plan.Kind == ExperienceIds.AbMerge ||
                 (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty) ||
                 (declaration.Facts.Count == requested.Count && declaration.Facts.All(pair =>
                     requested.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value)))))];
        IcPublishedProfile[] profiles = [.. routes.SelectMany(static route => route.Profiles)
            .Where(static profile => profile.StaticTrace is not null)];
        if (profiles.Length == 0)
        {
            return selection;
        }
        if (profiles is not [IcPublishedProfile { StaticTrace: { } trace }])
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, selection.Plan.Mark, "StaticTrace.ExactProfile"));
        }
        HashSet<string> layouts = [.. routes.SelectMany(static route => route.Publication.Selections)
            .Select(static declaration => declaration.LayoutId)];
        if (trace.Operations.SelectMany(static item => item.Layouts).Concat(trace.Validations.SelectMany(static item => item.Layouts))
            .Any(layout => !layouts.Contains(layout)))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, selection.Plan.Mark, "StaticTrace.Layouts"));
        }
        trace = trace with
        {
            Operations = [.. trace.Operations.Where(item => item.Layouts.IsEmpty || item.Layouts.Contains(selection.Layout.Id, StringComparer.Ordinal))],
            Validations = [.. trace.Validations.Where(item => item.Layouts.IsEmpty || item.Layouts.Contains(selection.Layout.Id, StringComparer.Ordinal))],
        };
        HashSet<string> operations = new(StringComparer.Ordinal);
        HashSet<string> validations = new(StringComparer.Ordinal);
        ImmutableArray<IcStep> Lower(ImmutableArray<IcStep> steps)
        {
            return [.. steps.Select(step =>
            {
                bool optional = step.When.Conditions.All(static term => term is WhenCondition<IcFactValue>.Present or WhenCondition<IcFactValue>.EqualTo) &&
                    step.When.Conditions.OfType<WhenCondition<IcFactValue>.Present>().Any(present =>
                        selection.Plan.UsesInputs.Contains(present.FactId, StringComparer.Ordinal) &&
                        selection.Layout.Inputs.TryGetValue(present.FactId, out IcInput? input) &&
                        !input.Required && input.MinimumCount == 0);
                if (!IcRuleSelector.Matches(step.When, selection.Facts, step.Mark) &&
                    !(optional && step.Kind == IcStepKind.CheckNonUniform &&
                        trace.Validations.Any(candidate => candidate.IssueCode == step.Diagnostic)))
                {
                    if (optional)
                    {
                        foreach (IcPublishedOperationTrace omitted in trace.Operations.Where(candidate => candidate.OperationId == step.Id))
                        {
                            if (!operations.Add(omitted.OperationId))
                            {
                                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, step.Mark, "StaticTrace.Extra"));
                            }
                        }
                    }
                    return step;
                }
                if (step.Kind == IcStepKind.Initialize)
                {
                    return step;
                }
                if (step.Kind == IcStepKind.CheckNonUniform)
                {
                    IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, step.From!);
                    IcPublishedValidationTrace[] matches = [.. trace.Validations.Where(candidate =>
                        candidate.IssueCode == step.Diagnostic && selection.Contract is { } contract &&
                        contract.Views.Any(view => view.Id == candidate.ViewId &&
                            IcRuleRanges.Resolve(selection.Layout, view.Range) == source))];
                    return matches is [IcPublishedValidationTrace validation] && validations.Add(validation.RuleId)
                        ? step with { Id = validation.RuleId }
                        : throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, step.Mark, "StaticTrace.Validations"));
                }
                IcPublishedOperationTrace[] declared = [.. trace.Operations.Where(candidate => candidate.OperationId == step.Id)];
                return declared is [IcPublishedOperationTrace operation] && operations.Add(operation.OperationId)
                    ? step with { Sequence = operation.Sequence, Reason = operation.Reason }
                    : throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, step.Mark, "StaticTrace.Operations"));
            })];
        }
        IcRulePlan plan = selection.Plan with
        {
            Pre = Lower(selection.Plan.Pre),
            Steps = Lower(selection.Plan.Steps),
            Post = Lower(selection.Plan.Post),
        };
        return operations.Count == trace.Operations.Length && validations.Count == trace.Validations.Length
            ? selection with { Plan = plan }
            : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, plan.Mark, "StaticTrace.Extra"));
    }
}
