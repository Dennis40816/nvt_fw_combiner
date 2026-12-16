// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Materializes only declared baseline inputs and verifies their frozen identities.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private sealed record PreparedInputs(Dictionary<string, string> Paths, Dictionary<string, byte[]> Bytes,
        JsonElement? MirrorCase = null);

    private static async Task<PreparedInputs> PrepareInputsAsync(
        IcRuleInventoryRoute route, JsonElement recipe, JsonElement capture, TempWorkspace workspace)
    {
        string kind = Text(recipe, "kind");
        if (recipe.TryGetProperty("missingInputs", out JsonElement missing) || kind == "private-native")
        {
            throw new OutputBytesUnavailableException(NotRunReason.InputsUnavailable,
                missing.ValueKind == JsonValueKind.Array ? string.Join("; ", missing.EnumerateArray().Select(static row => row.GetString()))
                    : "Private-native recipe has no repository input binding.");
        }
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        Dictionary<string, JsonElement> recorded = Index(capture.GetProperty("inputs"), "name");
        foreach ((string name, JsonElement input) in recorded)
        {
            string path = Text(input, "path");
            if (!path.StartsWith("testdata/golden/canonical/", StringComparison.Ordinal))
            {
                continue;
            }
            byte[] payload = ReadFile(RepositoryPaths.FromTestData(path.Split('/')[1..]));
            if (kind == "derived" && path.Contains("/standard-merge/", StringComparison.Ordinal) &&
                path.Contains("/expected/", StringComparison.Ordinal))
            {
                payload = StandardMergeTestSupport.PreviousBlankFill(route.IcId, payload);
            }
            RequireIdentity(input, payload, name);
            bytes.Add(name, payload);
        }
        if (kind is "synthetic" or "derived")
        {
            foreach (JsonElement spec in recipe.GetProperty("inputs").EnumerateArray())
            {
                string name = Text(spec, "name");
                byte[] payload = kind == "synthetic" ? SyntheticBytes(spec) : DerivedBytes(spec, bytes);
                if (recorded.TryGetValue(name, out JsonElement identity))
                {
                    RequireIdentity(identity, payload, name);
                }
                bytes.Add(name, payload);
            }
        }
        else if (kind != "native")
        {
            throw new OutputBytesUnavailableException(NotRunReason.UnsupportedRecipe, $"Unknown input kind: {kind}");
        }
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach ((string name, byte[] payload) in bytes)
        {
            paths.Add(name, workspace.Write($"input-{paths.Count}.bin", payload));
        }
        if (capture.TryGetProperty("base_build", out JsonElement baseBuild))
        {
            Dictionary<string, string> basePaths = BaseBuildPaths(route, recipe, paths);
            CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
                route.IcId, basePaths, false, TestContext.Current.CancellationToken);
            RequireRunSucceeded(result);
            byte[] reference = StandardMergeTestSupport.PreviousBlankFill(route.IcId, result.OutputBytes.Span);
            RequireIdentity(Assert.Single(baseBuild.GetProperty("outputs").EnumerateArray()), reference, "base_build");
            bytes.Add("reference-base", reference);
            paths.Add("reference-base", workspace.Write("reference-base.bin", reference));
        }
        return new PreparedInputs(paths, bytes);
    }

    private static Dictionary<string, string> BaseBuildPaths(
        IcRuleInventoryRoute route, JsonElement recipe, Dictionary<string, string> paths)
    {
        JsonElement fullBase = NativeExecutionRecipe(route, recipe).GetProperty("fullBaseRecipe");
        Assert.Equal("standard-merge", Text(fullBase, "workflowId"));
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["dp-input"] = paths[Text(fullBase, "dpArtifactId")],
            ["tp-input"] = paths[Text(fullBase, "tpArtifactId")],
        };
    }

    private static JsonElement NativeExecutionRecipe(IcRuleInventoryRoute route, JsonElement recipe)
    {
        JsonElement manifest = ReadCanonicalManifest();
        string caseId = recipe.TryGetProperty("caseId", out JsonElement declared) ? declared.GetString() ?? string.Empty
            : Text(Assert.Single(manifest.GetProperty("routeEvidence").EnumerateArray(),
                row => Text(row, "routeId") == route.RouteId), "caseId");
        HashSet<string> visited = new(StringComparer.Ordinal);
        while (visited.Add(caseId))
        {
            JsonElement entry = Assert.Single(manifest.GetProperty("cases").EnumerateArray(), row => Text(row, "caseId") == caseId);
            string path = RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root, Text(entry, "manifestPath"));
            using FileStream stream = File.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            if (document.RootElement.TryGetProperty("alias", out JsonElement alias))
            {
                caseId = Text(alias, "sourceCaseId");
                continue;
            }
            JsonElement authority = ReadJson("docs", "contracts", "v0916-parity-certification-v1.json");
            JsonElement[] executions = [.. authority.GetProperty("canonicalInputAuthority")
                .GetProperty("ctrlRamExecutionBindings").EnumerateArray().Where(row => Text(row, "caseId") == caseId)];
            return executions.Length == 0 ? default : Assert.Single(executions);
        }
        throw new InvalidDataException("Canonical case alias cycle.");
    }

    private static byte[] SyntheticBytes(JsonElement spec)
    {
        int length = InputSize(spec.GetProperty("size").GetInt32());
        bool fill = spec.TryGetProperty("fill", out JsonElement fillValue);
        bool pattern = spec.TryGetProperty("pattern", out JsonElement patternValue);
        if (fill == pattern)
        {
            throw new InvalidDataException("Synthetic input requires exactly one fill or pattern.");
        }
        byte[] bytes = new byte[length];
        int seed = fill ? fillValue.GetByte() : patternValue.GetProperty("seed").GetByte();
        int step = fill ? 0 : patternValue.GetProperty("step").GetByte();
        for (int offset = 0; offset < bytes.Length; offset++)
        {
            bytes[offset] = (byte)((seed + (offset % 256 * step)) % 256);
        }
        if (spec.TryGetProperty("overlays", out JsonElement overlays))
        {
            foreach (JsonElement overlay in overlays.EnumerateArray())
            {
                byte[] payload = Convert.FromHexString(Text(overlay, "hex"));
                CopyInput(payload, bytes, overlay.GetProperty("offset").GetInt32());
            }
        }
        return bytes;
    }

    private static byte[] DerivedBytes(JsonElement spec, Dictionary<string, byte[]> sources)
    {
        byte[] bytes = new byte[InputSize(spec.GetProperty("size").GetInt32())];
        bool[] covered = new bool[bytes.Length];
        foreach (JsonElement operation in spec.GetProperty("operations").EnumerateArray())
        {
            byte[] payload;
            switch (Text(operation, "kind"))
            {
                case "copy":
                    JsonElement source = operation.GetProperty("source");
                    string name = $"source:{Text(source, "caseId")}/{Text(source, "artifactId")}";
                    if (!sources.TryGetValue(name, out byte[]? original))
                    {
                        throw new OutputBytesUnavailableException(NotRunReason.InputsUnavailable, $"Missing certified derived source: {name}");
                    }
                    JsonElement range = operation.GetProperty("sourceRange");
                    Assert.Equal("repository-artifact", Text(range, "addressSpace"));
                    int start = range.GetProperty("start").GetInt32();
                    int end = range.GetProperty("endExclusive").GetInt32();
                    if (start < 0 || end <= start || end > original.Length)
                    {
                        throw new InvalidDataException("Derived repository-artifact range is outside [0, source.length).");
                    }
                    payload = original.AsSpan(start, end - start).ToArray();
                    break;
                case "fill":
                    payload = new byte[InputSize(operation.GetProperty("length").GetInt32())];
                    Array.Fill(payload, operation.GetProperty("value").GetByte());
                    break;
                case "literal":
                    payload = Convert.FromHexString(Text(operation, "hex"));
                    break;
                default:
                    throw new OutputBytesUnavailableException(NotRunReason.UnsupportedRecipe, "Unknown derived operation.");
            }
            JsonElement targets = operation.GetProperty("targetOrder");
            Assert.True(targets.GetArrayLength() > 0);
            Assert.Equal(operation.GetProperty("copyCount").GetInt32(), targets.GetArrayLength());
            foreach (JsonElement target in targets.EnumerateArray())
            {
                Assert.True(Text(target, "bank") is "a" or "b" or "none");
                int offset = target.GetProperty("start").GetInt32();
                CopyInput(payload, bytes, offset);
                Array.Fill(covered, true, offset, payload.Length);
            }
        }
        Assert.DoesNotContain(false, covered);
        return bytes;
    }

    private static int InputSize(int size)
    {
        return size is > 0 and <= 16 * 1024 * 1024 ? size : throw new InvalidDataException("Input size is outside [1, 16777216].");
    }

    private static void CopyInput(byte[] source, byte[] target, int start)
    {
        if (source.Length == 0 || start < 0 || checked((long)start + source.Length) > target.Length)
        {
            throw new InvalidDataException("Prepared-input range is outside [0, input.length).");
        }
        source.CopyTo(target.AsSpan(start));
    }

    private static void RequireIdentity(JsonElement identity, byte[] bytes, string name)
    {
        if ((identity.TryGetProperty("size", out JsonElement size) && size.GetInt64() != bytes.LongLength) ||
            !string.Equals(Text(identity, "sha256"), Hash(bytes), StringComparison.Ordinal))
        {
            throw new OutputBytesUnavailableException(NotRunReason.InputIdentityMismatch, $"Frozen input identity changed: {name}");
        }
    }

    private static byte[] ReadFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
