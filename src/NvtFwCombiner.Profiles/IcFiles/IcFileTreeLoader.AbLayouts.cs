// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static void CheckAbLayout(YamlNode node, IcLayout layout)
    {
        if (layout.Banks.IsEmpty && layout.BankProcessing.IsEmpty)
        {
            return;
        }

        if (layout.Banks.Length != 2)
        {
            throw Error(node, IcFileErrorCode.MissingField, "banks.tp-code-region");
        }

        foreach (YamlNode bank in Items(node, "banks"))
        {
            YamlNode reference = Required(bank, "tp-code-region");
            string id = Text(reference);
            if (!layout.Regions.TryGetValue(id, out IcRegion? tp))
            {
                throw Error(reference, IcFileErrorCode.DanglingReference, id);
            }

            string bankId = Text(bank, "id");
            if (!layout.Regions.TryGetValue(bankId, out IcRegion? container))
            {
                throw Error(bank, IcFileErrorCode.DanglingReference, bankId);
            }

            if (tp.Origin != "map" || tp.Owner != "tp" || tp.Kind != "code" ||
                tp.Space != container.Space || !container.Range.Contains(tp.Range))
            {
                throw Error(reference, IcFileErrorCode.InvalidField, id);
            }
        }
    }

    private static void CheckAbPlan(IcLayout layout, IcRulePlan plan)
    {
        if (plan.Kind == ExperienceIds.AbMerge && layout.Banks.IsEmpty)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingField,
                layout.Mark, "banks.tp-code-region"));
        }
    }
}
