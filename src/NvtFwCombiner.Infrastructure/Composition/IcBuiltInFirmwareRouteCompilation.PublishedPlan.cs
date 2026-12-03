// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> CompilePublishedPlan(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcCatalogSelectionDeclaration declaration,
        IcRuleSelection selection, IcRuleCompileRequest request, bool specializeLogicalOutput)
    {
        if ((row.Publication.Axes.WorkflowId != Domain.Composition.ExperienceIds.CtrlRamReplace && !specializeLogicalOutput) || row.DynamicPublication is null ||
            request.FirmwareVersionEdit is not null)
        {
            return BindExact(row, declaration, selection, IcRuleCompiler.Compile(_source.Catalog.Require(), selection, request));
        }
        BuiltInFirmwareSourceResult<IcRuntimePlanAuthority> authority = _source.ReadRuntimeAuthority(identity);
        return authority is BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused refused
            ? new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(refused.Refusal)
            : DynamicCompositionResult(IcPublishedPlanBinding.Admit(row, declaration, _source.Catalog.Require(),
                _source.Capture.Capture!.Identity, authority.Require(), request,
                row.Publication.Axes.WorkflowId == Domain.Composition.ExperienceIds.GeneralMerge
                    ? selection.Facts.Where(pair => row.RequestFacts.Contains(pair.Key, StringComparer.Ordinal)).ToImmutableDictionary()
                    : selection.Facts.Except(declaration.Facts)
                        .Where(pair => pair.Key == "ic-count" || row.RequestFacts.Contains(pair.Key, StringComparer.Ordinal)).ToImmutableDictionary()));
    }

    private BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> CompilePublishedPlan(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcCatalogSelectionDeclaration declaration,
        IcBankReplaceCompileRequest request, ImmutableDictionary<string, IcFactValue>? requestFacts)
    {
        BuiltInFirmwareSourceResult<IcRuntimePlanAuthority> authority = _source.ReadRuntimeAuthority(identity);
        return authority is BuiltInFirmwareSourceResult<IcRuntimePlanAuthority>.Refused refused
            ? new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(refused.Refusal)
            : DynamicCompositionResult(IcPublishedPlanBinding.Admit(row, declaration, _source.Catalog.Require(),
                _source.Capture.Capture!.Identity, authority.Require(), request, requestFacts));
    }

    private BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> BindExact(
        IcPublishedRoute row, IcCatalogSelectionDeclaration declaration, IcRuleSelection selection, IcFileResult<IcCompiledRulePlan> result)
    {
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return DynamicFailure<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>(failure.Error);
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(row, declaration, compiled.Plan, selection.Facts, _source.Catalog.Require());
        return admission.Binding is { } binding
            ? new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Available((compiled, binding))
            : new BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.CanonicalPlanBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
    }
}
