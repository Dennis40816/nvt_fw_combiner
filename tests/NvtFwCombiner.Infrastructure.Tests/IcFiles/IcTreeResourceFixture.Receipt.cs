// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

internal sealed partial class IcTreeResourceFixture
{
    internal void EditReceipt(Action<JsonObject> edit)
    {
        JsonObject receipt = Assert.IsType<JsonObject>(JsonNode.Parse(Resources[BuiltInIcTreeSource.ReceiptName]));
        edit(receipt);
        Resources[BuiltInIcTreeSource.ReceiptName] = Encoding.UTF8.GetBytes(receipt.ToJsonString());
    }
    internal void ResealRawFiles()
    {
        EditReceipt(receipt =>
        {
            foreach (JsonNode? node in Assert.IsType<JsonArray>(receipt["Files"]))
            {
                JsonObject entry = Assert.IsType<JsonObject>(node);
                string path = entry["Path"]!.GetValue<string>();
                byte[] raw = Resources[BuiltInIcTreeSource.ResourcePrefix + path];
                entry["Length"] = raw.Length;
                entry["RawSha256"] = Convert.ToHexStringLower(SHA256.HashData(raw));
            }
        });
    }

}
