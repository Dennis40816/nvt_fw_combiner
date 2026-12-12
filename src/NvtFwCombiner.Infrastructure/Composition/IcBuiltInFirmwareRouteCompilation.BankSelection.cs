// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
        ImmutableDictionary<string, IcFactValue> Facts)> SelectBankReplaceCandidate(
        CapabilityRouteIdentity identity, IcPublishedRoute row, int count, string banks,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests)
    {
        IcCatalogSelectionDeclaration[] exact = [.. row.Publication.Selections.Where(declaration =>
            declaration.Facts.GetValueOrDefault("ic-count") == IcFactValue.Integer(count) &&
            declaration.Facts.TryGetValue("setting.banks", out IcFactValue? selected) && selected.Text == banks)];
        if (exact.Length > 1)
        {
            return _source.Missing<(IcCatalogSelectionDeclaration, IcRuleSelection, ImmutableDictionary<string, IcFactValue>)>(
                "Dynamic.ReferenceBanks.ExactCountAndBankSelection");
        }
        List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection, ImmutableDictionary<string, IcFactValue> Facts)> matches = [];
        IEnumerable<IcCatalogSelectionDeclaration> candidates = exact.Length == 1 ? exact : row.Publication.Selections;
        foreach (IcCatalogSelectionDeclaration declaration in candidates)
        {
            ImmutableDictionary<string, IcFactValue> facts = declaration.Facts
                .SetItem("ic-count", IcFactValue.Integer(count)).SetItem("setting.banks", IcFactValue.String(banks));
            BuiltInFirmwareSourceResult<IcRuleSelection> result = SelectDynamicDeclaration(identity, declaration, facts, out _);
            if (result is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
            {
                if (exact.Length == 0 && IcBuiltInFirmwareSource.IsCountMismatch(refused.Refusal))
                {
                    continue;
                }
                return new BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration, IcRuleSelection,
                    ImmutableDictionary<string, IcFactValue>)>.Refused(refused.Refusal);
            }
            IcRuleSelection selection = result.Require();
            if (exact.Length == 0 && requests.Any(bank => !selection.Layout.Banks.Any(declared => declared.Id == bank.BankInstanceId)))
            {
                continue;
            }
            matches.Add((declaration, selection, facts));
        }
        return matches.Count == 1
            ? new BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration, IcRuleSelection,
                ImmutableDictionary<string, IcFactValue>)>.Available(matches[0])
            : _source.Missing<(IcCatalogSelectionDeclaration, IcRuleSelection, ImmutableDictionary<string, IcFactValue>)>(
                "Dynamic.ReferenceBanks.ExactCountAndBankSelection");
    }
}
