// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks vendor declarations through the canonical source reader.</summary>
public sealed partial class IcVendorOptionsDeclarationTests
{
    /// <summary>Only explicitly declared Standard Merge routes offer the footer, without changing any route.</summary>
    [Fact]
    public void AllStandardMergeRoutesAndOnlyThoseRoutesDeclareFooter()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(Snapshot()));
        IcVendorCapability capability = Assert.Single(catalog.VendorCapabilities);

        Assert.Equal(new IcVendor("inx", "panel-maker", "INX"), Assert.Single(catalog.Vendors));
        Assert.Equal(94, catalog.PublishedRoutes.Length);
        Assert.Equal(15, capability.RouteIds.Length);
        Assert.Equal(catalog.PublishedRoutes.Where(static route => route.Publication.Axes.WorkflowId == "standard-merge")
            .Select(static route => route.RouteId).Order(StringComparer.Ordinal), capability.RouteIds.Order(StringComparer.Ordinal));
        Assert.Equal(["checksum32", "crc32", "md5", "sha1", "sha256"], capability.Methods.Select(static method => method.Algorithm));
    }

    /// <summary>Missing optional declarations publish no vendor options.</summary>
    [Fact]
    public void UndeclaredCatalogOffersNothing()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(
            Snapshot().Where(static source => source.Path != "catalog/vendor-options.yaml")));

        Assert.Empty(catalog.Vendors);
        Assert.Empty(catalog.VendorCapabilities);
        Assert.Equal(94, catalog.PublishedRoutes.Length);
    }

    /// <summary>Unknown references and unsupported workflows fail with a typed source issue.</summary>
    [Theory]
    [InlineData("vendor: \"inx\"", "vendor: \"unknown\"", (int)IcFileErrorCode.DanglingReference)]
    [InlineData("method-table: \"tools/integrity-methods.yaml\"", "method-table: \"tools/missing.yaml\"", (int)IcFileErrorCode.DanglingReference)]
    [InlineData("type: \"appended-footer\"", "type: \"unknown\"", (int)IcFileErrorCode.InvalidField)]
    public void InvalidDeclarationsFailClosed(string before, string after, int expectedCode)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        IcFileSource[] sources = Change("catalog/vendor-options.yaml", before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), (IcFileErrorCode)expectedCode);

        Assert.Equal("catalog/vendor-options.yaml", error.SourcePath);
    }

    /// <summary>Unknown algorithms cannot be published merely because a table row exists.</summary>
    [Fact]
    public void UnknownMethodFailsClosed()
    {
        IcFileSource[] sources = Change("tools/integrity-methods.yaml", "algorithm: \"crc32\"", "algorithm: \"unknown\"");

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);
    }

    /// <summary>An unknown route cannot silently become an empty offer.</summary>
    [Fact]
    public void UnknownRouteFailsClosed()
    {
        IcFileSource[] sources = Snapshot();
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        string route = catalog.VendorCapabilities[0].RouteIds[0];

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(Change("catalog/vendor-options.yaml", route, "unknown-route")),
            IcFileErrorCode.DanglingReference);
    }

    /// <summary>Existing AB Merge and Replace routes are not admitted as footer offers.</summary>
    [Theory]
    [InlineData("ab-merge")]
    [InlineData("general-replace")]
    [InlineData("ctrlram-replace")]
    public void OtherWorkflowsFailClosed(string workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(Snapshot()));
        string route = catalog.PublishedRoutes.First(route => route.Publication.Axes.WorkflowId == workflow).RouteId;

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(Change("catalog/vendor-options.yaml",
            catalog.VendorCapabilities[0].RouteIds[0], route)), IcFileErrorCode.InvalidField);
    }

    private static IcFileSource[] Snapshot()
    {
        string root = RepositoryPaths.FromRepositoryRoot("profiles", "ic-files");
        return [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(static path => path.EndsWith(".yaml", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal))
            .Where(static path => !path.EndsWith("ic-files.lock.yaml", StringComparison.Ordinal))
            .Select(path => Read(root, path))];
    }

    private static IcFileSource Read(string root, string path)
    {
        using StreamReader reader = File.OpenText(path);
        return new IcFileSource(Path.GetRelativePath(root, path).Replace('\\', '/'), reader.ReadToEnd());
    }

    private static IcFileSource[] Change(string path, string before, string after)
    {
        return [.. Snapshot().Select(source => source.Path == path
            ? source with { Text = source.Text.Replace(before, after, StringComparison.Ordinal) } : source)];
    }
}
