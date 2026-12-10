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
    /// <summary>Replaces one locked file and reseals its lock row, both receipt rows and the tree digest.</summary>
    internal void ReplaceAndResealTree(string path, string text)
    {
        const string lockPath = "ic-files.lock.yaml";
        string previous = Convert.ToHexStringLower(SHA256.HashData(Resources[BuiltInIcTreeSource.ResourcePrefix + path]));
        string lockText = Encoding.UTF8.GetString(Resources[BuiltInIcTreeSource.ResourcePrefix + lockPath]);
        string next = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        string changedLock = lockText.Replace(previous, next, StringComparison.Ordinal);
        Assert.NotEqual(lockText, changedLock);
        ReplaceAndReseal(path, text);
        ReplaceAndReseal(lockPath, changedLock);
        EditReceipt(static receipt =>
        {
            Dictionary<string, string> hashes = receipt["Files"]!.AsArray()
                .Where(static node => node!["Locked"]!.GetValue<bool>())
                .ToDictionary(static node => node!["Path"]!.GetValue<string>(),
                    static node => node!["Sha256"]!.GetValue<string>(), StringComparer.Ordinal);
            receipt["TreeDigest"] = Convert.ToHexStringLower(SHA256.HashData(
                BuiltInIcTreeSource.TreeDigestPayload(hashes, receipt["LoaderSemanticVersion"]!.GetValue<string>())));
        });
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
