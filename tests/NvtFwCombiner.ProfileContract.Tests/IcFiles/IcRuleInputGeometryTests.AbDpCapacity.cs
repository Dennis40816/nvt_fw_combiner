// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks AB DP admission through the existing input geometry owner.</summary>
public sealed partial class IcRuleInputGeometryTests
{
    /// <summary>AB output growth retains the shared DP capacity admission and rejects a truncated input.</summary>
    [Theory]
    [InlineData("nt51950", "nt51950-ab-merge-512k-ab-merge-banks-unbounded", 0x80000)]
    [InlineData("nt51950", "nt51950-ab-merge-1024k-ab-merge-banks-unbounded", 0x100000)]
    [InlineData("nt51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks-overlay", 0x100000)]
    public void AbDpRetainsSharedInputCapacity(string ic, string layoutId, int capacity)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(layoutId);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcInput input = catalog.Ics["ic/" + ic + ".yaml"].Layouts[layoutId].Inputs["dp-ab-input"];

        Assert.Equal<long>([capacity], input.Sizes);
        Assert.Equal("reject", input.TooShort);
        AddressSpace exact = IcRuleInputGeometry.CreateRuleInputAddressSpace(input, input.Id, capacity, new SourceMark(1, 1));
        Assert.Equal<long>([capacity], exact.AllowedInputLengths);
        IcBindingException error = Assert.Throws<IcBindingException>(() =>
            IcRuleInputGeometry.CreateRuleInputAddressSpace(input, input.Id, 8, new SourceMark(1, 1)));
        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal(input.Id, error.Error.Subject);
    }
}
