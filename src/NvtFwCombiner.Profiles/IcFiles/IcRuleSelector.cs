// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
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
            if (active.TryGetValue("ic-count", out IcFactValue? count) &&
                (count.Kind != YamlScalarKind.Integer || ParseInteger(count) <= 0 ||
                 (ic.Topology is { } topology && (ParseInteger(count) < topology.MinimumCount ||
                     (topology.MaximumCount is { } maximum && ParseInteger(count) > maximum)))))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, binding.Mark, "ic-count"));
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

            IcRuleSelection selection = new(ic, binding, IcRuleBinder.IntegrityLayout(ic.Layouts[layoutId], link, rule, ic, catalog.Invocations,
                selectedFacts: active), plan,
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
