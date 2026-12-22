// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Checks the shared cross-language H3 encoding vector.</summary>
public sealed partial class BuiltInIcTreeSourceTests
{
    /// <summary>The C# H3 encoding matches the fixed vector also checked by the Python owner.</summary>
    [Fact]
    public void TreeDigestMatchesSharedPythonVectorIncludingUnicodeScalarOrder()
    {
        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(
            "tests", "NvtFwCombiner.Infrastructure.Tests", "IcFiles", "tree-digest-vector.json"));
        using JsonDocument vector = JsonDocument.Parse(stream);
        Dictionary<string, string> hashes = vector.RootElement.GetProperty("Hashes").EnumerateObject()
            .ToDictionary(static property => property.Name,
                static property => Assert.IsType<string>(property.Value.GetString()), StringComparer.Ordinal);
        string version = Assert.IsType<string>(vector.RootElement.GetProperty("LoaderSemanticVersion").GetString());

        byte[] payload = BuiltInIcTreeSource.TreeDigestPayload(hashes, version);

        Assert.Equal(vector.RootElement.GetProperty("PayloadByteCount").GetInt32(), payload.Length);
        Assert.Equal(vector.RootElement.GetProperty("Digest").GetString(),
            Convert.ToHexStringLower(SHA256.HashData(payload)));
    }
}
