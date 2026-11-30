// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Characterizes normalization and the colocated receipt trust boundary before the switch.</summary>
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>One file's raw newline representation cannot change its normalized identity or tree.</summary>
    [Fact]
    public void OneFileWithLfOrCrlfHasTheSameNormalizedHashAndLoadedTree()
    {
        const string path = "ic/nt51917.yaml";
        IcTreeResourceFixture lf = new();
        IcTreeResourceFixture crlf = new();
        string text = Encoding.UTF8.GetString(lf.Resources[BuiltInIcTreeSource.ResourcePrefix + path])
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        lf.Replace(path, Encoding.UTF8.GetBytes(text));
        crlf.Replace(path, Encoding.UTF8.GetBytes(text.Replace("\n", "\r\n", StringComparison.Ordinal)));

        lf.ResealRawFiles();
        crlf.ResealRawFiles();

        BuiltInIcTreeCapture first = IcTreeResourceFixture.Success(lf.Source().Capture());
        BuiltInIcTreeCapture second = IcTreeResourceFixture.Success(crlf.Source().Capture());

        Assert.NotEqual(lf.Resources[BuiltInIcTreeSource.ResourcePrefix + path], crlf.Resources[BuiltInIcTreeSource.ResourcePrefix + path]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))), first.FileHashes[path]);
        Assert.Equal(first.FileHashes[path], second.FileHashes[path]);
        Assert.Equal(first.Identity, second.Identity);
        Assert.Equal<IcFileSource>(first.Files, second.Files);
        Assert.Equivalent(IcTreeResourceFixture.Catalog(first), IcTreeResourceFixture.Catalog(second), strict: true);
    }

    /// <summary>Replacing a resource and its colocated receipt remains inside the release trust boundary.</summary>
    [Fact]
    public void ResourceAndReceiptReplacedTogetherAreAcceptedTodayBecauseReceiptIsInSameAssemblyOnlyReleaseIdentityProtects()
    {
        const string path = "schema/ic.schema.json";
        IcTreeResourceFixture fixture = new();
        BuiltInIcTreeCapture baseline = IcTreeResourceFixture.Success(fixture.Source().Capture());
        string original = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + path])
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        // The receipt sits in the same assembly, so only the release identity protects against replacement of both.
        fixture.ReplaceAndReseal(path, original + "\n");

        BuiltInIcTreeCapture replaced = IcTreeResourceFixture.Success(fixture.Source().Capture());

        Assert.NotEqual(baseline.FileHashes[path], replaced.FileHashes[path]);
        Assert.NotEqual(baseline.Files.First(static file => file.Path == path).Text,
            replaced.Files.First(static file => file.Path == path).Text);
        Assert.Equal(baseline.Identity, replaced.Identity);
        Assert.Equivalent(IcTreeResourceFixture.Catalog(baseline), IcTreeResourceFixture.Catalog(replaced), strict: true);
    }
}
