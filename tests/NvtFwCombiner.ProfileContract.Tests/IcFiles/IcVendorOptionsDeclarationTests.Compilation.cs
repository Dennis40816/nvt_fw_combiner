// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

public sealed partial class IcVendorOptionsDeclarationTests
{
    private static readonly Lazy<IcRuleCatalog> FooterCatalog = new(
        static () => IcFileAssertions.Success(IcFileTreeLoader.Load(Snapshot())));

    /// <summary>Each published flow admits the same finishing declaration without compiling another payload.</summary>
    public static TheoryData<string> FooterRoutes => [.. LoadFooterCatalog().VendorCapabilities[0].RouteIds];

    /// <summary>Every retained FlashCode route resolves its footer and filename mark.</summary>
    [Theory]
    [MemberData(nameof(FooterRoutes))]
    public void DeclaredRoutesResolveOneSharedFinishingStep(string routeId)
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (VendorFooterDefinition? footer, CompositionIssue? issue) = IcContractProjector.ResolveVendorFooter(
            catalog, routeId, new VendorFooterIntent("inx", "inx-footer", "checksum32"));
        Assert.Null(issue);
        Assert.Equal(new VendorFooterDefinition(0, "checksum32", "INX"), footer);
    }

    /// <summary>All five methods retain their declared code and algorithm.</summary>
    [Theory]
    [InlineData("checksum32", (byte)0)]
    [InlineData("crc32", (byte)1)]
    [InlineData("md5", (byte)2)]
    [InlineData("sha1", (byte)3)]
    [InlineData("sha256", (byte)4)]
    public void DeclaredMethodsRetainExactMetadata(string algorithm, byte code)
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (VendorFooterDefinition? footer, CompositionIssue? issue) = IcContractProjector.ResolveVendorFooter(
            catalog, catalog.VendorCapabilities[0].RouteIds[0], new VendorFooterIntent("inx", "inx-footer", algorithm));
        Assert.Null(issue);
        Assert.Equal(new VendorFooterDefinition(code, algorithm, "INX"), footer);
    }

    /// <summary>Intent admission reports stable error codes.</summary>
    [Theory]
    [InlineData("other", "inx-footer", "checksum32", "profile.ic.vendor-footer.route-not-declared")]
    [InlineData("inx", "other", "checksum32", "profile.ic.vendor-footer.route-not-declared")]
    [InlineData("inx", "inx-footer", "unknown", "profile.ic.vendor-footer.method-not-declared")]
    public void ForeignIntentIsRefused(string vendor, string capability, string algorithm, string expected)
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        (VendorFooterDefinition? footer, CompositionIssue? issue) = IcContractProjector.ResolveVendorFooter(
            catalog, catalog.VendorCapabilities[0].RouteIds[0], new VendorFooterIntent(vendor, capability, algorithm));
        Assert.Null(footer);
        Assert.Equal(expected, issue?.Code);
    }

    /// <summary>A TP-only work output is not a FlashCode and declares no footer.</summary>
    [Fact]
    public void TpOnlyRoutesDeclareNoFooter()
    {
        IcRuleCatalog catalog = LoadFooterCatalog();
        string[] tpOnly = [.. catalog.PublishedRoutes.Select(static route => route.RouteId)
            .Where(static id => id.Contains("-tp-work", StringComparison.Ordinal))];
        Assert.NotEmpty(tpOnly);
        Assert.All(tpOnly, routeId => Assert.Equal("profile.ic.vendor-footer.route-not-declared",
            IcContractProjector.ResolveVendorFooter(catalog, routeId,
                new VendorFooterIntent("inx", "inx-footer", "checksum32")).Issue?.Code));
    }

    private static IcRuleCatalog LoadFooterCatalog()
    {
        return FooterCatalog.Value;
    }
}
