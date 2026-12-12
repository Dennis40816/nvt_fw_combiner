// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private IEnumerable<BuiltInFirmwareSourceResult<IcRuleSelection>> ReadAbReferenceSelections(
        CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)> published = [];
        foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> result = Compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts, out _);
            yield return result;
            if (result is BuiltInFirmwareSourceResult<IcRuleSelection>.Available available)
            {
                published.Add((declaration, available.Value));
            }
        }
        foreach ((IcCatalogSelectionDeclaration declaration, IcRuleSelection selection) in published)
        {
            foreach (int count in IcRuleSelector.BankReferenceCountCandidates(selection).Where(count =>
                count != IcRuleSelector.ParseInteger(declaration.Facts["ic-count"])))
            {
                BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
                    ImmutableDictionary<string, IcFactValue> Facts)> result = Compilation.SelectBankReplaceCandidate(
                        identity, row, count, declaration.Facts["setting.banks"].Text, []);
                yield return result is BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration, IcRuleSelection,
                    ImmutableDictionary<string, IcFactValue>)>.Refused refused
                    ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(refused.Refusal)
                    : new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(result.Require().Selection);
            }
        }
    }
}
