// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>> ReadBankDefinitionBindings(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcPublishedRoute layoutRow,
        IcCatalogSelectionDeclaration layoutDeclaration)
    {
        ImmutableDictionary<string, ImmutableArray<string>>.Builder definitions =
            ImmutableDictionary.CreateBuilder<string, ImmutableArray<string>>(StringComparer.Ordinal);
        // Share the declared count/bank discovery used by public reference inspection.
        foreach (BuiltInFirmwareSourceResult<IcRuleSelection> selected in ReadAbReferenceSelections(identity, row))
        {
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>>.Refused(refused.Refusal);
            }
            IcRuleSelection selection = selected.Require();
            BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)> projected =
                Publication.ReadBankPublicationBindings(identity, selection, layoutRow, layoutDeclaration, selection.Facts["ic-count"]);
            if (projected is BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)>.Refused projectionRefused)
            {
                return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>>.Refused(projectionRefused.Refusal);
            }
            (string hash, List<string> bindings) = projected.Require();
            definitions[hash] = [.. bindings];
        }
        return new BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>>.Available(definitions.ToImmutable());
    }
}
