// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises partial-family Common and container-tail AB staging.</summary>
public sealed partial class IcRuleBankCombinerTests
{
    /// <summary>Explicit non-Common layouts retain their container tail and B processor write coordinates.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-merge-desay@nt51950-ab-desay-single-1024k", 1)]
    [InlineData("NT51950", "nt51950-ab-merge-desay@nt51950-ab-desay-cascade-1024k", 2)]
    [InlineData("NT51951", "nt51951-ab-merge-desay@nt51951-ab-desay-1024k", 1)]
    public void ContainerTailSurvivesBankStaging(string ic, string binding, int count)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding, count);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, IcRuleBankTestSupport.MergeRequest(selection, catalog)));

        Assert.Equal(0x100000, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(new ByteRange(0x80000, 0x80000), selection.Layout.Regions["dp-container-tail"].Range);
        Assert.Equal(new ByteRange(0, 0x100000), compiled.Plan.OrderedOperations[0].TargetRange);
        CompositionOperation processor = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Equal("ab-combiner-work", processor.TargetSpaceId);
        Assert.Equal<ByteRange>([new(0x4A100, 4), new(0x4A110, 4), new(0x4A130, 4)], processor.DeclaredWriteRanges);
        Assert.Equal<string>(["a-bank", "b-bank"], processor.ExternalProcessorInvocation!.StagedArtifactBindings.Select(static artifact => artifact.ArtifactId));
        Assert.Equal(new ByteRange(0, 0x40000), processor.ExternalProcessorInvocation.StagedArtifactBindings[0].SourceRange);
        Assert.Equal(new ByteRange(0x40000, 0x40000), processor.ExternalProcessorInvocation.StagedArtifactBindings[1].SourceRange);
    }

    /// <summary>A missing external resolution prevents AB staging from becoming an executable plan.</summary>
    [Fact]
    public void MissingAbCombinerResolutionFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950",
            "nt51950-ab-merge-desay@nt51950-ab-desay-single-1024k");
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
