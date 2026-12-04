// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInCtrlRamAuthoringAdapter
{
    private bool TryResolveCtrlRamCapability(
        ICanonicalCapabilityQuery catalog, CtrlRamReplaceRunContext context,
        out ResolvedCapability? capability, out IReadOnlyList<CompositionIssue> issues,
        CtrlRamCompilationPurpose purpose = CtrlRamCompilationPurpose.Execution)
    {
        capability = null;
        if (context.ValidationIssues.Count != 0 || context.BaseBytes is null ||
            context.PostbuildProfile is null || context.CommandPlan is null)
        {
            issues = context.ValidationIssues;
            return false;
        }
        FirmwareArtifactPayload reference = new(CompositionAddressSpaceIds.ReferenceBase, context.BaseBytes);
        BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> selected =
            _firmwareSource.ReadCtrlRamRoute(context.CommandPlan, reference.LengthBytes);
        if (selected is BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused)
        {
            issues = selected.GetIssues();
            return false;
        }
        BuiltInCtrlRamRoute route = selected.Require();
        CapabilityRouteResolutionResult resolution = catalog.ResolveDynamicRoute(route.Identity.RouteId);
        if (!resolution.Succeeded)
        {
            issues = [new CompositionIssue(resolution.Issue!.Code, resolution.Issue.Message)];
            return false;
        }
        TopologySelection topology = new(context.CommandPlan.TopologyCount, context.CommandPlan.Selector.Token,
            TopologySelectionSource.Requested, context.PostbuildProfile.TopologySource == TopologySelectionSource.Derived
                ? "base-fwconfig.chip-number" : "ic-number");
        BuiltInFirmwareSourceResult<CompiledComposition> compiled = route.Compile(topology, reference,
            CreateCompileRequest(context, topology, reference, route.SourceEnvelope));
        if (compiled is BuiltInFirmwareSourceResult<CompiledComposition>.Refused)
        {
            issues = compiled.GetIssues();
            return false;
        }
        CompiledComposition composition = purpose == CtrlRamCompilationPurpose.InputInspection
            ? compiled.Require().RestrictToInputInspection() : compiled.Require();
        try
        {
            capability = resolution.Route!.BindCompilation(composition, route.ReportMetadataPlan,
                RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition, context.CommandPlan))
                .BindCtrlRamExecutionPlan(new AcceptedCtrlRamExecutionPlan(context.Selection,
                    context.FirmwareVersionWritePlan is null ? null : context.FirmwareVersionDraft, context.AdvisoryIssues));
        }
        catch (CompilationContextRefusalException exception)
        {
            issues = [new CompositionIssue(exception.Code, exception.Message, route.Identity.RouteId)];
            return false;
        }
        issues = [];
        return true;
    }
}
