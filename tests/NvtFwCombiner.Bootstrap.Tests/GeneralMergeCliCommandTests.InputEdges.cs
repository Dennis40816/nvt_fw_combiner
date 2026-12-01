using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge input and occupancy boundary regressions.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>A positive source range cannot fit in an empty immutable input.</summary>
    [Fact]
    public async Task GeneralMergeRejectsEmptyInputAsOutOfBounds()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("empty.bin", []);
        string output = workspace.PathFor("output.bin");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+1+1={source}", "--output", output,
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("general.admission.source-out-of-bounds", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
        Assert.Equal([source], Directory.GetFiles(workspace.Root));
    }

    /// <summary>Unicode input, output, and report paths preserve the complete composed bytes.</summary>
    [Fact]
    public async Task GeneralMergeBuildAcceptsNonAsciiPaths()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("來源-é.bin", [0x10, 0x11]);
        string output = workspace.PathFor("輸出-é.bin");
        string report = workspace.PathFor("報告-é.json");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+1+2={source}", "--output", output, "--report", report,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Error);
        await using FileStream input = File.OpenRead(output);
        byte[] actual = new byte[4];
        await input.ReadExactlyAsync(actual, TestContext.Current.CancellationToken);
        Assert.Equal(4, input.Length);
        Assert.Equal([0x00, 0x10, 0x11, 0x00], actual);
        Assert.True(File.Exists(report));
        Assert.Empty(Directory.GetFiles(workspace.Root, "*.tmp"));
    }

    /// <summary>Identical source bytes do not grant permission for an overlapping output write.</summary>
    [Fact]
    public async Task GeneralMergeRejectsIdenticalBytesAtSameTarget()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string first = workspace.Write("first.bin", [0x10]);
        string second = workspace.Write("second.bin", [0x10]);
        string output = workspace.PathFor("output.bin");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+1+1={first}", "--mapping", $"0+1+1={second}",
            "--output", output,
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("general.admission.target-intersection", result.Error, StringComparison.Ordinal);
        Assert.Contains("general-merge-map-1", result.Error, StringComparison.Ordinal);
        Assert.Contains("general-merge-map-2", result.Error, StringComparison.Ordinal);
        Assert.Contains("[0x1, 0x2)", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
        Assert.Empty(Directory.GetFiles(workspace.Root, "*.tmp"));
    }
}
