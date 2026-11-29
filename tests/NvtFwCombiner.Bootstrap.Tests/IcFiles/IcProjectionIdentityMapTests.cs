// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises comparison aliases loaded from the IC tree rather than a parallel test table.</summary>
public sealed class IcProjectionIdentityMapTests
{
    /// <summary>A missing or incorrect alias reports the exact identity difference.</summary>
    [Theory]
    [InlineData(false, "header-crc-offset18-output")]
    [InlineData(true, "wrong-product-view")]
    public void MissingOrWrongAliasReportsExactViewDifference(bool wrongAlias, string actualId)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcFacts ic = catalog.Ics["ic/nt51926.yaml"];
        const string currentId = "header-crc-offset18-output";
        ImmutableDictionary<string, string> aliases = wrongAlias
            ? ic.IdentityAliases.SetItem(currentId, actualId) : ic.IdentityAliases.Remove(currentId);
        IcProjectionIdentityMap identities = new(aliases);
        CompiledResolvedPhysicalView expected = View("header-crc-18-output");

        CompiledResolvedPhysicalView actual = identities.View(View(currentId));

        Assert.Equal(new PlanDifference("View.ViewId", "header-crc-18-output", actualId),
            IcContractStructuralComparer.FirstDifference(expected, actual, "View"));
    }

    /// <summary>The admitted alias restores the product identity and records precisely what was consumed.</summary>
    [Fact]
    public void TreeAliasRestoresViewIdentityWithoutChangingOtherFacts()
    {
        IcProjectionIdentityMap identities = new(IcRuleRouteComparisonFixture.LoadCatalog().Ics["ic/nt51926.yaml"].IdentityAliases);

        CompiledResolvedPhysicalView actual = identities.View(View("header-crc-offset18-output"));

        Assert.Null(IcContractStructuralComparer.FirstDifference(View("header-crc-18-output"), actual, "View"));
        Assert.Equal(["header-crc-offset18-output"], identities.Used);
        Assert.Equal("normal-ctrlram-output", identities.Identity("normal-ctrlram-output"));
    }

    private static CompiledResolvedPhysicalView View(string id)
    {
        FirmwareRegion region = new("image", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
            new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange);
        return new CompiledResolvedPhysicalView(id, "output-image", region.Range, [region]);
    }
}
