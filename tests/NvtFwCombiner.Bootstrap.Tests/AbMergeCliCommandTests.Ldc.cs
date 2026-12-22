// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises optional NT51951 LDC through the existing AB CLI.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Build copies optional LDC bytes and adds its version after TP-B only when selected.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task AbBuildAcceptsOptionalLdcAsync(byte count, bool dummy)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-cli-ldc");
        string dp = workspace.Write("dp.bin", new byte[0x100000]);
        string tpA = workspace.Write("a.bin", AbMergeFormatRuntimeTests.CreateTp(0x84, count));
        string tpB = workspace.Write("b.bin", AbMergeFormatRuntimeTests.CreateTp(0x84, count));
        byte[] ldc = new byte[0xE1000];
        Array.Fill(ldc, (byte)0xFF);
        ldc[0x41000] = 0x61;
        ldc[0xC0000] = 0x71;
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;
        string ldcPath = workspace.Write("ldc.bin", ldc);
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
        byte[] expected = (await new FileArtifactReader([workspace.Root]).ReadAsync(baselinePath, TestContext.Current.CancellationToken)).ToArray();
        IcFiles.IcRuleRouteComparisonTests.CopyExpectedLdcPrimary(expected, ldc, count);
        ldc.AsSpan(0xC0000, 0x18000).CopyTo(expected.AsSpan(0xC0000));
        ldc.AsSpan(0xDF000, 0x2000).CopyTo(expected.AsSpan(0xDF000));
        GoldenAssert.AssertEqualsGolden(expected, bytes);
        Assert.Equal(0x100000, bytes.Length);
        GoldenAssert.AssertValueEqualsGolden(0x61, bytes[0x41000]);
        GoldenAssert.AssertValueEqualsGolden(0x71, bytes[0xC0000]);
        GoldenAssert.AssertValueEqualsGolden(0xFF, bytes[0xDF000]);
        GoldenAssert.AssertValueEqualsGolden(dummy ? 0xFF : 0, bytes[0xD8000]);
        GoldenAssert.AssertValueEqualsGolden(count == 1 && !dummy ? 0 : 0xFF, bytes[0x42000]);
    }
}
