using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class CliGoldenByteEvidence
{
    internal static string ArtifactPath(JsonElement goldenCase, string artifactId)
    {
        return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(goldenCase, artifactId));
    }

    internal static async Task<BuildEvidence> BuildAsync(
        TempWorkspace workspace, string name, string[] arguments, bool automaticName = false)
    {
        string reportPath = workspace.PathFor(name + ".json");
        string outputPath = workspace.PathFor(name + ".bin");
        string[] looseFiles = arguments[0] == "ab-merge" ? ["--loose-files"] : [];
        string[] destination = automaticName
            ? ["--bundle-parent", workspace.Root, "--bundle-name", name]
            : [.. looseFiles, "--output", outputPath];
        CliRunResult result = await CliTestHarness.RunAsync(
            [.. arguments, .. destination, "--report", reportPath], TestContext.Current.CancellationToken);
        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
        JsonElement report = document.RootElement.Clone();
        if (automaticName)
        {
            outputPath = workspace.PathFor(Path.Combine(name, report.GetProperty("Output").GetProperty("FileName").GetString()!));
        }

        byte[] bytes = File.ReadAllBytes(outputPath);
        Assert.True(report.GetProperty("Output").GetProperty("Committed").GetBoolean());
        Assert.Equal(bytes.LongLength, report.GetProperty("Output").GetProperty("Size").GetInt64());
        Assert.Equal(report.GetProperty("Output").GetProperty("Sha256").GetString(), Hash(bytes));
        return new(bytes, report);
    }

    internal static ByteRange Range(JsonElement range)
    {
        return new(range.GetProperty("Start").GetInt64(), range.GetProperty("Length").GetInt64());
    }

    internal static ByteRange TargetRange(JsonElement report, string operationId)
    {
        JsonElement operation = Assert.Single(report.GetProperty("Operations").EnumerateArray(),
            operation => operation.GetProperty("OperationId").GetString() == operationId);
        Assert.Equal("Succeeded", operation.GetProperty("Status").GetString());
        return Range(operation.GetProperty("TargetRange"));
    }

    internal static void EqualRange(byte[] expected, byte[] actual, ByteRange range)
    {
        Assert.InRange(range.EndExclusive, 1, expected.LongLength);
        Assert.InRange(range.EndExclusive, 1, actual.LongLength);
        GoldenAssert.AssertEqualsGolden(expected.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray(),
            actual.AsSpan(checked((int)range.Start), checked((int)range.Length)).ToArray());
    }

    internal static void EqualGolden(JsonElement goldenCase, byte[] actual)
    {
        JsonElement artifact = CanonicalGoldenTestData.Artifact(goldenCase, "expected-output");
        GoldenAssert.AssertEqualsGolden(File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact)), actual);
        Assert.Equal(artifact.GetProperty("sha256").GetString(), Hash(actual));
    }

    internal static string Hash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>Reads command arguments relative to their working directory.</summary>
    internal static string[][] ReadNormalizedArguments(JsonElement session)
    {
        return [
            .. session.GetProperty("ExecutedCommands").EnumerateArray().Select(command =>
            {
                string workingDirectory = command.GetProperty("WorkingDirectory").GetString()!;
                return command.GetProperty("Arguments").EnumerateArray()
                    .Select(argument => argument.GetString()!)
                    .Select(argument => Path.IsPathRooted(argument)
                        ? Path.GetRelativePath(workingDirectory, argument).Replace('\\', '/')
                        : argument.Replace('\\', '/'))
                    .ToArray();
            }),
        ];
    }

    /// <summary>Counts byte differences outside the allowed ranges.</summary>
    internal static long CountDifferencesOutside(
        ReadOnlySpan<byte> expected,
        ReadOnlySpan<byte> actual,
        IReadOnlyList<ByteRange> allowed)
    {
        long count = 0;
        for (int index = 0; index < Math.Min(expected.Length, actual.Length); index++)
        {
            count += expected[index] != actual[index] && !allowed.Any(range => range.Contains(index)) ? 1 : 0;
        }

        return count + Math.Abs(expected.Length - actual.Length);
    }

    /// <summary>Counts byte differences in the specified range.</summary>
    internal static long CountDifferences(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, ByteRange range)
    {
        long count = 0;
        for (int index = checked((int)range.Start); index < checked((int)range.EndExclusive); index++)
        {
            count += expected[index] == actual[index] ? 0 : 1;
        }

        return count;
    }

    /// <summary>Reads and validates an owner artifact.</summary>
    internal static OwnerArtifact ReadArtifact(string root, JsonElement entry)
    {
        string path = RepositoryPaths.ManifestPath(root, entry);
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(entry.GetProperty("size").GetInt64(), bytes.LongLength);
        Assert.Equal(entry.GetProperty("sha256").GetString(), Hash(bytes));
        return new(
            entry.GetProperty("originalFileName").GetString()!,
            entry.GetProperty("path").GetString()!,
            entry.GetProperty("sourceRole").GetString()!,
            path,
            bytes);
    }

    /// <summary>Reads byte ranges ordered by their starting offset.</summary>
    internal static ByteRange[] ReadRanges(JsonElement operation, string propertyName)
    {
        return [
            .. operation.GetProperty(propertyName).EnumerateArray()
                .Select(range => new ByteRange(range.GetProperty("Start").GetInt64(), range.GetProperty("Length").GetInt64()))
                .OrderBy(static range => range.Start),
        ];
    }

    /// <summary>Reads the external processor operations from a report.</summary>
    internal static JsonElement[] ReadProcessorSessions(JsonElement report)
    {
        return [
            .. report.GetProperty("Operations").EnumerateArray().Where(operation =>
                StringComparer.Ordinal.Equals(operation.GetProperty("Kind").GetString(), "RunExternalProcessor")),
        ];
    }

    /// <summary>Reads the profile identity from a serialized report.</summary>
    internal static string ReadProfileId(string reportJson)
    {
        using JsonDocument report = JsonDocument.Parse(reportJson);
        return report.RootElement.GetProperty("ProfileId").GetString()!;
    }

    /// <summary>Maps the required owner artifacts to CtrlRAM input slots.</summary>
    internal static Dictionary<string, string> CreateSlotPaths(Func<string, OwnerArtifact> require, string referencePath)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = referencePath,
            ["replace-ctrlram-normal"] = require("Normal_Ctrlram.bin").Path,
            ["replace-ctrlram-vn"] = require("VN_Ctrlram.bin").Path,
            ["replace-ctrlram-nf"] = require("NF_Ctrlram.bin").Path,
        };
    }

    /// <summary>Requires one external processor operation in a report.</summary>
    internal static JsonElement ReadProcessorSession(JsonElement report)
    {
        return Assert.Single(
            report.GetProperty("Operations").EnumerateArray(),
            operation => StringComparer.Ordinal.Equals(
                operation.GetProperty("Kind").GetString(),
                "RunExternalProcessor"));
    }

    /// <summary>Counts byte differences including unmatched trailing bytes.</summary>
    internal static long CountDifferences(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        return CountDifferences(expected, actual, new ByteRange(0, Math.Min(expected.Length, actual.Length))) +
            Math.Abs(expected.Length - actual.Length);
    }

    /// <summary>Reads the artifacts for the specified owner case.</summary>
    internal static OwnerCase ReadOwnerCase(string caseId)
    {
        string root = CanonicalGoldenTestData.Root;
        JsonElement caseElement = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        OwnerArtifact[] artifacts = [
            .. caseElement.GetProperty("artifacts").EnumerateArray()
                .Select(item => ReadArtifact(root, item)),
        ];
        return new OwnerCase(
            artifacts,
            artifacts.Single(static artifact => artifact.Role == "standard-merge-dp-input"),
            artifacts.Single(static artifact => artifact.Role == "standard-merge-tp-input"),
            artifacts.Single(static artifact => artifact.Role == "expected-final-output"));
    }

    /// <summary>Checks the owner differences and physical input ranges.</summary>
    internal static void AssertOwnerDifferenceClassification(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual,
        ByteRange nfRange, ByteRange normalRange, ByteRange vnRange, ByteRange headerCopyRange)
    {
        ByteRange[] crcWords = [new(0xA11C, 4), new(0xA130, 4), new(0x2D428, 4), new(0x2D43C, 4)];
        Assert.Equal(16, CountDifferences(expected, actual));
        foreach (ByteRange range in crcWords)
        {
            Assert.Equal(4, CountDifferences(expected, actual, range));
        }

        Assert.Equal(0, CountDifferencesOutside(expected, actual, crcWords));
        Assert.Equal(0, CountDifferences(expected, actual, nfRange));
        Assert.Equal(0, CountDifferences(expected, actual, normalRange));
        Assert.Equal(0, CountDifferences(expected, actual, vnRange));
        Assert.Equal(8, CountDifferences(expected, actual, headerCopyRange));
    }

    /// <summary>Checks processor identity, status, and command arguments.</summary>
    internal static void AssertProcessEvidence(
        JsonElement report,
        string expectedProcessorId,
        string[][] expectedArguments)
    {
        JsonElement session = ReadProcessorSession(report);
        Assert.Equal(expectedProcessorId, session.GetProperty("ProcessorId").GetString());
        Assert.Equal("legacy-combiner-1.14.0", session.GetProperty("ToolBindingId").GetString());
        Assert.Equal("Succeeded", session.GetProperty("Status").GetString());
        Assert.Equal(expectedArguments, ReadNormalizedArguments(session));
    }

    /// <summary>Checks the profile, IC, and workflow identity in a report.</summary>
    internal static void AssertReportIdentity(JsonElement report, string expectedProfileId, string icId)
    {
        Assert.Equal(expectedProfileId, report.GetProperty("ProfileId").GetString());
        Assert.Equal(icId, report.GetProperty("IcId").GetString());
        Assert.Equal("ctrlram-replace", report.GetProperty("ModeId").GetString());
        Assert.Equal("ctrlram-replace", report.GetProperty("ExperienceId").GetString());
        Assert.Equal("Replace", report.GetProperty("CompositionKind").GetString());
    }

    internal sealed record BuildEvidence(byte[] Bytes, JsonElement Report);
}

/// <summary>Returns processor input bytes unchanged.</summary>
internal sealed class PassThroughProcessor : IExternalProcessor
{
    /// <summary>Returns the processor input bytes unchanged.</summary>
    public ValueTask<ExternalProcessorResult> TransformAsync(
        ExternalProcessorRequest request,
        CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
    }
}

/// <summary>Groups the owner artifacts for a CtrlRAM evidence case.</summary>
internal sealed record OwnerCase(
    IReadOnlyList<OwnerArtifact> Artifacts,
    OwnerArtifact Dp,
    OwnerArtifact Tp,
    OwnerArtifact Expected)
{
    /// <summary>Finds the owner artifact with the specified file name.</summary>
    public OwnerArtifact Require(string fileName)
    {
        return Artifacts.Single(artifact => StringComparer.Ordinal.Equals(artifact.FileName, fileName));
    }
}

/// <summary>Stores the identity, location, and bytes of an owner artifact.</summary>
internal sealed record OwnerArtifact(string FileName, string RelativePath, string Role, string Path, byte[] Bytes);

/// <summary>Counts processor calls while returning input bytes unchanged.</summary>
internal sealed class CountingPassThroughProcessor : IExternalProcessor
{
    /// <summary>Gets the number of processor calls.</summary>
    public int CallCount { get; private set; }

    /// <summary>Returns the processor input bytes unchanged.</summary>
    public ValueTask<ExternalProcessorResult> TransformAsync(
        ExternalProcessorRequest request,
        CancellationToken cancellationToken)
    {
        CallCount++;
        return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
    }
}
