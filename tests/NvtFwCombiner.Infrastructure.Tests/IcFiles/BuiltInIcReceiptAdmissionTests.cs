// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Checks raw receipt custody independently of normalized H1 and H3 identity.</summary>
public sealed class BuiltInIcReceiptAdmissionTests
{
    /// <summary>A single changed raw byte fails before semantic parsing.</summary>
    [Fact]
    public void SingleChangedByteFailsClosed()
    {
        const string path = "schema/ic.schema.json";
        IcTreeResourceFixture fixture = new();
        byte[] bytes = [.. fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + path]];
        bytes[0] ^= 1;
        fixture.Replace(path, bytes);

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.HashMismatch);
    }

    /// <summary>Receipt rows are ordered even when resource enumeration is not.</summary>
    [Fact]
    public void ReorderedReceiptRowsFailClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt =>
        {
            JsonArray files = Assert.IsType<JsonArray>(receipt["Files"]);
            JsonNode? first = files[0];
            files.RemoveAt(0);
            files.Add(first);
        });

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.ReceiptOrderMismatch);
    }

    /// <summary>A correct hash cannot hide a false declared raw length.</summary>
    [Fact]
    public void IncorrectReceiptLengthFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt =>
        {
            JsonNode entry = Assert.IsType<JsonArray>(receipt["Files"])[0]!;
            entry["Length"] = entry["Length"]!.GetValue<int>() + 1;
        });

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.ReceiptLengthMismatch);
    }

    /// <summary>Missing raw-byte authority cannot fall back to normalized hashes.</summary>
    [Fact]
    public void MissingRawHashFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt =>
        {
            JsonObject entry = Assert.IsType<JsonObject>(Assert.IsType<JsonArray>(receipt["Files"])[0]);
            _ = entry.Remove("RawSha256");
        });

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>An empty declared inventory is never an admitted built-in source.</summary>
    [Fact]
    public void EmptyReceiptSetFailsClosed()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt => receipt["Files"] = new JsonArray());

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>An empty assembly inventory cannot satisfy a nonempty receipt.</summary>
    [Fact]
    public void EmptyResourceSetFailsClosed()
    {
        IcTreeResourceFixture fixture = new()
        {
            NamesOverride = [BuiltInIcTreeSource.ReceiptName],
        };

        BuiltInIcTreeSourceRefusalTests.Refusal(fixture, BuiltInIcTreeRefusalCode.MissingResource);
    }

    /// <summary>The package identity hashes the exact admitted receipt bytes.</summary>
    [Fact]
    public void ReceiptDigestEqualsEmbeddedDocumentHashRegardlessOfResourceEnumerationOrder()
    {
        IcTreeResourceFixture fixture = new();
        fixture.NamesOverride = [.. fixture.Resources.Keys.Reverse()];
        string expected = Convert.ToHexStringLower(SHA256.HashData(fixture.Resources[BuiltInIcTreeSource.ReceiptName]));

        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(fixture.Source().Capture());

        Assert.Equal(expected, capture.ReceiptSha256);
    }
}
