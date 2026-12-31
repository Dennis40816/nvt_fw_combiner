// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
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
