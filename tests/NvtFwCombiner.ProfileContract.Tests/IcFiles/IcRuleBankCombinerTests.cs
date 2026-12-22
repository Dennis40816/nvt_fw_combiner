// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises partial-family Common AB staging.</summary>
public sealed partial class IcRuleBankCombinerTests
{
    /// <summary>A missing external resolution prevents AB staging from becoming an executable plan.</summary>
    [Fact]
    public void MissingAbCombinerResolutionFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950",
            "nt51950-ab-merge@nt51950-ab-merge-512k");
        IcRuleCompileRequest request = IcRuleBankTestSupport.MergeRequest(selection, catalog) with { Processors = [] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);
    }

    /// <summary>Common partial-family layouts use their declared B-bank base rather than a second bank table.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-merge@nt51950-ab-merge-512k", 1, 0x40000)]
    [InlineData("NT51950", "nt51950-ab-merge-cascade@nt51950-ab-merge-1024k", 2, 0x80000)]
    [InlineData("NT51951", "nt51951-ab-merge@nt51951-ab-merge-1024k", 1, 0x80000)]
    public void CommonPartialFamilyRetainsDeclaredBankBase(string ic, string binding, int count, long bankBase)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding, count);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection, catalog)));

        CompositionOperation relocation = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.TransformScalar);
        Assert.Equal(new System.Numerics.BigInteger(bankBase), relocation.ScalarTransform!.Addend);
        Assert.Equal(bankBase * 2, compiled.Plan.OutputInitialization.Capacity);
    }
}
