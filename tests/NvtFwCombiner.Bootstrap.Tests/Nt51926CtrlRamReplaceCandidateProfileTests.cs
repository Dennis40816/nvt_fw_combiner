using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Supported-route evidence for the NT51926 Common FW 1.4.1 cascade CtrlRAM postbuild plan.</summary>
public sealed class Nt51926CtrlRamReplaceCandidateProfileTests
{
    private const int Capacity = 0x3C000;
    private const int FullFlashCapacity = 0x40000;

    /// <summary>Builds the registered full-Flash route against the owner-approved 16-byte CRC difference bound.</summary>
    [Fact]
    public async Task RegisteredCascadeFullFlashMatchesOwnerApprovedSelfReplacementGoldenAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        OwnerIntakeFile baseFile = ReadOwnerIntakeFile(
            "NT51926", "replace", "ctrlram", "1.4.1", "cascade", "expected_output",
            "NT51926TT_FlashCode_CSOT_TOYOTA_D02T06_JIRA0597_20260622.bin");
        byte[] originalReference = [.. baseFile.Bytes];
        Assert.Equal(FullFlashCapacity, originalReference.Length);
        var inputFileNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["replace-ctrlram-normal"] = "Normal_Ctrlram.bin",
            ["replace-ctrlram-diff"] = "DiffDLM.bin",
            ["replace-ctrlram-mp"] = "MP_Ctrlram.bin",
            ["replace-ctrlram-vn"] = "VN_Ctrlram.bin",
            ["replace-ctrlram-nf"] = "NF_Ctrlram.bin",
        };
        var intakeFiles = inputFileNames.ToDictionary(
            static pair => pair.Key,
            pair => ReadOwnerIntakeFile(
                "NT51926", "replace", "ctrlram", "1.4.1", "cascade", "postbuild_inputs", pair.Value),
            StringComparer.Ordinal);
        var originalInputs = intakeFiles.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value.Bytes[..],
            StringComparer.Ordinal);
        var slotPaths = intakeFiles.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value.Path,
            StringComparer.Ordinal);
        slotPaths[CompositionSlotIds.ReplaceBase] = baseFile.Path;

        using var workspace = TempWorkspace.Create("nfc-nt51926-registered-full-flash-golden");
        string outputPath = workspace.PathFor("registered-output.bin");
        CompositionRunResult routed = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "cascade",
            ExperienceIds.CtrlRamReplace,
            slotPaths,
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);
        Assert.True(routed.Succeeded, CompositionExecutionTestSupport.FormatIssues(routed.Report.Issues));
        using (var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(routed)))
        {
            Assert.Equal("nt51926-ctrlram-replace-fw141-runtime-cascade",
                report.RootElement.GetProperty("ProfileId").GetString());
        }

        byte[] output = File.ReadAllBytes(outputPath);
        Assert.Equal(FullFlashCapacity, output.Length);
        Assert.Equal(routed.OutputSha256, Hash(output));
        // SHA-256 and all four output-image CRC byte vectors were captured from both paths in
        // RoutedV2MatchesCompiledCandidateForOwnerApprovedSelfReplacementAsync (temporary probe, 2026-10-03):
        // the registered cascade route and CompileCandidate's independently compiled unregistered
        // nt51926-ctrlram-replace-fw141-cascade definition; complete output bytes matched.
        // The manifest/case.json hash pins the owner artifact, not this self-replacement output.
        // R54 retirement plan step 4 moves those Golden evidence references to this test before
        // deleting the comparator; the fixed expectations and approved range bounds remain here.
        Assert.Equal("a2169f9fc908207dae0820ebff2b88879fa68795a311337a87c0a4e8a30c8222", Hash(output));
        GoldenAssert.AssertEqualsGolden((byte[])[0x3E, 0x6F, 0x40, 0x88], output[0x1C..0x20]);
        GoldenAssert.AssertEqualsGolden((byte[])[0x00, 0xEA, 0x10, 0x60], output[0xFC..0x100]);
        GoldenAssert.AssertEqualsGolden((byte[])[0x51, 0x0F, 0xF4, 0x42], output[0x32F6C..0x32F70]);
        GoldenAssert.AssertEqualsGolden((byte[])[0xD2, 0xB1, 0xB2, 0xF6], output[0x3304C..0x33050]);
        GoldenAssert.AssertEqualsGolden(originalReference[Capacity..], output[Capacity..]);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace", "nt51926-fw141-cascade2-auto-prj-597-20260717");
        CanonicalGoldenDifferenceResult differences = CanonicalGoldenTestData.AssertAllowedByteDifferences(
            goldenCase, originalReference, output);
        Assert.Equal(16, differences.DifferenceCount);
        Assert.All(differences.DifferenceCountByAllowedRange, static count => Assert.Equal(4, count));
        GoldenAssert.AssertEqualsGolden(originalReference, baseFile.Bytes);
        GoldenAssert.AssertEqualsGolden(originalReference, File.ReadAllBytes(baseFile.Path));
        Assert.All(originalInputs, pair =>
        {
            GoldenAssert.AssertEqualsGolden(pair.Value, intakeFiles[pair.Key].Bytes);
            GoldenAssert.AssertEqualsGolden(pair.Value, File.ReadAllBytes(intakeFiles[pair.Key].Path));
        });
    }

    private static OwnerIntakeFile ReadOwnerIntakeFile(params string[] parts)
    {
        string goldenRoot = CanonicalGoldenTestData.Root;
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51926-fw141-cascade2-auto-prj-597-20260717");
        JsonElement entry = goldenCase.GetProperty("artifacts")
            .EnumerateArray()
            .Single(candidate => StringComparer.Ordinal.Equals(
                candidate.GetProperty("originalFileName").GetString(),
                parts[^1]));
        return ReadManifestArtifact(goldenRoot, entry);
    }

    private static OwnerIntakeFile ReadManifestArtifact(string goldenRoot, JsonElement entry)
    {
        string path = RepositoryPaths.ManifestPath(goldenRoot, entry);
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(entry.GetProperty("size").GetInt64(), bytes.LongLength);
        Assert.Equal(entry.GetProperty("sha256").GetString(), Hash(bytes));
        return new OwnerIntakeFile(path, bytes);
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private sealed record OwnerIntakeFile(string Path, byte[] Bytes);

}
