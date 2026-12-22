// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Pins receipt presence, format, version and inventory limits.</summary>
public sealed partial class BuiltInIcTreeSourceRefusalTests
{
    /// <summary>The receipt is required even when every tree resource is present.</summary>
    [Fact]
    public void MissingReceiptFailsWithMissingResource()
    {
        IcTreeResourceFixture fixture = new();
        _ = fixture.Resources.Remove(BuiltInIcTreeSource.ReceiptName);

        Refusal(fixture, BuiltInIcTreeRefusalCode.MissingResource);
    }

    /// <summary>An unsupported receipt schema version cannot be admitted.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void WrongReceiptSchemaVersionFailsWithInvalidReceipt(int version)
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(receipt => receipt["SchemaVersion"] = version);

        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>Receipt tree digests must use the canonical lowercase SHA-256 format.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("not-a-tree-digest")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void MalformedTreeDigestFailsWithInvalidReceipt(string digest)
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(receipt => receipt["TreeDigest"] = digest);

        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }

    /// <summary>A receipt entry cannot assert the presence of an absent resource.</summary>
    [Fact]
    public void ReceiptEntryWithoutResourceFailsWithMissingResource()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt => Assert.IsType<JsonArray>(receipt["Files"]).Add(new JsonObject
        {
            ["Path"] = "ic/absent.yaml",
            ["RawSha256"] = new string('0', 64),
            ["Length"] = 1,
            ["Sha256"] = new string('0', 64),
            ["Locked"] = true,
        }));

        Refusal(fixture, BuiltInIcTreeRefusalCode.MissingResource);
    }

    /// <summary>The receipt cannot admit more than the declared 128-file limit.</summary>
    [Fact]
    public void MoreThan128ReceiptFilesFailsWithInvalidReceipt()
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(static receipt =>
        {
            JsonArray files = Assert.IsType<JsonArray>(receipt["Files"]);
            while (files.Count <= BuiltInIcTreeSource.MaximumFileCount)
            {
                files.Add(new JsonObject
                {
                    ["Path"] = $"ic/extra-{files.Count}.yaml",
                    ["Sha256"] = new string('0', 64),
                    ["Locked"] = true,
                });
            }
        });

        Refusal(fixture, BuiltInIcTreeRefusalCode.InvalidReceipt);
    }
}
