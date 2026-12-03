// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial class IcPublishedPlanBinding
{
    internal static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)> CompileMapBound(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcRuleSelection selection, IcRuleCompileRequest request)
    {
        IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(catalog, selection, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(failure.Error);
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        if (selection.Plan.Kind != ExperienceIds.AbMerge || plan.SourceEnvelope is not { } envelope)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success(
                (plan, Admit(route, declaration, plan.Plan, selection.Facts, catalog)));
        }

        // Verify the complete declared plan before binding its runtime extent.
        // The compiler owns that derivation; both fingerprints retain every
        // executable fact and no caller-supplied plan is rebound here.
        IcRuleCompileRequest templateRequest = request with
        {
            Inputs = [.. request.Inputs.Select(input => input.SlotId == envelope.SourceSlotId
                ? input with { Length = envelope.LayoutTemplateCapacity } : input)],
        };
        IcFileResult<IcCompiledRulePlan> template = IcRuleCompiler.Compile(catalog, selection, templateRequest);
        if (template is IcFileResult<IcCompiledRulePlan>.Failure templateFailure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(templateFailure.Error);
        }
        IcPublishedPlanAdmission admission = Admit(route, declaration,
            ((IcFileResult<IcCompiledRulePlan>.Success)template).Value.Plan, selection.Facts, catalog);
        string fingerprint = CompiledComposition.FingerprintRulePlan(plan.Plan);
        IcPublishedPlanBindingKind kind = StringComparer.Ordinal.Equals(fingerprint, declaration.V2PlanFingerprint)
            ? IcPublishedPlanBindingKind.Exact : IcPublishedPlanBindingKind.Runtime;
        IcPublishedPlanBinding binding = new(route, declaration, fingerprint, selection.Facts, catalog, kind);
        if (admission.Binding is not null && kind == IcPublishedPlanBindingKind.Runtime &&
            binding.RuntimeIntegrityError(selection) is { } unknown)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(unknown);
        }
        return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success((plan,
            admission.Binding is null ? admission : new IcPublishedPlanAdmission(binding, null)));
    }
}
