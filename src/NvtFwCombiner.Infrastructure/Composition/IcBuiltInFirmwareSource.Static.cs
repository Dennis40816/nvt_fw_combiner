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
        if (Publication.ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(association);
        }
        if (Publication.FindDynamicPublication(identity) is not { } row || row.Facts.FindSelection(declaration) is not { } selected)
        {
            return Missing<IcPublishedPlanBinding>($"Routes[{identity.RouteId}].ExactSelection");
        }
        BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result =
            CompilePublishedPlan(row.Route, selected, request);
        return result is BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused failure
            ? new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused(failure.Refusal)
            : new BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Available(result.Require().Binding);
    }

    private BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> CompilePublishedPlan(
        IcPublishedRoute row, IcCatalogSelectedFacts selected, IcRuleCompileRequest request)
    {
        IcFileResult<IcCompiledRulePlan> compiled = _compileStaticPlan(selected.SourceCatalog, selected.Selection, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            IcFileError error = compileFailure.Error;
            return new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, error.Subject ?? "PublishedPlan.Compilation", error)
            {
                CompilationIssues = error.CompilationIssues,
            });
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(row, selected.Declaration, plan.Plan,
            selected.SelectionFacts, selected.SourceCatalog);
        return admission.Binding is { } binding
            ? new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Available((plan, binding))
            : new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected,
                $"Routes[{row.RouteId}].CompilationContract.IcPolicyFingerprintBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
    }
}
