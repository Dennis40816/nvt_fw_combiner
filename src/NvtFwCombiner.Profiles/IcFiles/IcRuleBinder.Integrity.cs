// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    internal static ImmutableDictionary<string, IcRuleBinding> Bindings(YamlMapping document)
    {
        ImmutableDictionary<string, IcRuleBinding> bindings = Items(document, "rules").Select(Binding)
            .ToImmutableDictionary(static binding => binding.Id, StringComparer.Ordinal);
        if (Optional(document, "binding-integrity") is not { } shared)
        {
            return bindings;
        }

        IcIntegrity preservation = Integrity(Required(shared, "integrity"));
        foreach (YamlNode target in Items(shared, "bindings"))
        {
            string id = Text(target, "id");
            IcRuleBinding binding = bindings.TryGetValue(id, out IcRuleBinding? found)
                ? found : throw Error(target, IcFileErrorCode.DanglingReference, id);
            IcIntegrity scoped = preservation with { ProcessorStages = Strings(target, "processor-stages") };
            bindings = bindings.SetItem(id, binding with
            {
                Plans = [.. binding.Plans.Select(link => link with { Integrity = [.. link.Integrity, scoped] })],
            });
        }

        return bindings;
    }

    // A preservation declaration belongs to one rule/layout/plan binding. The
    // raw layout remains unknown; saved rules and runtime use this same owner.
    internal static IcLayout IntegrityLayout(IcLayout layout, IcPlanBinding link, IcRule? rule = null, IcFacts? ic = null,
        IReadOnlyDictionary<string, IcInvocation>? invocations = null,
        IReadOnlyDictionary<string, IcFactValue>? selectedFacts = null)
    {
        ImmutableArray<IcIntegrity> integrity = layout.Integrity;
        ImmutableArray<IcIntegrity> declarations = link.Integrity;
        HashSet<string> stages = [.. integrity.Where(static item => item.Run is not null).Select(static item => item.Id)];
        foreach (IcIntegrity declaration in rule?.Integrity ?? [])
        {
            IcIntegrity original = integrity.FirstOrDefault(item => item.Id == declaration.Id)
                ?? throw ErrorAt(layout, declaration.Id);
            ImmutableArray<string> processors = layout.BankProcessing.IsEmpty ? declaration.ProcessorStages
                : BankIntegrityStages(layout, ic, rule?.Plans[link.PlanId]);
            stages.UnionWith(processors);
            declarations = declarations.Add(declaration with
            {
                ReadLocations = original.ReadLocations,
                WriteLocations = original.WriteLocations,
                ProcessorStages = processors,
            });
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (IcIntegrity declaration in declarations)
        {
            int index = Array.FindIndex(integrity.ToArray(), item => item.Id == declaration.Id);
            if (!seen.Add(declaration.Id) || index < 0 || integrity[index].Kind != "unknown" ||
                declaration.Kind != "preserve" || declaration.Run is not null ||
                string.IsNullOrWhiteSpace(declaration.Reason) || declaration.Sources.IsEmpty ||
                !declaration.WriteLocations.SequenceEqual(integrity[index].WriteLocations) ||
                !declaration.ReadLocations.SequenceEqual(integrity[index].ReadLocations) ||
                declaration.Sources.Any(source => !layout.Inputs.ContainsKey(source)) ||
                declaration.ProcessorStages.Any(stage => !stages.Contains(stage)))
            {
                throw ErrorAt(layout, declaration.Id);
            }

            IcRulePlan? plan = rule?.Plans.GetValueOrDefault(link.PlanId);
            if (declaration.WriteLocations.IsEmpty &&
                (link.Integrity.Contains(declaration) || plan?.Kind == ExperienceIds.StandardMerge))
            {
                ImmutableArray<IcStep> additionalWriters = plan is null ? [] : [.. plan.Steps.Where(step =>
                    step.Kind == IcStepKind.Overlay && step.OverlaySources.OfType<IcEndpoint.WholeInput>()
                        .Any(source => !declaration.Sources.Contains(source.Space, StringComparer.Ordinal)))];
                IReadOnlyDictionary<string, IcFactValue> facts = selectedFacts ?? ImmutableDictionary<string, IcFactValue>.Empty;
                if (additionalWriters.Any(step => IcRuleSelector.Matches(step.When, facts, step.Mark)))
                {
                    // The old copy proof cannot certify a new selected header source.
                    // Retain the raw unknown fact until separate evidence admits it.
                    continue;
                }
                plan = plan is null ? null : plan with { Steps = [.. plan.Steps.Except(additionalWriters)] };
                ProveEmptyPreservation(layout, plan, declaration, invocations);
            }

            integrity = integrity.SetItem(index, declaration);
        }

        return layout with { Integrity = integrity };
    }

    private static IcBindingException ErrorAt(IcLayout layout, string id)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, layout.Mark, $"integrity.{id}"));
    }
}
