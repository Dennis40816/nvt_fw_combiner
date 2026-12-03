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
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(refused.Refusal);
        }
        if (ValidateDeclaredAssociation() is { } associationRefusal)
        {
            return new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(associationRefusal);
        }
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute? row = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId);
        if (row is null || row.Publication.Axes != new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId,
            identity.IcCountVariant, identity.MapVariant))
        {
            return Missing<IcPublishedPlanBinding>($"Routes[{identity.RouteId}].ExactSelection");
        }
        IcCatalogSelectionDeclaration? canonical = row.Publication.Selections.FirstOrDefault(candidate =>
            candidate.SourcePath == declaration.SourcePath && candidate.BindingId == declaration.BindingId &&
            candidate.LayoutId == declaration.LayoutId && candidate.PlanId == declaration.PlanId &&
            candidate.V2PlanFingerprint == declaration.V2PlanFingerprint && candidate.Facts.Count == declaration.Facts.Count &&
            candidate.Facts.All(pair => declaration.Facts.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value));
        if (canonical is null)
        {
            return Missing<IcPublishedPlanBinding>($"Routes[{identity.RouteId}].ExactSelection");
        }
        declaration = canonical;
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, identity.IcId,
            declaration.BindingId, declaration.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return RejectPlanBinding(selectionFailure.Error, BuiltInFirmwareSourceRefusalKind.SelectionRejected);
        }
        IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(catalog,
            ((IcFileResult<IcRuleSelection>.Success)selected).Value, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return RejectPlanBinding(compileFailure.Error, BuiltInFirmwareSourceRefusalKind.CompilationRejected);
        }
        IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(row, declaration,
            ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value.Plan,
            ((IcFileResult<IcRuleSelection>.Success)selected).Value.Facts, catalog);
        return admission.Binding is { } binding
            ? new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Available(binding)
            : new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected,
                $"Routes[{identity.RouteId}].CompilationContract.IcPolicyFingerprintBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
    }

    private static BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused RejectPlanBinding(
        IcFileError error, BuiltInFirmwareSourceRefusalKind kind)
    {
        return new(new(kind, error.Subject ?? "PublishedPlan.Compilation", error));
    }
}
