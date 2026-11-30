// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Preserves the IC receipt field through the canonical strict manifest boundary.</summary>
public sealed partial class FileSystemManagedVersionRepositoryTests
{
    /// <summary>The installer DTO retains the release's exact receipt identity.</summary>
    [Fact]
    public void CanonicalManifestRetainsEmbeddedIcReceiptDigest()
    {
        string digest = new('e', 64);
        byte[] bytes = CreateReleaseManifest("1.3.0", ReceiptManifestPayloads(),
            mutateManifest: manifest => manifest["embeddedIcReceiptSha256"] = digest);

        bool accepted = ManagedPackageVerifier.TryReadCanonicalManifest(bytes,
            ManagedAppVersion.Parse("1.3.0"), archivePaths: null, out ReleaseManifestDocument? parsed);

        Assert.True(accepted);
        Assert.Equal(digest, Assert.IsType<ReleaseManifestDocument>(parsed).EmbeddedIcReceiptSha256);
    }

    /// <summary>Wrong digest shape is rejected by the same schema used for installation.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void MalformedEmbeddedIcReceiptDigestFailsCanonicalManifestAdmission(string? digest)
    {
        byte[] bytes = CreateReleaseManifest("1.3.0", ReceiptManifestPayloads(),
            mutateManifest: manifest => manifest["embeddedIcReceiptSha256"] = digest);

        bool accepted = ManagedPackageVerifier.TryReadCanonicalManifest(bytes,
            ManagedAppVersion.Parse("1.3.0"), archivePaths: null, out _);

        Assert.False(accepted);
    }

    /// <summary>Reading old manifests neither requires nor invents an IC receipt.</summary>
    [Fact]
    public void HistoricalManifestWithoutReceiptRemainsAdmissibleAndSerializesWithoutNewField()
    {
        byte[] bytes = CreateReleaseManifest("1.2.5", ReceiptManifestPayloads());
        Assert.True(ManagedPackageVerifier.TryReadCanonicalManifest(bytes,
            ManagedAppVersion.Parse("1.2.5"), archivePaths: null, out ReleaseManifestDocument? parsed));
        ReleaseManifestDocument manifest = Assert.IsType<ReleaseManifestDocument>(parsed);

        byte[] serialized = JsonSerializer.SerializeToUtf8Bytes(manifest,
            VersionManagementJsonContext.Default.ReleaseManifestDocument);
        using JsonDocument document = JsonDocument.Parse(serialized);

        Assert.Null(manifest.EmbeddedIcReceiptSha256);
        Assert.False(document.RootElement.TryGetProperty("embeddedIcReceiptSha256", out _));
    }

    private static Dictionary<string, byte[]> ReceiptManifestPayloads()
    {
        return new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["NvtFwCombiner.exe"] = [1],
            ["external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe"] = [2],
            ["THIRD-PARTY-NOTICES.txt"] = [3],
            ["LICENSE.txt"] = [4],
            ["README.txt"] = [5],
            ["docs/contracts/canonical-capability-policy-v1.json"] = [6],
            ["profiles/built-in/package-trust-index.json"] = [7],
        };
    }
}
