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
            BuiltInFirmwareSourceResult<IcRuleSelection> result = _compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts);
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
                    ImmutableDictionary<string, IcFactValue> Facts)> result = _compilation.SelectBankReplaceCandidate(
                        identity, row, count, declaration.Facts["setting.banks"].Text, []);
                yield return result is BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration, IcRuleSelection,
                    ImmutableDictionary<string, IcFactValue>)>.Refused refused
                    ? new BuiltInFirmwareSourceResult<IcRuleSelection>.Refused(refused.Refusal)
                    : new BuiltInFirmwareSourceResult<IcRuleSelection>.Available(result.Require().Selection);
            }
        }
    }

    private bool MatchesCountSelectedBankLocal(IcPublishedRoute row, IcCatalogSelectionDeclaration declaration, IcRuleSelection local)
    {
        if (declaration.SourcePath != local.Ic.SourcePath || declaration.BindingId != local.Binding.Id)
        {
            return false;
        }
        return IcRuleSelector.SelectPublished(_catalog.Value.Require(), row, declaration,
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", local.Facts["ic-count"])) is
            IcFileResult<IcRuleSelection>.Success selected && selected.Value.Layout.Id == local.Layout.Id &&
            selected.Value.Plan.Id == local.Plan.Id;
    }
}
