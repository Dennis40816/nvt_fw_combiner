// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Binds published bank relocation traces to their declared parent without replanning bytes.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>Normalize and restore retain the parent operation identity and all executable facts.</summary>
    [Fact]
    public void BankRelocationTraceUsesTheDeclaredParentOperations()
    {
        (IcRuleSelection selection, CompositionPlan plan, CompositionPlan parent) = BankTracePlans();

        CompositionPlan projected = IcFileAssertions.Success(IcContractProjector.ProjectBankRelocationTrace(
            selection, plan, parent, [("a-bank", "ab-replace/a-bank/work"), ("b-bank", "ab-replace/b-bank/work")]));

        Assert.Equal<string>([.. parent.OrderedOperations.Where(static operation => operation.Kind == CompositionOperationKind.TransformScalar)
                .Select(static operation => "b-bank/normalize/" + operation.OperationId),
            .. parent.OrderedOperations.Where(static operation => operation.Kind == CompositionOperationKind.TransformScalar)
                .Select(static operation => "b-bank/restore/" + operation.OperationId)],
            projected.OrderedOperations.Where(static operation => operation.Kind == CompositionOperationKind.TransformScalar)
                .Select(static operation => operation.OperationId));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(plan), CompiledComposition.FingerprintRulePlan(projected));
    }

    /// <summary>A missing parent relocation cannot acquire an identity from an address or index guess.</summary>
    [Fact]
    public void BankRelocationTraceWithoutItsParentFailsClosed()
    {
        (IcRuleSelection selection, CompositionPlan plan, CompositionPlan parent) = BankTracePlans();
        parent = new CompositionPlan(parent.Initializations, parent.OutputSpaceId, parent.AddressSpaces,
            parent.OrderedOperations.Where(static operation => operation.Kind != CompositionOperationKind.TransformScalar));

        IcFileError error = IcFileAssertions.Failure(IcContractProjector.ProjectBankRelocationTrace(
            selection, plan, parent, [("a-bank", "ab-replace/a-bank/work"), ("b-bank", "ab-replace/b-bank/work")]),
            IcFileErrorCode.MissingFact);

        Assert.Equal("Context.ReferenceBanks.RelocationTrace", error.Subject);
    }

    /// <summary>Partial banks retain their header normalization and bind only the restored relocation.</summary>
    [Fact]
    public void PartialBankRelocationTraceRetainsHeaderNormalization()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(
            "NT51950", 1, "nt51950-ab-merge-512k");
        CompositionPlan plan = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request)).Plan;
        IcRuleSelection merge = IcRuleBankTestSupport.Select(catalog, "NT51950", "nt51950-ab-merge@nt51950-ab-merge-512k");
        CompositionPlan parent = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, merge,
            IcRuleBankTestSupport.MergeRequest(merge, catalog))).Plan;

        CompositionPlan projected = IcFileAssertions.Success(IcContractProjector.ProjectBankRelocationTrace(
            selection, plan, parent, [("a-bank", "ab-replace/a-bank/work"), ("b-bank", "ab-replace/b-bank/work")]));

        Assert.Equal<string>(plan.OrderedOperations.Where(static operation => operation.OperationId.Contains("/normalize/header-", StringComparison.Ordinal))
                .Select(static operation => operation.OperationId),
            projected.OrderedOperations.Where(static operation => operation.OperationId.Contains("/normalize/header-", StringComparison.Ordinal))
                .Select(static operation => operation.OperationId));
        Assert.Contains(projected.OrderedOperations, static operation => operation.OperationId == "b-bank/restore/relocate-tpb-diff-for-b-bank");
        Assert.DoesNotContain(projected.OrderedOperations, static operation => operation.OperationId.Contains("bank-address-", StringComparison.Ordinal));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(plan), CompiledComposition.FingerprintRulePlan(projected));
    }

    private static (IcRuleSelection Selection, CompositionPlan Plan, CompositionPlan Parent) BankTracePlans()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        CompositionPlan plan = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, Request(catalog, selection))).Plan;
        IcRuleSelection merge = IcRuleBankTestSupport.Select(catalog, "NT51929", "nt51929-ab-merge@nt51929-ab-merge-512k");
        CompositionPlan parent = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, merge,
            IcRuleBankTestSupport.MergeRequest(merge))).Plan;
        return (selection, plan, parent);
    }
}
