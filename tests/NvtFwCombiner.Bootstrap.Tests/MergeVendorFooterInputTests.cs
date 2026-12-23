// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>A footer that arrives with a Merge input is split off before maps, lengths, or output bytes depend on it.</summary>
public sealed class MergeVendorFooterInputTests
{
    /// <summary>Standard Merge output equals the complete Golden whichever input carries a footer, and stays unmarked.</summary>
    [Theory]
    [InlineData("NT51950", "51950-dp-256k", "dp")]
    [InlineData("NT51951", "51951-dp-512k", "dp")]
    [InlineData("NT51951", "51951-dp-512k", "tp")]
    [InlineData("NT51928", "nt51928-gen-flash", "dp")]
    [InlineData("NT51928", "nt51928-gen-flash", "tp")]
    [InlineData("NT51928", "nt51928-gen-flash", "ldc")]
    [InlineData("NT51929", "nt51929-gen-flash", "dp")]
    [InlineData("NT51929", "nt51929-gen-flash", "tp")]
    public async Task StandardMergeIgnoresTheInputFooter(string icId, string caseId, string footerInput)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "out",
            StandardArguments(workspace, icId, goldenCase, footerInput, TamperNothing), automaticName: true);

        CliGoldenByteEvidence.EqualGolden(goldenCase, build.Bytes);
        AssertUnmarked(build.Report);
        Assert.DoesNotContain(build.Report.GetProperty("Issues").EnumerateArray(),
            static issue => issue.GetProperty("Code").GetString() == "DP_NONSTANDARD_SIZE_WARNING");
    }

    /// <summary>A FlashCode used as TP is as long as the DP, so its footer must not extend the longest input.</summary>
    [Theory]
    [InlineData("NT51950", "51950-dp-256k", false)]
    [InlineData("NT51950", "51950-dp-256k", true)]
    [InlineData("NT51951", "51951-dp-512k", false)]
    [InlineData("NT51951", "51951-dp-512k", true)]
    public async Task FlashCodeTpFooterDoesNotExtendTheOutput(string icId, string caseId, bool dpFooter)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        byte[] dp = Artifact(goldenCase, "dp-input");
        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "out",
            ["standard-merge", "build", "--profile", icId,
                "--dp", workspace.Write("dp.bin", dpFooter ? ChecksumFooter.AppendTo(dp) : dp),
                "--tp", workspace.Write("tp.bin", ChecksumFooter.AppendTo(Artifact(goldenCase, "expected-output")))], automaticName: true);

        CliGoldenByteEvidence.EqualGolden(goldenCase, build.Bytes);
        AssertUnmarked(build.Report);
    }

    /// <summary>AB output equals the complete Golden with a footer on the DP or on both TP inputs.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-boe-d82t80", true)]
    [InlineData("NT51950", "nt51950-ab-boe-d82t80", false)]
    [InlineData("NT51950", "nt51950-ab-osd-d03t02-20260924", true)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", true)]
    [InlineData("NT51929", "nt51929-ab-t05-d06", false)]
    public async Task AbMergeIgnoresTheInputFooter(string icId, string caseId, bool onDp)
    {
        if (!OperatingSystem.IsWindows() && icId == "NT51950")
        {
            Assert.Skip("Real NT51950 Golden Build requires the packaged Windows processor.");
        }

        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ab-merge", caseId);
        byte[] Input(string id, bool footer)
        {
            byte[] bytes = Artifact(goldenCase, id);
            return footer ? ChecksumFooter.AppendTo(bytes) : bytes;
        }

        string[] topology = icId == "NT51950" ? ["--ab-topology", "single"] : [];
        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "out",
            ["ab-merge", "build", "--profile", icId, .. topology,
                "--dp-ab", workspace.Write("dp.bin", Input("dp-ab-input", onDp)),
                "--tp-a", workspace.Write("tpa.bin", Input("tp-a-input", !onDp)),
                "--tp-b", workspace.Write("tpb.bin", Input("tp-b-input", !onDp))], automaticName: true);

        CliGoldenByteEvidence.EqualGolden(goldenCase, build.Bytes);
        AssertUnmarked(build.Report);
    }

    /// <summary>An explicit footer request covers the split payload once instead of stacking on the input footer.</summary>
    [Fact]
    public async Task ExplicitFooterCoversTheSplitPayload()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", "51951-dp-512k");
        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "out",
            [.. StandardArguments(workspace, "NT51951", goldenCase, "dp", TamperNothing), "--inx-footer", "checksum32"],
            automaticName: true);

        byte[] golden = Artifact(goldenCase, "expected-output");
        Assert.Equal(golden.Length + 16, build.Bytes.Length);
        Assert.True(golden.AsSpan().SequenceEqual(build.Bytes.AsSpan(0, golden.Length)));
        Assert.Equal(0, build.Bytes[^9]);
        Assert.True(ChecksumFooter.AppendTo(golden).AsSpan()[^8..].SequenceEqual(build.Bytes.AsSpan()[^8..]));
    }

    /// <summary>A footer whose value does not match its payload refuses the input instead of merging it.</summary>
    [Theory]
    [InlineData("NT51951", "51951-dp-512k", "dp")]
    [InlineData("NT51951", "51951-dp-512k", "tp")]
    [InlineData("NT51928", "nt51928-gen-flash", "dp")]
    public async Task WrongFooterValueRefusesTheBuild(string icId, string caseId, string footerInput)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        CliRunResult run = await CliTestHarness.RunAsync(
            [.. StandardArguments(workspace, icId, goldenCase, footerInput, static bytes => bytes[^8] ^= 1),
                "--output", workspace.PathFor("out.bin")], TestContext.Current.CancellationToken);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("input.vendor-footer.value-mismatch", run.Error + run.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("out.bin")));
    }

    /// <summary>Customized Merge never splits a footer: the output holds the selected bytes as stored.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CustomizedMergeCopiesFooterBytesUnchanged(bool wrongValue)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        byte[] source = ChecksumFooter.AppendTo([1, 2, 3, 4]);
        if (wrongValue)
        {
            source[^8] ^= 1;
        }

        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "out",
            [ExperienceIds.GeneralMerge, "build", "--profile", "NT51926", "--size", "0x40",
                "--mapping", $"0+0+0x14={workspace.Write("source.bin", source)}"], automaticName: true);

        Assert.Equal(0x40, build.Bytes.Length);
        GoldenAssert.AssertEqualsGolden(source, build.Bytes[..source.Length]);
        AssertUnmarked(build.Report);
    }

    private static void TamperNothing(byte[] bytes)
    {
    }

    private static string[] StandardArguments(
        TempWorkspace workspace, string icId, JsonElement goldenCase, string footerInput, Action<byte[]> tamper)
    {
        List<string> arguments = ["standard-merge", "build", "--profile", icId];
        foreach (string input in goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .Select(static artifact => artifact.GetProperty("artifactId").GetString()!))
        {
            string option = input[..^"-input".Length];
            byte[] bytes = Artifact(goldenCase, input);
            if (option == footerInput)
            {
                bytes = ChecksumFooter.AppendTo(bytes);
                tamper(bytes);
            }

            arguments.AddRange(["--" + option, workspace.Write(option + ".bin", bytes)]);
        }

        return [.. arguments];
    }

    private static byte[] Artifact(JsonElement goldenCase, string artifactId)
    {
        return File.ReadAllBytes(CliGoldenByteEvidence.ArtifactPath(goldenCase, artifactId));
    }

    private static void AssertUnmarked(JsonElement report)
    {
        Assert.DoesNotContain("_INX", report.GetProperty("Output").GetProperty("FileName").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(report.GetProperty("Mutations").EnumerateArray(),
            static mutation => mutation.GetProperty("Kind").ToString() == nameof(CompositionOperationKind.AppendVendorFooter));
    }
}
