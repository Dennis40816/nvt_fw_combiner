// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Closes Customized Merge delivery and file-boundary acceptance gaps.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>Rejected source and target bounds preserve existing output and report bytes.</summary>
    [Theory]
    [InlineData("1+0+2", GeneralAuthoringIssueCodes.SourceOutOfBounds)]
    [InlineData("0+3+2", GeneralAuthoringIssueCodes.TargetOutOfBounds)]
    public async Task GeneralMergeRejectedBuildPreservesExistingDestinations(string mapping, string code)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(code);
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string output = workspace.Write("output.bin", [0x77, 0x88]);
        string report = workspace.Write("report.json", [0x7B, 0x7D]);

        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"{mapping}={source}", "--output", output, "--report", report,
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(code, result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        using BinaryReader sourceReader = new(File.OpenRead(source));
        using BinaryReader outputReader = new(File.OpenRead(output));
        using BinaryReader reportReader = new(File.OpenRead(report));
        GoldenAssert.AssertEqualsGolden((byte[])[0x10, 0x11], sourceReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x77, 0x88], outputReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x7B, 0x7D], reportReader.ReadBytes(16));
        string[] expectedPaths = [output, report, source];
        Assert.Equal(expectedPaths.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }

    /// <summary>An existing file in place of the output directory refuses delivery without staging residue.</summary>
    [Fact]
    public async Task GeneralMergeInvalidOutputDirectoryPreservesFilesWithoutPartialOutput()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string parentFile = workspace.Write("parent.bin", [0x77, 0x88]);
        string report = workspace.Write("report.json", [0x7B, 0x7D]);

        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+0+2={source}", "--output", Path.Combine(parentFile, "output.bin"),
            "--report", report,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        using BinaryReader sourceReader = new(File.OpenRead(source));
        using BinaryReader parentReader = new(File.OpenRead(parentFile));
        using BinaryReader reportReader = new(File.OpenRead(report));
        GoldenAssert.AssertEqualsGolden((byte[])[0x10, 0x11], sourceReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x77, 0x88], parentReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x7B, 0x7D], reportReader.ReadBytes(16));
        string[] expectedPaths = [parentFile, report, source];
        Assert.Equal(expectedPaths.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }

    /// <summary>Unicode paths and an initially absent output directory retain complete source and output bytes.</summary>
    [Fact]
    public async Task GeneralMergeUnicodeBuildCreatesMissingDirectoryWithExactOutput()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("來源.bin", [0x10, 0x11]);
        string directory = workspace.PathFor("輸出");
        string output = Path.Combine(directory, "合併.bin");
        Assert.False(Directory.Exists(directory));

        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "4", "--fill", "0xA5",
            "--mapping", $"0+1+2={source}", "--output", output,
        ]);

        Assert.Equal(0, result.ExitCode);
        using BinaryReader sourceReader = new(File.OpenRead(source));
        using BinaryReader outputReader = new(File.OpenRead(output));
        GoldenAssert.AssertEqualsGolden((byte[])[0x10, 0x11], sourceReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0xA5, 0x10, 0x11, 0xA5], outputReader.ReadBytes(16));
        Assert.Equal([output], Directory.GetFileSystemEntries(directory));
    }

    /// <summary>A positive copy from an empty Unicode input fails closed and preserves existing destinations.</summary>
    [Fact]
    public async Task GeneralMergeEmptyInputPreservesExistingDestinations()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("空白.bin", []);
        string output = workspace.Write("output.bin", [0x77, 0x88]);
        string report = workspace.Write("report.json", [0x7B, 0x7D]);

        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "4",
            "--mapping", $"0+0+1={source}", "--output", output, "--report", report,
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(GeneralAuthoringIssueCodes.SourceOutOfBounds, result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        using BinaryReader sourceReader = new(File.OpenRead(source));
        using BinaryReader outputReader = new(File.OpenRead(output));
        using BinaryReader reportReader = new(File.OpenRead(report));
        Assert.False(sourceReader.ReadBytes(16).Length > 0);
        GoldenAssert.AssertEqualsGolden((byte[])[0x77, 0x88], outputReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x7B, 0x7D], reportReader.ReadBytes(16));
        string[] expectedPaths = [output, report, source];
        Assert.Equal(expectedPaths.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }
}
