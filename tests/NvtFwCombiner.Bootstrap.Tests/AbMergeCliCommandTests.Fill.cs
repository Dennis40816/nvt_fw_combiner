using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>AB Merge CLI coverage for session fill overrides.</summary>
public sealed partial class AbMergeCliCommandTests
{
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
        string[] fillOptions = fill is null ? [] : ["--fill", fill];

        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "build", "--profile", "NT51929", "--dp-mode", "dummy",
                "--acknowledge-non-tp-ff", "--tp-a", workspace.Write("a.bin", tpA),
                "--tp-b", workspace.Write("b.bin", tpB), "--output", output,
                .. fillOptions],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error);
        byte[] expected = new byte[0x80000];
        expected.AsSpan().Fill(expectedFill);
        tpA.AsSpan(0x7000, 0x39000).CopyTo(expected.AsSpan(0x7000));
        tpB.AsSpan(0x7000, 0x39000).CopyTo(expected.AsSpan(0x47000));
        expected[0x47166] = 0x04;
        expected[0x4716A] = 0x04;
        expected[0x4716E] = 0x04;
        Assert.Equal(expected, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }
}
