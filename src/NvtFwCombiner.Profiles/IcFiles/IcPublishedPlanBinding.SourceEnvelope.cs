// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial class IcPublishedPlanBinding
{
    internal static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)> CompileMapBound(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcRuleSelection selection, IcRuleCompileRequest request)
    {
        bool bindWholeInput = selection.Plan.Kind == ExperienceIds.StandardMerge && request.Inputs.Any(input =>
            IcRuleInputGeometry.WholeInputTemplateLength(selection, input.SlotId) is not null);
        IcFileResult<IcCompiledRulePlan>? compiled = bindWholeInput ? null : IcRuleCompiler.Compile(catalog, selection, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(failure.Error);
        }
        IcCompiledRulePlan? boundPlan = (compiled as IcFileResult<IcCompiledRulePlan>.Success)?.Value;
        if (boundPlan is { } exact && (selection.Plan.Kind is not (ExperienceIds.AbMerge or ExperienceIds.StandardMerge) ||
            exact.SourceEnvelope is null))
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success(
                (exact, Admit(route, declaration, exact.Plan, selection.Facts, catalog)));
        }
        // Verify the complete declared plan before binding its runtime extent.
        // The compiler owns that derivation; both fingerprints retain every
        // executable fact and no caller-supplied plan is rebound here.
        IcRuleCompileRequest templateRequest = request with
        {
            Inputs = [.. request.Inputs.Select(input => input with
            {
                Length = IcRuleInputGeometry.WholeInputTemplateLength(selection, input.SlotId) ??
                    (selection.Layout.SourceEnvelope is { } envelope && input.SlotId == envelope.Binding.SourceSlotId
                        ? selection.Layout.Size.Length!.Value : input.Length),
            })],
        };
        IcFileResult<IcCompiledRulePlan> template = IcRuleCompiler.Compile(catalog, selection, templateRequest);
        if (template is IcFileResult<IcCompiledRulePlan>.Failure templateFailure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(templateFailure.Error);
        }
        IcCompiledRulePlan templatePlan = ((IcFileResult<IcCompiledRulePlan>.Success)template).Value;
        IcPublishedPlanAdmission admission = Admit(route, declaration, templatePlan.Plan, selection.Facts, catalog);
        if (admission.Binding is null && boundPlan is null)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success((templatePlan, admission));
        }
        compiled = boundPlan is not null
            ? new IcFileResult<IcCompiledRulePlan>.Success(boundPlan)
            : request.Inputs.SequenceEqual(templateRequest.Inputs) ? template : IcRuleCompiler.Compile(catalog, selection, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure boundFailure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(boundFailure.Error);
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        string fingerprint = CompiledComposition.FingerprintRulePlan(plan.Plan);
        IcPublishedPlanBindingKind kind = StringComparer.Ordinal.Equals(fingerprint, declaration.V2PlanFingerprint)
            ? IcPublishedPlanBindingKind.Exact : IcPublishedPlanBindingKind.Runtime;
        return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success((plan,
            admission.Binding is null ? admission : new IcPublishedPlanAdmission(new IcPublishedPlanBinding(
                route, declaration, fingerprint, selection.Facts, catalog, kind), null)));
    }
}
