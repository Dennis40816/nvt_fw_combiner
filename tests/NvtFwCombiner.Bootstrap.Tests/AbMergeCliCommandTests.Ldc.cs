// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises optional NT51951 LDC through the existing AB CLI.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>Build accepts LDC and copies primary and backup bytes using the observed TP count.</summary>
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
        string ldcPath = workspace.Write("ldc.bin", ldc);
        string destination = workspace.PathFor("output/ab.bin");

        string[] mode = dummy ? ["--dp-mode", "dummy", "--acknowledge-non-tp-ff"] : ["--dp-ab", dp];
        string[] arguments = ["ab-merge", "build", "--profile", "NT51951", .. mode, "--tp-a", tpA, "--tp-b", tpB];
        string baselinePath = workspace.PathFor("baseline/ab.bin");
        CliRunResult baseline = await CliTestHarness.RunAsync([.. arguments, "--loose-files", "--output", baselinePath], TestContext.Current.CancellationToken);
        CliRunResult result = await CliTestHarness.RunAsync([.. arguments, "--ldc", ldcPath, "--loose-files", "--output", destination], TestContext.Current.CancellationToken);

        Assert.True(baseline.ExitCode == 0, baseline.Error);
        Assert.True(result.ExitCode == 0, result.Error);
        byte[] bytes = (await new FileArtifactReader([workspace.Root]).ReadAsync(destination, TestContext.Current.CancellationToken)).ToArray();
        byte[] expected = (await new FileArtifactReader([workspace.Root]).ReadAsync(baselinePath, TestContext.Current.CancellationToken)).ToArray();
        IcFiles.IcRuleRouteComparisonTests.CopyExpectedLdcPrimary(expected, ldc, count);
        ldc.AsSpan(0xC0000, 0x18000).CopyTo(expected.AsSpan(0xC0000));
        ldc.AsSpan(0xDF000, 0x2000).CopyTo(expected.AsSpan(0xDF000));
        Assert.Equal(expected, bytes);
        Assert.Equal(0x100000, bytes.Length);
        Assert.Equal(0x61, bytes[0x41000]);
        Assert.Equal(0x71, bytes[0xC0000]);
        Assert.Equal(0xFF, bytes[0xDF000]);
        Assert.Equal(dummy ? 0xFF : 0, bytes[0xD8000]);
        Assert.Equal(count == 1 && !dummy ? 0 : 0xFF, bytes[0x42000]);
    }
}
