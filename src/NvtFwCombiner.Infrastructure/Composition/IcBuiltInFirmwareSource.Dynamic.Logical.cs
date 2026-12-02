// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadLogicalDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        if (row.DynamicPublication?.LogicalFamilyId is not { Length: > 0 } family)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>("capability.logical-family-binding.missing");
        }
        if (identity.IcCountVariant != "not-applicable" || identity.MapVariant != "generic" ||
            row.Profiles is not [IcPublishedProfile profile] || row.Publication.Selections is not [IcCatalogSelectionDeclaration declaration])
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.LogicalAxesAndProfile");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selection = _compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts);
        if (selection is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = ProjectDynamicPublicationIdentity(identity, selection.Require());
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profile.ProfileId, profile.ProfileVersion,
                source.Require().UnitH3, ["generic"], CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
                ["family:" + family], allowsLogicalOutput: true, declaredLogicalFamilyId: family));
    }

    internal BuiltInFirmwareSourceResult<IcCompilationIdentity> ProjectDynamicPublicationIdentity(
        CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        BuiltInIcTreeCapture capture = _capture.Value.Capture ??
            throw new InvalidOperationException("An admitted catalog requires its captured source.");
        return IcContractProjector.ProjectIdentity(selection, identity.IcId, capture.ReceiptSha256,
            capture.Identity, capture.FileHashes, capture.UnitHashes) switch
        {
            IcFileResult<IcCompilationIdentity>.Success success =>
                new BuiltInFirmwareSourceResult<IcCompilationIdentity>.Available(success.Value),
            IcFileResult<IcCompilationIdentity>.Failure failure => IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcCompilationIdentity>(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC identity projection result."),
        };
    }
}
