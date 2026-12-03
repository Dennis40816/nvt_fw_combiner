// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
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
    // raw layout remains unknown for saved rules and other unproved plans.
    internal static IcLayout IntegrityLayout(IcLayout layout, IcPlanBinding link)
    {
        ImmutableArray<IcIntegrity> integrity = layout.Integrity;
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (IcIntegrity declaration in link.Integrity)
        {
            int index = Array.FindIndex(integrity.ToArray(), item => item.Id == declaration.Id);
            if (!seen.Add(declaration.Id) || index < 0 || integrity[index].Kind != "unknown" ||
                declaration.Kind != "preserve" || declaration.Run is not null ||
                string.IsNullOrWhiteSpace(declaration.Reason) || declaration.Sources.IsEmpty ||
                !declaration.WriteLocations.SequenceEqual(integrity[index].WriteLocations) ||
                !declaration.ReadLocations.SequenceEqual(integrity[index].ReadLocations) ||
                declaration.Sources.Any(source => !layout.Inputs.ContainsKey(source)) ||
                declaration.ProcessorStages.Any(stage => !layout.Integrity.Any(item => item.Id == stage && item.Run is not null)))
            {
                throw ErrorAt(layout, declaration.Id);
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
