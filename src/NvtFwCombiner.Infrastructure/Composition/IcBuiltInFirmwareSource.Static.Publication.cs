// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<CanonicalCompiledRoute> ReadCompiledRoute(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        if (Publication.ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(association);
        }
        if (Publication.FindDynamicPublication(identity) is not { } published || Publication.FindPolicy(identity) is not { } policy)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CanonicalPublication");
        }
        (IcPublishedRoute row, IcCatalogRouteFacts facts) = published;
        if (row.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope");
        }
        if (identity.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge) ||
            IcBuiltInFirmwareRouteCompilation.IsRuntimeDynamic(row, facts))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticSelection");
        }
        IcRuleSelection selection = facts.Selections[0].Selection;
        try
        {
            return CompileStaticProduct(policy, row, facts);
        }
        catch (IcBindingException exception)
        {
            return IcBuiltInFirmwarePublication.StaticProjectionFailure<CanonicalCompiledRoute>(identity, exception.Error);
        }
        catch (ArgumentException exception)
        {
            return IcBuiltInFirmwarePublication.StaticProjectionFailure<CanonicalCompiledRoute>(identity, new IcFileError(
                IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, "StaticProduct", exception.Message));
        }
        catch (OverflowException)
        {
            return IcBuiltInFirmwarePublication.StaticProjectionFailure<CanonicalCompiledRoute>(identity, new IcFileError(
                IcFileErrorCode.RangeOverflow, selection.Plan.Mark, "StaticProduct"));
        }
    }

    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> CompileStaticProduct(
        CanonicalCapabilityPolicyRoute policy, IcPublishedRoute row, IcCatalogRouteFacts facts)
    {
        CapabilityRouteIdentity identity = policy.Identity;
        IcRuleSelection selection = facts.Selections[0].Selection;
        if (row.Profiles is not [IcPublishedProfile { StaticTrace: not null } profile])
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticTrace");
        }
        IcRuleCompileRequest request = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
        BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> admission =
            CompilePublishedPlan(row, facts.Selections[0], request);
        if (admission is BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        (IcCompiledRulePlan compiled, IcPublishedPlanBinding binding) = admission.Require();
        BuiltInFirmwareSourceResult<IcCatalogRouteFacts> joined = JoinRuntimeSelections(policy, facts, [binding]);
        return joined is BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused joinRefusal
            ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(joinRefusal.Refusal)
            : !binding.Matches(identity.RouteId, joined.Require().Selections[0])
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.CurrentPlanBinding")
            : identity.IcCountVariant != "selector-free"
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticProfile/Topology")
            : Publication.MaterializeStaticProduct(identity, profile, selection, compiled, request, binding);
    }
}
