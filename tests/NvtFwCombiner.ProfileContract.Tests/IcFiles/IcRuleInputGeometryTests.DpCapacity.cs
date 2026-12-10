// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks fixed-layout DP capacity admission through the existing geometry owner.</summary>
public sealed partial class IcRuleInputGeometryTests
{
    /// <summary>Every former capacity uses the retained template without an execution length limit.</summary>
    [Theory]
    [InlineData("NT51950", "256k", 0x40000)]
    [InlineData("NT51950", "512k", 0x80000)]
    [InlineData("NT51950", "1024k", 0x100000)]
    [InlineData("NT51951", "256k", 0x40000)]
    [InlineData("NT51951", "512k", 0x80000)]
    [InlineData("NT51951", "1024k", 0x100000)]
    public void StandardMergeDpCapacityRetainsExactInputContract(string icId, string suffix, int capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection) = SelectDpCapacity(icId, suffix);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(capacity)));

        Assert.Equal<long?>(icId == "NT51951" ? 0x80000 : 0x40000, selection.Layout.Size.Length);
        Assert.Empty(selection.Layout.Inputs["dp-input"].Sizes);
        AddressSpace dp = Assert.Single(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "dp-input");
        Assert.Equal(capacity, dp.Length);
        // The plan is compiled for the captured DP, so it admits exactly that whole-file length.
        Assert.Equal<long>([capacity], dp.AllowedInputLengths);
        Assert.Equal(InputOversizePolicy.Reject, dp.InputOversizePolicy);
        Assert.Null(dp.InputPaddingByte);
    }

    /// <summary>The former capacity boundaries preserve the complete DP source without padding or truncation.</summary>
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

        int length = checked(capacity + delta);
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(length)));

        Assert.Equal(length, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(length, Assert.Single(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "dp-input").Length);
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
        (IcRuleCatalog catalog, IcRuleSelection selection) = SelectDpCapacity(icId, "256k");

        IcCompiledRulePlan plan = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, DpCapacityRequest(checked(0x40000 + delta))));

        SourceEnvelopeExtent envelope = Assert.IsType<SourceEnvelopeExtent>(plan.SourceEnvelope);
        Assert.Equal(0x40000 + delta, envelope.ActualOutputLength);
        Assert.Equal(icId == "NT51951" ? 0x80000 : 0x40000, envelope.LayoutTemplateCapacity);
        Assert.Equal([0x40000L, 0x80000L, 0x100000L], envelope.ExpectedOuterLengths);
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
        suffix = icId == "NT51951" ? "512k" : "256k";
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
