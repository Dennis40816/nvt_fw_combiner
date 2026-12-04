// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class V2BuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> ReadCtrlRamRoute(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
    {
        try
        {
            return TryResolveCtrlRamCapability(plan, referenceLength);
        }
        catch (InvalidDataException exception)
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, "CtrlRam.ReferenceLength")
            {
                CompilationIssues = [new CompositionIssue(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                    exception.Message, CompositionSlotIds.ReplaceBase)],
            });
        }
    }

    private static BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> TryResolveCtrlRamCapability(
        LegacyCombinerPostbuildCommandPlan plan, long referenceLength)
    {
        if (!CtrlRamV2RouteRegistry.TryResolve(plan, out CtrlRamV2Route? route))
        {
            return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, "CtrlRam.ExactRoute")
            {
                CompilationIssues = [new CompositionIssue(CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported,
                    "The selected CtrlRAM Replace shape has no exact evidence-backed V2 route.", "number")],
            });
        }
        CapabilityRouteIdentity identity = CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity(plan: plan,
            route: route, referenceLength: referenceLength);
        return new BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Available(new(identity,
            CreateCompileRequest(route, referenceLength), route.ReportMetadataPlan,
            (topology, reference, request) => CompileCtrlRamV2(route, topology, reference, request)));
    }

    private static BuiltInFirmwareSourceResult<CompiledComposition> CompileCtrlRamV2(
        CtrlRamV2Route route, TopologySelection topology, FirmwareArtifactPayload reference,
        V2RuntimeReferenceReplaceCompileRequest request)
    {
        V2CompositionPlanCompileResult result = BuiltInV2BundleRegistry.All[route.BundleId].CompileRuntimeReferenceReplace(
            route.ProfileId, route.ProfileVersion, route.Key.IcId, ExperienceIds.CtrlRamReplace,
            topology, [reference], request);
        return result.IsCompiled
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Available(result.CompiledComposition!)
            : new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "CtrlRam.Compilation")
            {
                CompilationIssues = [.. result.Issues],
            });
    }

    private static V2RuntimeReferenceReplaceSourceEnvelope? CreateCompileRequest(CtrlRamV2Route route, long referenceLength)
    {
        return CanonicalDynamicRouteInventory.TryResolveCtrlRamEnvelopeTemplate(route,
            BuiltInV2BundleRegistry.All[route.BundleId].GetMapVariants(route.ProfileId, route.ProfileVersion,
                route.Key.IcId, ExperienceIds.CtrlRamReplace, out _), referenceLength,
            out FirmwareImageMap? template, out SourceEnvelopeProfileBinding? envelope)
            ? new V2RuntimeReferenceReplaceSourceEnvelope(template.CapacityBytes,
                envelope.ExpectedOuterLengths, envelope.UnexpectedLengthIssueCode)
            : null;
    }
}
