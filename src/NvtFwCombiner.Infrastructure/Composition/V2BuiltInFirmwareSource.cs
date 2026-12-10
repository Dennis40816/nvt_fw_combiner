// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.Diagnostics;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource(
    Func<LegacyCombinerPostbuildCommandPlan, CtrlRamV2Route?>? resolveCtrlRamRoute = null) : IBuiltInFirmwareSource
{
    private readonly Func<LegacyCombinerPostbuildCommandPlan, CtrlRamV2Route?>? _resolveCtrlRamRoute = resolveCtrlRamRoute;

    public BuiltInProfileAdmission? Current => BuiltInProfileAdmissionStatus.Instance.Current;

    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        return new BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available(new(
            BuiltInCanonicalCapabilityPolicy.Load,
            CanonicalDynamicRouteInventory.IsDynamic,
            CanonicalCompiledRouteInventory.Resolve,
            CanonicalDynamicRouteInventory.CreateResolver,
            CanonicalCapabilityDisclosureInventory.Create,
            CanonicalFullImageMetadataInventory.Create,
            BuiltInV2BundlePreload.Run));
    }

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        return new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available(
            new BuiltInV2DynamicCompilationAdapter());
    }

    public BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> LoadConfigurationFamily()
    {
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.FindAbMergeRegistration(
            "NT51950", "nt51950-ab-merge-maps") ??
            throw new InvalidDataException("The declared Event Buffer configuration family is unavailable.");
        return new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Available(registration.GetFirmwareFamily());
    }

    public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
    {
        return new BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus>.Available(BuiltInProfileAdmissionStatus.Instance);
    }

    public BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        BuiltInGeneralMergeContractRequest request)
    {
        return ReadGeneralMergeContracts(request, out _);
    }

    private static BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> ReadGeneralMergeContracts(
        BuiltInGeneralMergeContractRequest request, out CompiledComposition? compiled)
    {
        ArgumentNullException.ThrowIfNull(request);
        compiled = null;
        if (!BuiltInV2RegistrationRegistry.GeneralMergeByIc.TryGetValue(request.IcId,
            out GeneralMergeV2CandidateRegistration? registration))
        {
            return new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.MissingFact, "GeneralMerge.RoutePublication"));
        }

        V2CompositionPlanCompileResult result = registration.Bundle.CompileLogicalOutput(
            registration.ProfileId, registration.ProfileVersion, request.IcId,
            request.ToLogicalOutputRequest());
        if (result.CompiledComposition is not { } composition || result.Issues.Count != 0)
        {
            BuiltInFirmwareSourceRefusal refusal = new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "GeneralMerge.Compilation")
            {
                CompilationIssues = [.. result.Issues],
            };
            return new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused(refusal);
        }

        compiled = composition;
        V2CompiledCompositionDetails details = composition.V2Details;
        return new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Available(new(
            details.InputContract, details.RegionAccessContract, details.Provenance.Context.ContractFacts,
            (details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.ImageMap.Geometry));
    }
}
