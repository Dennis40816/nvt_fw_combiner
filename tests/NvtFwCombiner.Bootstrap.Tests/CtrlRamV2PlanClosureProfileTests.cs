using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Proves supported CtrlRAM runtime plans compile only their declared topology and byte authority.</summary>
public sealed partial class CtrlRamV2PlanClosureProfileTests
{

    private static GoldenArtifact RequireArtifact(
        IEnumerable<GoldenArtifact> artifacts,
        string fileName)
    {
        return Assert.Single(
            artifacts,
            artifact => StringComparer.Ordinal.Equals(artifact.FileName, fileName));
    }

    private static JsonElement RequireArtifactById(JsonElement goldenCase, string artifactId)
    {
        return Assert.Single(
            goldenCase.GetProperty("artifacts").EnumerateArray(),
            artifact => StringComparer.Ordinal.Equals(
                artifact.GetProperty("artifactId").GetString(),
                artifactId));
    }

    private static GoldenArtifact LoadGoldenArtifact(JsonElement entry)
    {
        string path = RepositoryPaths.ManifestPath(CanonicalGoldenTestData.Root, entry);
        byte[] bytes = File.ReadAllBytes(path);
        string sha256 = entry.GetProperty("sha256").GetString()!;
        Assert.Equal(entry.GetProperty("size").GetInt64(), bytes.LongLength);
        Assert.Equal(sha256, Hash(bytes));
        return new GoldenArtifact(
            entry.GetProperty("artifactId").GetString()!,
            entry.GetProperty("role").GetString()!,
            entry.GetProperty("originalFileName").GetString()!,
            entry.GetProperty("sourceRole").GetString()!,
            path,
            sha256,
            bytes);
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private sealed record GoldenArtifact(
        string ArtifactId,
        string Role,
        string FileName,
        string SourceRole,
        string Path,
        string ManifestSha256,
        byte[] Bytes);
}
