// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    // Compile before policy join: unknown facts remain unchanged, and only the
    // exact declared current-plan equality can supply the ADR 0087 exception.
    internal BuiltInFirmwareSourceResult<IcPublishedPlanBinding> CompilePublishedPlanBinding(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request)
    {
        BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result =
            CompilePublishedPlan(identity, declaration, request);
        return result is BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused refused
            ? new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Available(result.Require().Binding);
    }

    private BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> CompilePublishedPlan(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcRuleCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(refused.Refusal);
        }
        if (ValidateDeclaredAssociation() is { } associationRefusal)
        {
            return new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(associationRefusal);
        }
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute? row = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId);
        if (row is null || row.Publication.Axes != new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId,
            identity.IcCountVariant, identity.MapVariant))
        {
            return Missing<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>($"Routes[{identity.RouteId}].ExactSelection");
        }
        IcCatalogSelectionDeclaration? canonical = row.Publication.Selections.FirstOrDefault(candidate =>
            IcBuiltInFirmwarePublication.SameDynamicDeclaration(candidate, declaration));
        if (canonical is null)
        {
            return Missing<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>($"Routes[{identity.RouteId}].ExactSelection");
        }
        declaration = canonical;
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, identity.IcId,
            declaration.BindingId, declaration.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return RejectPlanBinding(selectionFailure.Error, BuiltInFirmwareSourceRefusalKind.SelectionRejected);
        }
        IcFileResult<IcCompiledRulePlan> compiled = _compileStaticPlan(catalog,
            ((IcFileResult<IcRuleSelection>.Success)selected).Value, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return RejectPlanBinding(compileFailure.Error, BuiltInFirmwareSourceRefusalKind.CompilationRejected);
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(row, declaration, plan.Plan,
            ((IcFileResult<IcRuleSelection>.Success)selected).Value.Facts, catalog);
        return admission.Binding is { } binding
            ? new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Available((plan, binding))
            : new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected,
                $"Routes[{identity.RouteId}].CompilationContract.IcPolicyFingerprintBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
    }

    private static BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused RejectPlanBinding(
        IcFileError error, BuiltInFirmwareSourceRefusalKind kind)
    {
        return new(new(kind, error.Subject ?? "PublishedPlan.Compilation", error)
        {
            CompilationIssues = error.CompilationIssues,
        });
    }
}
