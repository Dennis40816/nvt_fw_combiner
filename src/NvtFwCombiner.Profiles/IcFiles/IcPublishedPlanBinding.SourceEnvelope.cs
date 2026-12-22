// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial class IcPublishedPlanBinding
{
    internal static IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)> CompileMapBound(
        IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleCatalog catalog,
        IcRuleSelection selection, IcRuleCompileRequest request)
    {
        // Verify the complete declared plan before binding its runtime extent.
        // The compiler owns that derivation; both fingerprints retain every
        // executable fact and no caller-supplied plan is rebound here.
        bool mapBound = selection.Plan.Traits.IsMapBound;
        IcRuleCompileRequest templateRequest = !mapBound ? request with { OutputFillByte = null } : request with
        {
            OutputFillByte = null,
            Inputs = [.. request.Inputs.Select(input => input with
            {
                Length = selection.Layout.SourceEnvelope is { } envelope && input.SlotId == envelope.Binding.SourceSlotId
                    ? selection.Layout.Size.Length!.Value
                    : IcRuleInputGeometry.WholeInputTemplateLength(selection, input.SlotId) ??
                        (selection.Plan.Initial.Length is { LongestInputLength: true } &&
                            selection.Layout.Inputs.TryGetValue(input.SlotId, out IcInput? inputDeclaration)
                            ? IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(
                                inputDeclaration, selection.Plan.Mark).Length : input.Length),
            })],
        };
        IcRuleSelection templateSelection = mapBound && selection.Facts.ContainsKey("tp-ic-count")
            ? IcDocument.Value(IcRuleSelector.Select(catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts))
            : selection;
        IcFileResult<IcCompiledRulePlan> template = IcRuleCompiler.Compile(catalog, templateSelection, templateRequest);
        if (template is IcFileResult<IcCompiledRulePlan>.Failure templateFailure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(templateFailure.Error);
        }
        IcCompiledRulePlan templatePlan = ((IcFileResult<IcCompiledRulePlan>.Success)template).Value;
        IcPublishedPlanAdmission admission = Admit(route, declaration, templatePlan.Plan, selection.Facts, catalog);
        if (admission.Binding is null || (request.Inputs.SequenceEqual(templateRequest.Inputs) &&
            selection.Facts.SequenceEqual(templateSelection.Facts) &&
            (request.OutputFillByte is null || request.OutputFillByte == templatePlan.Plan.OutputInitialization.FillByte)))
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success((templatePlan, admission));
        }
        IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(catalog, selection, request);
        if (compiled is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure(failure.Error);
        }
        IcCompiledRulePlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)compiled).Value;
        string fingerprint = CompiledComposition.FingerprintRulePlan(plan.Plan);
        IcPublishedPlanBindingKind kind = StringComparer.Ordinal.Equals(fingerprint, declaration.V2PlanFingerprint)
            ? IcPublishedPlanBindingKind.Exact : IcPublishedPlanBindingKind.Runtime;
        return new IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success((plan,
            new IcPublishedPlanAdmission(new IcPublishedPlanBinding(
                route, declaration, fingerprint, selection.Facts, catalog, kind), null)));
    }
}
