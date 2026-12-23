// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises optional NT51951 LDC through the existing AB CLI.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Synthetic build: copies optional LDC bytes and adds its version after TP-B only when selected.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task AbBuildAcceptsOptionalLdcAsync(byte count, bool dummy)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-cli-ldc");
        byte[] dpBytes = new byte[0x100000];
        for (int page = 0; page < dpBytes.Length; page += 0x1000)
        {
            dpBytes.AsSpan(page, 0x1000).Fill(checked((byte)((page >> 12) & 0x7F)));
        }

        byte[] tpABytes = SyntheticAbLdcImage.MarkTp(AbMergeFormatRuntimeTests.CreateTp(0x84, count), 0x22);
        byte[] tpBBytes = SyntheticAbLdcImage.MarkTp(AbMergeFormatRuntimeTests.CreateTp(0x84, count), 0x44);
        string dp = workspace.Write("synthetic-dp.bin", dpBytes);
        string tpA = workspace.Write("synthetic-tp-a.bin", tpABytes);
        string tpB = workspace.Write("synthetic-tp-b.bin", tpBBytes);
        byte[] ldc = new byte[0xE1000];
        Array.Fill(ldc, (byte)0xFF);
        ldc[0x41000] = 0x61;
        ldc[0xC0000] = 0x71;
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;
        string ldcPath = workspace.Write("synthetic-ldc.bin", ldc);
        string destination = workspace.PathFor("output/ab.bin");

        string[] mode = dummy ? ["--dp-mode", "dummy", "--acknowledge-non-tp-ff"] : ["--dp-ab", dp];
        string[] arguments = ["ab-merge", "build", "--profile", "NT51951", .. mode, "--tp-a", tpA, "--tp-b", tpB];
        string baselinePath = workspace.PathFor("baseline/ab.bin");
        string baselineReport = workspace.PathFor("baseline.json");
        string ldcReport = workspace.PathFor("ldc.json");
        CliRunResult baseline = await CliTestHarness.RunAsync([.. arguments, "--loose-files", "--output", baselinePath, "--report", baselineReport], TestContext.Current.CancellationToken);
        CliRunResult result = await CliTestHarness.RunAsync([.. arguments, "--ldc", ldcPath, "--loose-files", "--output", destination, "--report", ldcReport], TestContext.Current.CancellationToken);

        Assert.True(baseline.ExitCode == 0, baseline.Error);
        Assert.True(result.ExitCode == 0, result.Error);
        using JsonDocument withoutLdc = JsonDocument.Parse(await File.ReadAllTextAsync(baselineReport, TestContext.Current.CancellationToken));
        using JsonDocument withLdc = JsonDocument.Parse(await File.ReadAllTextAsync(ldcReport, TestContext.Current.CancellationToken));
        string oldName = withoutLdc.RootElement.GetProperty("OutputNaming").GetProperty("AutomaticFileName").GetString()!;
        string ldcName = withLdc.RootElement.GetProperty("OutputNaming").GetProperty("AutomaticFileName").GetString()!;
        Assert.Matches(dummy
            ? "^NT51951_FlashCode_A_DummyT[0-9A-Fx]{4}_B_DummyT[0-9A-Fx]{4}_[0-9]{8}\\.bin$"
            : "^NT51951_FlashCode_A_D[0-9A-Fx]{4}T[0-9A-Fx]{4}_B_D[0-9A-Fx]{4}T[0-9A-Fx]{4}_[0-9]{8}\\.bin$", oldName);
        Assert.Equal(oldName.Insert(oldName.LastIndexOf('_'), count == 1 ? "L80" : "L9F"), ldcName);
        byte[] bytes = (await new FileArtifactReader([workspace.Root]).ReadAsync(destination, TestContext.Current.CancellationToken)).ToArray();
        byte[] withoutLdcBytes = (await new FileArtifactReader([workspace.Root]).ReadAsync(baselinePath, TestContext.Current.CancellationToken)).ToArray();
        byte[] expected = SyntheticAbLdcImage.Assemble(
            dummy ? null : dpBytes, tpABytes, tpBBytes, ldc, count);
        byte[] expectedWithoutLdc = SyntheticAbLdcImage.Assemble(
            dummy ? null : dpBytes, tpABytes, tpBBytes, null, count);
        Assert.Equal(0x100000, bytes.Length);
        Assert.Equal(0x100000, withoutLdcBytes.Length);
        // Only the declared Combiner header words are not rebuilt from the inputs. Both expectations take them
        // from the build without LDC, so the LDC build must leave them unchanged.
        Assert.Equal(12, SyntheticAbLdcImage.CombinerHeaderWords.Sum(static word => word.Length));
        SyntheticAbLdcImage.CopyCombinerHeaderWords(withoutLdcBytes, expected);
        SyntheticAbLdcImage.CopyCombinerHeaderWords(withoutLdcBytes, expectedWithoutLdc);
        GoldenAssert.AssertEqualsGolden(expectedWithoutLdc, withoutLdcBytes);
        GoldenAssert.AssertEqualsGolden(expected, bytes);
        GoldenAssert.AssertValueEqualsGolden(0x61, bytes[0x41000]);
        GoldenAssert.AssertValueEqualsGolden(0x71, bytes[0xC0000]);
        GoldenAssert.AssertValueEqualsGolden(0xFF, bytes[0xDF000]);
        GoldenAssert.AssertValueEqualsGolden(dummy ? 0xFF : dpBytes[0xD8000], bytes[0xD8000]);
        GoldenAssert.AssertValueEqualsGolden(dummy ? 0xFF : count == 1 ? dpBytes[0x42000] : 0xFF, bytes[0x42000]);
    }
}
