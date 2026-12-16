// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks fixed-layout DP capacity admission through the existing geometry owner.</summary>
public sealed partial class IcRuleInputGeometryTests
{
    /// <summary>Each fixed Standard Merge layout admits exactly its declared DP capacity.</summary>
    [Theory]
    [InlineData("NT51950", "256k", 0x40000)]
    [InlineData("NT51950", "512k", 0x80000)]
    [InlineData("NT51950", "1024k", 0x100000)]
    [InlineData("NT51951", "512k", 0x80000)]
    [InlineData("NT51951", "1024k", 0x100000)]
    public void StandardMergeDpCapacityRetainsExactInputContract(string icId, string suffix, int capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection) = SelectDpCapacity(icId, suffix);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(capacity)));

        Assert.Equal<long?>(capacity, selection.Layout.Size.Length);
        Assert.Equal<long>([capacity], selection.Layout.Inputs["dp-input"].Sizes);
        AddressSpace dp = Assert.Single(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "dp-input");
        Assert.Equal(capacity, dp.Length);
        Assert.Equal<long>([capacity], dp.AllowedInputLengths);
        Assert.Equal(InputOversizePolicy.Reject, dp.InputOversizePolicy);
        Assert.Null(dp.InputPaddingByte);
    }

    /// <summary>
    /// DP capacity minus or plus one byte is refused by the canonical IC-rule compiler, except on NT51951's 512k
    /// template layout (Q291), which compiles it with the nonstandard-size warning.
    /// </summary>
    [Theory]
    [InlineData("NT51950", "512k", 0x80000, -1)]
    [InlineData("NT51950", "512k", 0x80000, 1)]
    [InlineData("NT51950", "1024k", 0x100000, -1)]
    [InlineData("NT51950", "1024k", 0x100000, 1)]
    [InlineData("NT51951", "512k", 0x80000, -1)]
    [InlineData("NT51951", "512k", 0x80000, 1)]
    [InlineData("NT51951", "1024k", 0x100000, -1)]
    [InlineData("NT51951", "1024k", 0x100000, 1)]
    public void StandardMergeRejectsDpOneByteOutsideCapacity(string icId, string suffix, int capacity, int delta)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection) = SelectDpCapacity(icId, suffix);

        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(checked(capacity + delta)));
        if (icId == "NT51951" && suffix == "512k")
        {
            SourceEnvelopeExtent envelope = Assert.IsType<SourceEnvelopeExtent>(IcFileAssertions.Success(result).SourceEnvelope);
            Assert.Equal(capacity + delta, envelope.ActualOutputLength);
            Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", envelope.UnexpectedLengthIssueCode);
            return;
        }

        IcFileError error = IcFileAssertions.Failure(result, IcFileErrorCode.InvalidField);

        Assert.Equal("dp-input", error.Subject);
        Assert.Equal(selection.Plan.Mark, error.Mark);
    }

    /// <summary>The template layout keeps the product envelope and its warning for a nonstandard DP length.</summary>
    [Theory]
    [InlineData("NT51950", -1)]
    [InlineData("NT51950", 1)]
    [InlineData("NT51951", -1)]
    [InlineData("NT51951", 1)]
    public void StandardMergeTemplateDeclaresNonstandardDpLength(string icId, int delta)
    {
        ArgumentNullException.ThrowIfNull(icId);
        int capacity = icId == "NT51951" ? 0x80000 : 0x40000;
        (IcRuleCatalog catalog, IcRuleSelection selection) = SelectDpCapacity(icId, icId == "NT51951" ? "512k" : "256k");

        IcCompiledRulePlan plan = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(checked(capacity + delta))));

        SourceEnvelopeExtent envelope = Assert.IsType<SourceEnvelopeExtent>(plan.SourceEnvelope);
        Assert.Equal(capacity + delta, envelope.ActualOutputLength);
        Assert.Equal(capacity, envelope.LayoutTemplateCapacity);
        Assert.Equal<long>(icId == "NT51951" ? [0x80000L, 0x100000L] : [0x40000L, 0x80000L, 0x100000L], envelope.ExpectedOuterLengths);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", envelope.UnexpectedLengthIssueCode);
    }

    /// <summary>Clone sources keep the existing V2 length contract while exact-size admission remains enforced.</summary>
    [Fact]
    public void ExactCloneSourceKeepsExistingAddressSpaceContract()
    {
        AddressSpace space = IcRuleInputGeometry.CreateRuleInputAddressSpace(
            Declaration("reject"), "input", 2, new SourceMark(1, 1), isCloneSource: true);

        Assert.Equal(2, space.Length);
        Assert.Empty(space.AllowedInputLengths);
        Assert.Null(space.InputPaddingByte);
        Assert.Equal(InputOversizePolicy.Reject, space.InputOversizePolicy);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) SelectDpCapacity(string icId, string suffix)
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        string profile = icId.ToLowerInvariant();
        string binding = $"{profile}-standard-merge-dp-perspective@{profile}-standard-merge-{suffix}";
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, icId, binding,
            new Dictionary<string, IcFactValue>
            {
                ["dp-input"] = IcFactValue.String("present"),
                ["tp-input"] = IcFactValue.String("present"),
                ["ic-count"] = IcFactValue.Integer(1),
            }));
        return (catalog, selection);
    }

    private static IcRuleCompileRequest DpCapacityRequest(int length)
    {
        return new IcRuleCompileRequest(
            [new IcResolvedInput("dp-input", "dp-input", length),
             new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
    }
}
