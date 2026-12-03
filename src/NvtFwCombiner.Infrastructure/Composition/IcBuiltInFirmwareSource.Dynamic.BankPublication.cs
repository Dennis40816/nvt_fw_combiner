// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadBankDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcDynamicRoutePublication publication)
    {
        if (publication.CompositeProfileId is not { Length: > 0 } profileId ||
            publication.CompositeProfileVersion is not { Length: > 0 } profileVersion || !publication.ReportMetadataRoutes.IsEmpty)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.CompositeProfileAndCounterparts");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = _compilation.SelectDynamicDeclaration(identity,
            row.Publication.Selections[0], row.Publication.Selections[0].Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcRuleSelection outer = selected.Require();
        IcPublishedRoute[] layouts = FindDynamicBankLayouts(identity, row);
        if (layouts is not [IcPublishedRoute layoutRow] ||
            FindDynamicBankLayoutDeclarations(identity, layoutRow) is not [IcCatalogSelectionDeclaration layoutDeclaration] ||
            !outer.Facts.TryGetValue("ic-count", out IcFactValue? count))
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.DeclaredBankLayout");
        }
        try
        {
            BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)> projected =
                Publication.ReadBankPublicationBindings(identity, outer, layoutRow, layoutDeclaration, count);
            if (projected is BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)>.Refused projectionRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(projectionRefused.Refusal);
            }
            (string hash, List<string> bindings) = projected.Require();
            BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>> definitions =
                ReadBankDefinitionBindings(identity, row, layoutRow, layoutDeclaration);
            if (definitions is BuiltInFirmwareSourceResult<ImmutableDictionary<string, ImmutableArray<string>>>.Refused definitionsRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(definitionsRefused.Refusal);
            }
            BuiltInFirmwareSourceResult<MemoryLayoutContextMap?> memory = ReadDynamicCounterparts(identity, publication, bindings);
            return memory is BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused memoryRefused
                ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(memoryRefused.Refusal)
                : Publication.PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profileId, profileVersion, hash,
                    [identity.MapVariant], CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId, bindings)
                    .WithBankDefinitions(definitions.Require()), memory: memory.Require());
        }
        catch (IcBindingException exception)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>(exception.Error);
        }
        catch (ArgumentException)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>("Dynamic.Publication.BankDefinitionInvalid");
        }
        catch (OverflowException)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>("Dynamic.Publication.BankDefinitionOverflow");
        }
    }

    /// <summary>Finds declared AB layouts associated with the bank publication.</summary>
    internal IcPublishedRoute[] FindDynamicBankLayouts(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        return Publication.FindDynamicBankLayouts(identity, row);
    }

    /// <summary>Selects the exact declared common-format bank layout.</summary>
    internal IcCatalogSelectionDeclaration[] FindDynamicBankLayoutDeclarations(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        return Publication.FindDynamicBankLayoutDeclarations(identity, row);
    }

    /// <summary>Checks a selection against its declared common AB format.</summary>
    internal static bool MatchesDeclaredCommonAbFormat(IcRuleSelection selection, string mapId)
    {
        return IcBuiltInFirmwarePublication.MatchesDeclaredCommonAbFormat(selection, mapId);
    }

    /// <summary>Finds exact or count-selected declared bank-local publications.</summary>
    internal IcPublishedRoute[] FindDynamicBankLocals(CapabilityRouteIdentity identity, IcRuleSelection local)
    {
        return Publication.FindDynamicBankLocals(identity, local);
    }
}
