// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> ReadStaticProduct(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        if (ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(association);
        }
        IcPublishedRoute? row = FindDynamicPublication(identity);
        CanonicalCapabilityPolicyRoute? policy = _policy.Value.Routes.FirstOrDefault(route => route.Identity == identity);
        if (row is null || policy is null)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CanonicalPublication");
        }
        if (identity.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge) ||
            row.Publication.Selections.Length != 1)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticSelection");
        }
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(_catalog.Value.Require(),
            identity.IcId, declaration.BindingId, declaration.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return IcBuiltInFirmwarePublication.StaticProjectionFailure<CanonicalCompiledRoute>(identity, selectionFailure.Error);
        }
        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        if (selection.Ic.SourcePath != declaration.SourcePath || selection.Layout.Id != declaration.LayoutId ||
            selection.Plan.Id != declaration.PlanId || selection.Plan.Kind != identity.WorkflowId)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].ExactSelection");
        }
        if (row.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope");
        }
        if (_compilation.IsRuntimeDynamic(identity))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticSelection");
        }
        try
        {
            return CompileStaticProduct(identity, row, declaration, selection);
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
        CapabilityRouteIdentity identity, IcPublishedRoute row,
        IcCatalogSelectionDeclaration declaration, IcRuleSelection selection)
    {
        if (row.Profiles is not [IcPublishedProfile { StaticTrace: not null }])
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticTrace");
        }
        IcRuleCompileRequest request = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
        BuiltInFirmwareSourceResult<IcPublishedPlanBinding> admission = CompilePublishedPlanBinding(identity, declaration, request);
        if (admission is BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        IcPublishedPlanBinding binding = admission.Require();
        BuiltInFirmwareSourceResult<IcCatalogRouteFacts> joined = ReadRuntimeSelections(identity, [binding]);
        if (joined is BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused joinRefusal)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(joinRefusal.Refusal);
        }
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(_catalog.Value.Require(), selection, request);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return IcBuiltInFirmwarePublication.StaticProjectionFailure<CanonicalCompiledRoute>(identity, compileFailure.Error);
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        return !binding.Matches(identity.RouteId, joined.Require().Selections[0]) ||
            binding.PlanFingerprint != CompiledComposition.FingerprintRulePlan(compiled.Plan)
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.CurrentPlanBinding")
            : row.Profiles is not [IcPublishedProfile profile] || identity.IcCountVariant != "selector-free"
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticProfile/Topology")
            : Publication.MaterializeStaticProduct(identity, profile, selection, compiled, request, binding);
    }
}
