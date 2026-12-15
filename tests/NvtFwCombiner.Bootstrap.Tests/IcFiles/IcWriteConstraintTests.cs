// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves physical write authority independently of authoring visibility.</summary>
public sealed class IcWriteConstraintTests
{
    /// <summary>Hidden processor-owned headers retain the family-declared physical write constraint.</summary>
    [Theory]
    [InlineData("ic/nt51917.yaml", "nt51927-ctrlram-fw141-single-tp-work-212k", "header-crc-023c")]
    [InlineData("ic/nt51923.yaml", "nt51923-ctrlram-fw141-single-tp-work-240k", "header-crc-0018")]
    [InlineData("ic/nt51925.yaml", "nt51925-ctrlram-fw141-single-tp-work-192k", "header-crc-18")]
    [InlineData("ic/nt51926.yaml", "nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count1", "header-crc-18")]
    [InlineData("ic/nt51927.yaml", "nt51927-ctrlram-fw141-single-tp-work-212k", "header-crc-023c")]
    [InlineData("ic/nt51928.yaml", "nt51928-ctrlram-fw141-single-tp-work-212k", "header-crc-023c")]
    [InlineData("ic/nt51929.yaml", "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929", "header-crc-7100")]
    [InlineData("ic/nt51950.yaml", "nt51950-ctrlram-fw200-single-tp-work", "header-crc-a11c")]
    [InlineData("ic/nt51951.yaml", "nt51951-ctrlram-fw200-single-tp-work", "header-crc-a11c")]
    public void HiddenHeaderRetainsExplicitPhysicalConstraint(string source, string layout, string region)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(region);
        IcRegion declaration = IcRuleRouteComparisonFixture.LoadCatalog().Ics[source].Layouts[layout].Regions[region];

        FirmwareRegion projected = IcContractProjector.ProjectRegion(declaration, declaration.Mark);

        Assert.Equal("hidden", declaration.Access);
        Assert.Equal("explicit-range", declaration.WriteConstraint);
        Assert.Equal(FirmwareWriteConstraint.ExplicitRange, projected.WriteConstraint);
        Assert.Equal(declaration.Range, projected.Range);
    }

    /// <summary>An unsupported physical constraint produces a typed refusal rather than a permissive default.</summary>
    [Fact]
    public void UnknownPhysicalConstraintFailsClosed()
    {
        IcRegion declaration = Header() with { WriteConstraint = "unknown" };

        IcBindingException failure = Assert.Throws<IcBindingException>(() =>
            IcContractProjector.ProjectRegion(declaration, declaration.Mark));

        Assert.Equal(IcFileErrorCode.InvalidField, failure.Error.Code);
        Assert.Equal("write-constraint", failure.Error.Subject);
    }

    /// <summary>A forbidden physical declaration remains forbidden even when authoring access is explicit.</summary>
    [Fact]
    public void AuthoringAccessCannotOverridePhysicalDenial()
    {
        IcRegion declaration = Header() with { Access = "explicit", WriteConstraint = "forbidden" };

        FirmwareRegion projected = IcContractProjector.ProjectRegion(declaration, declaration.Mark);

        Assert.Equal(FirmwareWriteConstraint.Forbidden, projected.WriteConstraint);
    }

    private static IcRegion Header()
    {
        return IcRuleRouteComparisonFixture.LoadCatalog().Ics["ic/nt51926.yaml"]
            .Layouts["nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count1"].Regions["header-crc-18"];
    }
}
