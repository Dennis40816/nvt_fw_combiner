// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadBankDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcDynamicRoutePublication publication, IcRuleSelection outer)
    {
        if (publication.CompositeProfileId is not { Length: > 0 } profileId ||
            publication.CompositeProfileVersion is not { Length: > 0 } profileVersion || !publication.ReportMetadataRoutes.IsEmpty)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.CompositeProfileAndCounterparts");
        }
        IcPublishedRoute[] layouts = Publication.FindDynamicBankLayouts(identity, row);
        if (layouts is not [IcPublishedRoute layoutRow] ||
            Publication.FindDynamicBankLayoutDeclarations(identity, layoutRow) is not [IcCatalogSelectionDeclaration layoutDeclaration] ||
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
}
