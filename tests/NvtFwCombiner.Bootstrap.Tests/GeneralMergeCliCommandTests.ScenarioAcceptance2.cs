// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exact Customized Merge scalar parsing and identical-content overlap scenarios.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>GM4-20: fill cannot become the value of size or publish either destination.</summary>
    [Fact]
    public async Task GeneralMergeSizeFollowedByFillRequiresSizeValueWithoutDelivery()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string output = workspace.Write("output.bin", [0x77, 0x88]);
        string report = workspace.Write("report.json", [0x7B, 0x7D]);

        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "--fill", "0xA5",
            "--mapping", $"0+0+2={source}", "--output", output, "--report", report,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal($"error: option '--size' requires a value{Environment.NewLine}", result.Error);
        Assert.Empty(result.Output);
        using BinaryReader sourceReader = new(File.OpenRead(source));
        using BinaryReader outputReader = new(File.OpenRead(output));
        using BinaryReader reportReader = new(File.OpenRead(report));
        GoldenAssert.AssertEqualsGolden((byte[])[0x10, 0x11], sourceReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x77, 0x88], outputReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x7B, 0x7D], reportReader.ReadBytes(16));
        string[] expectedPaths = [source, output, report];
        Assert.Equal(expectedPaths.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }

    /// <summary>GM4-22: equal bytes still conflict at the exact named half-open intersection.</summary>
    [Theory]
    [InlineData("0", 0, 4)]
    [InlineData("2", 2, 2)]
    public async Task GeneralMergeIdenticalBytesRejectOverlapWithoutDelivery(
        string secondTarget, long intersectionStart, long intersectionLength)
    {
        ArgumentNullException.ThrowIfNull(secondTarget);
        using var workspace = TempWorkspace.Create();
        string first = workspace.Write("first.bin", [0xA5, 0xA5, 0xA5, 0xA5]);
        string second = workspace.Write("second.bin", [0xA5, 0xA5, 0xA5, 0xA5]);
        string output = workspace.Write("output.bin", [0x77, 0x88]);
        string report = workspace.Write("report.json", [0x7B, 0x7D]);
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft("8",
        [
            Mapping("first", first, "0", "0", "4"),
            Mapping("second", second, "0", secondTarget, "4"),
        ]);

        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            BootstrapTestHost.Canonical, "NT51950", draft, TestContext.Current.CancellationToken);
        CliRunResult result = await RunCliAsync([
            "customized-merge", "build", "--profile", "NT51950", "--size", "8",
            "--mapping", $"0+0+4={first}", "--mapping", $"0+{secondTarget}+4={second}",
            "--output", output, "--report", report,
        ]);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Equal(GeneralAuthoringIssueCodes.TargetIntersection, Assert.Single(prepared.Issues).Code);
        GeneralAuthoringAdmissionIssue issue = Assert.Single(prepared.Admission!.Issues);
        Assert.Equal(GeneralAuthoringIssueCodes.TargetIntersection, issue.Code);
        Assert.Equal(["first", "second"], issue.MappingIds);
        Assert.Contains($"'{CompositionAddressSpaceIds.OutputImage}'", issue.Message, StringComparison.Ordinal);
        Assert.Equal(new ByteRange(intersectionStart, intersectionLength), issue.Intersection);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(GeneralAuthoringIssueCodes.TargetIntersection, result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        using BinaryReader firstReader = new(File.OpenRead(first));
        using BinaryReader secondReader = new(File.OpenRead(second));
        using BinaryReader outputReader = new(File.OpenRead(output));
        using BinaryReader reportReader = new(File.OpenRead(report));
        GoldenAssert.AssertEqualsGolden((byte[])[0xA5, 0xA5, 0xA5, 0xA5], firstReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0xA5, 0xA5, 0xA5, 0xA5], secondReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x77, 0x88], outputReader.ReadBytes(16));
        GoldenAssert.AssertEqualsGolden((byte[])[0x7B, 0x7D], reportReader.ReadBytes(16));
        string[] expectedPaths = [first, second, output, report];
        Assert.Equal(expectedPaths.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }
}
