// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Domain;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static class StoredGeneralMergeExpectations
{
    internal static JsonObject Get(string method, string key)
    {
        JsonNode root = JsonNode.Parse(IcRuleGoldenExecutionTests.ReadPath(RepositoryPaths.FromRepositoryRoot(
            "tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles", "V2Expectations", "general-merge-v2-expectations.json")))!;
        return Assert.IsType<JsonObject>(root["methods"]![method]![key]);
    }

    internal static void Equal<T>(JsonObject expected, string field, T actual)
    {
        JsonNode? value = JsonSerializer.SerializeToNode(actual);
        Assert.True(JsonNode.DeepEquals(expected[field], value),
            $"{field}: stored={expected[field]}, actual={value}");
    }

    internal static string HashJson<T>(T value)
    {
        return CanonicalSha256.Compute(JsonSerializer.SerializeToUtf8Bytes(value));
    }
}
