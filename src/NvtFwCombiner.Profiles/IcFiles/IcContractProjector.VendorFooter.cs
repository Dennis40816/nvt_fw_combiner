// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // The admitted off plan is the authority for the unchanged prefix. The same
    // compiler derives both plans; the host receives exactly the enabled result.
    internal static IcFileResult<CompiledComposition> CompileVendorFooterHost(IcRuleCatalog catalog,
        IcRuleSelection selection, IcRuleCompileRequest request, CompiledComposition admitted)
    {
        IcFileResult<IcCompiledRulePlan> enabled = IcRuleCompiler.Compile(catalog, selection, request);
        if (enabled is IcFileResult<IcCompiledRulePlan>.Failure enabledFailure)
        {
            return new IcFileResult<CompiledComposition>.Failure(enabledFailure.Error);
        }
        IcFileResult<IcCompiledRulePlan> baseline = IcRuleCompiler.Compile(catalog, selection, request with { FooterIntent = null });
        if (baseline is IcFileResult<IcCompiledRulePlan>.Failure baselineFailure)
        {
            return new IcFileResult<CompiledComposition>.Failure(baselineFailure.Error);
        }
        if (CompiledComposition.FingerprintRulePlan(((IcFileResult<IcCompiledRulePlan>.Success)baseline).Value.Plan) !=
            CompiledComposition.FingerprintRulePlan(admitted.Plan))
        {
            return new IcFileResult<CompiledComposition>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                selection.Plan.Mark, "rule.compile.current-plan-mismatch"));
        }
        CompositionPlan plan = ((IcFileResult<IcCompiledRulePlan>.Success)enabled).Value.Plan;
        CompiledComposition composition = CompositionOperationAdmission.MaterializeComposition(plan, admitted.V2Details,
            admitted.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable);
        if (admitted.Eligibility == CompiledCompositionEligibility.InputInspectionOnly)
        {
            composition = composition.RestrictToInputInspection();
        }
        return new IcFileResult<CompiledComposition>.Success(admitted.CapabilityFingerprint is { } fingerprint
            ? composition.BindCapabilityFingerprint(fingerprint) : composition);
    }
}
