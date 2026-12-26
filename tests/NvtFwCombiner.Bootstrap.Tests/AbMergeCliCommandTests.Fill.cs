using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>AB Merge CLI coverage for session fill overrides.</summary>
public sealed partial class AbMergeCliCommandTests
{
    /// <summary>The required acknowledgement describes the same byte as the accepted Dummy build.</summary>
    [Theory]
    [InlineData("0", "0x00")]
    [InlineData("90", "0x5A")]
    public async Task DummyAcknowledgementNamesEffectiveFill(string fill, string expected)
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", "NT51929", "--dp-mode", "dummy", "--fill", fill],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--acknowledge-non-tp-ff", result.Error, StringComparison.Ordinal);
        Assert.Contains($"{expected} replaces every non-TP output", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("0xFF", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Dummy AB fills only unmapped bytes while retaining all mapped and relocated TP bytes.</summary>
    [Theory]
    [InlineData(null, 0xFF)]
    [InlineData("0x00", 0x00)]
    [InlineData("0x5A", 0x5A)]
    public async Task DummyBuildUsesSessionFillOutsideTpRanges(string? fill, byte expectedFill)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] tpA = CreateTp(0x80, 0);
        byte[] tpB = CreateTp(0x81, 2);
        string output = workspace.PathFor("out.bin");
        string reportPath = workspace.PathFor("report.json");
        string[] fillOptions = fill is null ? [] : ["--fill", fill];

        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", "NT51929", "--dp-mode", "dummy",
                "--acknowledge-non-tp-ff", "--tp-a", workspace.Write("a.bin", tpA),
                "--tp-b", workspace.Write("b.bin", tpB), "--output", output,
                "--report", reportPath, .. fillOptions],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error);
        if (fill is not null)
        {
            Assert.Contains(
                "Dummy DP uses a custom fill outside the TP regions." + Environment.NewLine +
                $"--fill 0x{expectedFill:X2}" + Environment.NewLine +
                "Check the fill before using the output.", result.Error, StringComparison.Ordinal);
        }
        byte[] expected = new byte[0x80000];
        expected.AsSpan().Fill(expectedFill);
        tpA.AsSpan(0x7000, 0x39000).CopyTo(expected.AsSpan(0x7000));
        tpB.AsSpan(0x7000, 0x39000).CopyTo(expected.AsSpan(0x47000));
        expected[0x47166] = 0x04;
        expected[0x4716A] = 0x04;
        expected[0x4716E] = 0x04;
        Assert.Equal(expected, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));

        using JsonDocument report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        JsonElement notice = Assert.Single(report.RootElement.GetProperty("Issues").EnumerateArray(),
            static issue => issue.GetProperty("Code").GetString() == "output-naming.dummy-dp");
        Assert.Equal("info", notice.GetProperty("Severity").GetString());
        Assert.Equal($"Dummy DP: non-TP output regions are filled with 0x{expectedFill:X2}.", notice.GetProperty("Message").GetString());
    }

    /// <summary>A code only fills the customer region with the effective fill; every other byte and the AB output keep the DP copy.</summary>
    [Theory]
    [InlineData("NT51919", null, 0xFF)]
    [InlineData("NT51929", null, 0xFF)]
    [InlineData("NT51932", null, 0xFF)]
    [InlineData("NT51919", "0x5A", 0x5A)]
    [InlineData("NT51929", "0x5A", 0x5A)]
    [InlineData("NT51932", "0x5A", 0x5A)]
    public async Task AFlashCodeFillsOnlyTheCustomerRegion(string icId, string? fill, byte expectedFill)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        // Values stay in [0x01, 0x4F], so no DP byte can equal either fill value.
        byte[] dp = [.. Enumerable.Range(0, 0x80000).Select(static index => (byte)((index % 0x4F) + 1))];
        byte[] tpA = CreateTp(0x80, 0);
        string output = workspace.PathFor("out/ab.bin");
        string[] fillOptions = fill is null ? [] : ["--fill", fill];

        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", icId, "--loose-files", "--include-a-flashcode",
                "--dp-ab", workspace.Write("dp.bin", dp), "--tp-a", workspace.Write("a.bin", tpA),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x81, 2)), "--output", output, .. fillOptions],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error);
        byte[] expected = [.. dp.AsSpan(0, 0x7000), .. tpA.AsSpan(0x7000)];
        Assert.Equal(expected, (await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken))[..0x40000]);
        expected.AsSpan(0x6000, 0x1000).Fill(expectedFill);
        string aFlashCode = Assert.Single(Directory.EnumerateFiles(workspace.PathFor("out"), $"{icId}_FlashCode_D*.bin"));
        Assert.Equal(expected, await File.ReadAllBytesAsync(aFlashCode, TestContext.Current.CancellationToken));
    }
}
