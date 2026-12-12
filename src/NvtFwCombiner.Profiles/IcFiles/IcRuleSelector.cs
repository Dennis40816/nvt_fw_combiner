// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static class IcRuleSelector
{
    internal static IcFileResult<IcRuleSelection> Select(
        IcRuleCatalog catalog, string icId, string bindingId, IReadOnlyDictionary<string, IcFactValue> facts)
    {
        try
        {
            IcFacts? ic = catalog.Ics.Values.FirstOrDefault(item => item.IcIds.Contains(icId, StringComparer.Ordinal));
            if (ic is null || !ic.Bindings.TryGetValue(bindingId, out IcRuleBinding? binding) ||
                !binding.IcRefs.Contains(icId, StringComparer.Ordinal))
            {
                return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.DanglingReference, new SourceMark(1, 1), bindingId, icId));
            }

            IcRule rule = catalog.Rules[binding.RuleId];
            if (!rule.IcRefs.Contains(icId, StringComparer.Ordinal))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    binding.Mark, rule.Id, icId));
            }
            ImmutableDictionary<string, IcFactValue>.Builder active = facts.Where(static pair => pair.Value.Kind != YamlScalarKind.Null)
                .ToImmutableDictionary(StringComparer.Ordinal).ToBuilder();
            if (active.TryGetValue("ic-count", out IcFactValue? count))
            {
                long number = count.Kind == YamlScalarKind.Integer ? ParseInteger(count) : 0;
                if (number <= 0 || (ic.Topology is { } topology &&
                    (number < topology.MinimumCount || (topology.MaximumCount is { } maximum && number > maximum))))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, binding.Mark, "ic-count"));
                }
            }

            foreach (IcSetting setting in binding.Plans.SelectMany(link => rule.Plans[link.PlanId].Settings.Concat(rule.Plans[link.PlanId].OptionDefaults)))
            {
                ApplySetting(active, setting, "setting.", binding.Mark);
            }

            IcVariant variant = binding.Variants[0];
            string layoutId = Value(WhenEvaluator.SelectExactlyOne<IcFactValue, string>(
                [.. variant.Cases.Select((item, index) => new WhenVariant<IcFactValue, string>(
                    index.ToString(CultureInfo.InvariantCulture), new WhenCondition<IcFactValue>.All(item.When.Conditions, binding.Mark), item.LayoutId))],
                active, IcFactComparer.Instance, binding.Mark));
            IcPlanBinding link = binding.Plans.First(item => item.LayoutId == layoutId);
            IcRulePlan plan = ResolveInitializer(rule.Plans[link.PlanId], active);
            foreach (IcSetting setting in plan.OptionDefaults)
            {
                ApplySetting(active, setting, "option.", plan.Mark);
            }

            IcRuleSelection selection = new(ic, binding, IcRuleBinder.IntegrityLayout(ic.Layouts[layoutId], link, rule, ic, catalog.Invocations, active), plan,
                rule.Naming[link.NamingId], active.ToImmutable())
            {
                Contract = (binding.ContractId ?? rule.DefaultContractId) is { } contractId
                    ? rule.Contracts[contractId] : null,
            };
            return new IcFileResult<IcRuleSelection>.Success(IcPublishedRouteAdmission.ApplyStaticTrace(catalog, icId, selection, facts));
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<IcRuleSelection>.Failure(error.Error);
        }
    }

    internal static bool Matches(IcWhen when, IReadOnlyDictionary<string, IcFactValue> facts, SourceMark mark)
    {
        return Value(WhenEvaluator.Evaluate(new WhenCondition<IcFactValue>.All(when.Conditions, mark), facts, IcFactComparer.Instance));
    }

    internal static long ParseInteger(IcFactValue value)
    {
        return long.TryParse(value.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
            ? number : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, new SourceMark(1, 1), value.Text));
    }

    internal static void ApplySetting(
        ImmutableDictionary<string, IcFactValue>.Builder active, IcSetting setting, string prefix, SourceMark mark)
    {
        string key = prefix + setting.Id;
        if (!active.ContainsKey(key) && setting.Default is { } defaultValue)
        {
            active.Add(key, defaultValue);
        }

        if (!active.TryGetValue(key, out IcFactValue? value))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, mark, key));
        }

        bool valid = setting.Type switch
        {
            "boolean" => value.Kind == YamlScalarKind.Boolean,
            "choice" => value.Kind == YamlScalarKind.String && setting.Values.Contains(value.Text, StringComparer.Ordinal),
            "hex-length" => ValidLength(value, setting, mark),
            "fill-byte" => value.Kind == YamlScalarKind.Integer && ParseInteger(value) is >= 0 and <= byte.MaxValue,
            _ => false,
        };
        if (!valid)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark, key));
        }
    }

    private static bool ValidLength(IcFactValue value, IcSetting setting, SourceMark mark)
    {
        if (value.Kind != YamlScalarKind.String)
        {
            return false;
        }

        ulong length = Value(HexRangeParser.ParseUnsigned(value.Text, mark));
        return length >= (ulong)setting.MinimumLength!.Value && length <= (ulong)setting.MaximumLength!.Value;
    }

    internal static ImmutableDictionary<string, IcFactValue> RequestDefaults(
        IcRuleCatalog catalog, IcCatalogSelectionDeclaration declaration)
    {
        IcRuleBinding binding = catalog.Ics[declaration.SourcePath].Bindings[declaration.BindingId];
        return catalog.Rules[binding.RuleId].Plans[declaration.PlanId].Settings
            .Where(static setting => setting.Type == "fill-byte")
            .ToImmutableDictionary(static setting => "setting." + setting.Id, static setting => setting.Default!, StringComparer.Ordinal);
    }

    internal static IcRulePlan ResolveInitializer(IcRulePlan plan, ImmutableDictionary<string, IcFactValue>.Builder active)
    {
        return !plan.Settings.Any(static setting => setting.Type == "fill-byte") ? plan
            : plan is { Traits.IsLogical: true, Initial.Kind: IcInitialKind.Blank }
            ? plan with { Initial = plan.Initial with { Fill = checked((byte)ParseInteger(active["setting.requested-fill-byte"])) } }
            : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, plan.Mark, "setting.requested-fill-byte"));
    }

    // Both the staged runtime entry and the existing host use this request-fact policy.
    internal static IcFileResult<IcRuleSelection> SelectPublished(
        IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration,
        ImmutableDictionary<string, IcFactValue> requestFacts)
    {
        if (requestFacts.Any(pair => !route.RequestFacts.Contains(pair.Key, StringComparer.Ordinal) &&
            !DeclaresCtrlRamFact(catalog, route, declaration, pair.Key, pair.Value)))
        {
            return new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), ProfileCompilationIssueCodes.SelectionStale));
        }
        IcFileResult<IcRuleSelection> result = Select(catalog, route.Publication.Axes.IcId, declaration.BindingId,
            declaration.Facts.SetItems(requestFacts));
        return result is IcFileResult<IcRuleSelection>.Success success &&
            PublishedSelectionIdentityIssue(catalog, route, declaration, success.Value, requestFacts) is { } issue
            ? new IcFileResult<IcRuleSelection>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), issue.Code.ToString())) : result;
    }

    private static bool DeclaresCtrlRamFact(IcRuleCatalog catalog, IcPublishedRoute route,
        IcCatalogSelectionDeclaration declaration, string key, IcFactValue value)
    {
        return route.Traits.IsCtrlRam && route.DynamicPublication is not null &&
            catalog.Ics.TryGetValue(declaration.SourcePath, out IcFacts? ic) &&
            ic.Bindings.TryGetValue(declaration.BindingId, out IcRuleBinding? binding) &&
            key switch
            {
                "ic-count" => binding.Variants.SelectMany(static variant => variant.Cases)
                    .Where(item => item.LayoutId == declaration.LayoutId)
                    .SelectMany(static item => item.When.Conditions)
                    .Any(static condition => condition.FactId == "ic-count" &&
                        condition is WhenCondition<IcFactValue>.EqualTo or WhenCondition<IcFactValue>.AtLeast),
                "setting.banks" => route.DynamicPublication.CompositeProfileId is { Length: > 0 } &&
                    catalog.Rules[binding.RuleId].Plans[declaration.PlanId].Settings.Any(setting =>
                        setting.Id == "banks" && setting.Type == "choice" && value.Kind == YamlScalarKind.String &&
                        setting.Values.Contains(value.Text, StringComparer.Ordinal)),
                _ => false,
            };
    }

    private static IcCatalogIssue? PublishedSelectionIdentityIssue(IcRuleCatalog catalog, IcPublishedRoute route,
        IcCatalogSelectionDeclaration declaration, IcRuleSelection selection,
        ImmutableDictionary<string, IcFactValue> requestFacts)
    {
        IcCatalogIssue? issue = IcCatalogProjector.SelectionIdentityIssue(catalog, route.Publication.Axes, declaration, selection);
        if (issue?.Code != IcCatalogIssueCode.SelectionIdentityMismatch ||
            !route.Traits.IsCtrlRam ||
            route.DynamicPublication is not { CompositeProfileId: null } ||
            !selection.Layout.Banks.IsEmpty || requestFacts.Count != 1 || !requestFacts.ContainsKey("ic-count"))
        {
            return issue;
        }

        // Select evaluated the original binding's complete conditions and resolved its declared plan link.
        // Only count-selected layout/plan identities may vary; source, IC and workflow authority still apply.
        return IcCatalogProjector.SelectionIdentityIssue(catalog, route.Publication.Axes,
            declaration with { LayoutId = selection.Layout.Id, PlanId = selection.Plan.Id }, selection);
    }

    // Candidate discovery projects declarations only; SelectPublished still evaluates every binding condition.
    internal static int[] BankReferenceCountCandidates(IcRuleSelection selection)
    {
        return [.. selection.Layout.BankProcessing.Where(static bank => bank.Bank == "a-bank")
            .SelectMany(bank => selection.Ic.Bindings[bank.RuleId].Variants)
            .SelectMany(static variant => variant.Cases).SelectMany(static item => item.When.Conditions)
            .OfType<WhenCondition<IcFactValue>.EqualTo>().Where(static condition => condition.FactId == "ic-count")
            .Select(static condition => checked((int)ParseInteger(condition.Expected))).Distinct()];
    }

    // A projection of declared selectors, not another condition evaluator.
    internal static ImmutableHashSet<string> DeclaredFacts(IcRuleBinding binding, IcRule rule)
    {
        IcRulePlan[] plans = [.. binding.Plans.Select(link => rule.Plans[link.PlanId])];
        return binding.Variants.SelectMany(static variant => variant.Cases)
            .SelectMany(static item => item.When.Conditions).SelectMany(FactIds)
            .Concat(plans.SelectMany(static plan => plan.AllSteps)
                .SelectMany(static step => step.When.Conditions).SelectMany(FactIds))
            .Concat(plans.SelectMany(static plan => plan.UsesInputs))
            .Concat(plans.SelectMany(static plan => plan.UsesInputs).Select(static id => id + ".length"))
            .Concat(plans.SelectMany(static plan => plan.Settings).Select(static setting => "setting." + setting.Id))
            .Concat(plans.SelectMany(static plan => plan.OptionDefaults).Select(static option => "option." + option.Id))
            .ToImmutableHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> FactIds(WhenCondition<IcFactValue> condition)
    {
        return condition is WhenCondition<IcFactValue>.All all
            ? all.Conditions.SelectMany(FactIds) : [condition.FactId];
    }
}

internal sealed class IcFactComparer : IComparer<IcFactValue>
{
    internal static IcFactComparer Instance { get; } = new();

    public int Compare(IcFactValue? left, IcFactValue? right)
    {
        return left is null || right is null || left.Kind != right.Kind
            ? throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCondition, new SourceMark(1, 1)))
            : left.Kind == YamlScalarKind.Integer
            ? IcRuleSelector.ParseInteger(left).CompareTo(IcRuleSelector.ParseInteger(right))
            : left.Kind == YamlScalarKind.String && Version.TryParse(left.Text, out Version? a) && Version.TryParse(right.Text, out Version? b)
            ? a.CompareTo(b)
            : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCondition, new SourceMark(1, 1), left.Text, right.Text));
    }
}
