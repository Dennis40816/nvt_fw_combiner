// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Locks fill request defaults and typed selector refusal at the byte boundary.</summary>
public sealed class IcRequestedFillByteTests
{
    /// <summary>Omitting fill selects the shared FF default before compilation.</summary>
    [Fact]
    public void GeneralMergeInheritsSharedFillDefault()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51926", "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(1))
                .Add("setting.requested-output-length", IcFactValue.String("0x4"))));
        Assert.Equal(IcFactValue.Integer(255), selection.Facts["setting.requested-fill-byte"]);
        Assert.Equal((byte)0xFF, selection.Plan.Initial.Fill);
    }

    /// <summary>The selector refuses out-of-range integers and hexadecimal text without coercion.</summary>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(256, false)]
    [InlineData(0, true)]
    public void GeneralMergeRefusesInvalidFill(int fill, bool wrongKind)
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFactValue value = wrongKind ? IcFactValue.String("0xA5") : IcFactValue.Integer(fill);
        IcFileError error = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(1))
                .Add("setting.requested-output-length", IcFactValue.String("0x4"))
                .Add("setting.requested-fill-byte", value)),
            IcFileErrorCode.InvalidField);
        Assert.Equal("setting.requested-fill-byte", error.Subject);
    }
}
