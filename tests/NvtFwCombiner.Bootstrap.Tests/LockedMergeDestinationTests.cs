// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Locked primary destinations fail with typed issues and preserve the earlier delivery.</summary>
public sealed class LockedMergeDestinationTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Captures exception and CLI evidence for the delivery regression.</summary>
    public LockedMergeDestinationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>Both shared Build routes refuse a locked destination before publication.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplicationLockedDestinationReturnsTypedRefusal(bool general)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, string> inputs = WriteInputs(workspace);
        string destination = workspace.Write("output.bin", [0x77, 0x88]);
        string[] before = Directory.GetFileSystemEntries(workspace.Root);
        using FileStream locked = new(destination, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Exception? failure = await Record.ExceptionAsync(async () =>
            _ = await RunApplicationAsync(inputs, destination, general));

        _output.WriteLine(failure?.ToString() ?? "No exception");
        AssertEarlierDeliveryUnchanged(locked, workspace, before);
        CompositionPreRunRefusalException refusal = Assert.IsType<CompositionPreRunRefusalException>(failure);
        CompositionIssue issue = Assert.Single(refusal.Issues);
        Assert.Equal("output.destination-refused", issue.Code);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.Contains("IOException", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>The production CLI renders the shared typed refusal with its existing failure exit code.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CliLockedDestinationReturnsCompositionFailure(bool general, bool reportExists)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, string> inputs = WriteInputs(workspace);
        string destination = workspace.Write("output.bin", [0x77, 0x88]);
        byte[] reportBytes = reportExists ? "{\"previous\":\"report\"}"u8.ToArray() : [];
        string report = reportExists
            ? workspace.Write("report.json", reportBytes)
            : workspace.PathFor("report.json");
        string[] before = Directory.GetFileSystemEntries(workspace.Root);
        string[] route = general
            ? ["general-merge", "build", "--profile", "NT51950", "--size", "4",
                "--mapping", $"0+0+2={inputs[CompositionAddressSpaceIds.DpInput]}"]
            : ["standard-merge", "build", "--profile", "NT51923",
                "--dp", inputs[CompositionAddressSpaceIds.DpInput],
                "--tp", inputs[CompositionAddressSpaceIds.TpInput]];
        using FileStream locked = new(destination, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. route, "--output", destination, "--report", report],
            TestContext.Current.CancellationToken);

        _output.WriteLine($"Exit: {result.ExitCode}; stderr: {result.Error}; stdout: {result.Output}");
        AssertEarlierDeliveryUnchanged(locked, workspace, before);
        Assert.Equal(reportExists, File.Exists(report));
        Assert.Equal(reportBytes, File.Exists(report)
            ? await File.ReadAllBytesAsync(report, TestContext.Current.CancellationToken)
            : []);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("output.destination-refused", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Output:", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Report:", result.Output, StringComparison.Ordinal);
    }

    /// <summary>An automatic name receives the same typed lock refusal at resolved-name preflight.</summary>
    [Fact]
    public void AutomaticDestinationPreflightReturnsTypedRefusal()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string path = workspace.Write("output.bin", [0x77, 0x88]);
        string[] before = Directory.GetFileSystemEntries(workspace.Root);
        ProtectedCompositionDestinationProvider provider = new();
        CompositionExecutionDestination destination = provider.Prepare(
            new CompositionExecutionDestinationRequest(
                true, workspace.Root, "output.bin", true,
                [new InputArtifactBinding("input", "input", source)], [], null));
        ICompositionOutputCommitPreflight preflight = Assert.IsType<ICompositionOutputCommitPreflight>(
            destination.OutputWriter, exactMatch: false);
        using FileStream locked = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Exception? failure = Record.Exception(() => preflight.EnsureCanCommit("output.bin", null));

        AssertEarlierDeliveryUnchanged(locked, workspace, before);
        CompositionPreRunRefusalException refusal = Assert.IsType<CompositionPreRunRefusalException>(failure);
        Assert.Equal("output.destination-refused", Assert.Single(refusal.Issues).Code);
    }

    private static Dictionary<string, string> WriteInputs(TempWorkspace workspace)
    {
        byte[] tp = new byte[0x3C000];
        StandardMergeTestSupport.StampValidSingleIcFirmwareConfig(tp);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpInput] = workspace.Write("dp.bin", new byte[0x40000]),
            [CompositionAddressSpaceIds.TpInput] = workspace.Write("tp.bin", tp),
        };
    }

    private static async Task<CompositionRunResult> RunApplicationAsync(
        Dictionary<string, string> inputs,
        string destination,
        bool general)
    {
        return general
            ? await GeneralWorkflowTestSupport.RunGeneralMergeAsync(
                BootstrapTestHost.Canonical,
                "NT51950",
                GeneralTestDraftFactory.CreateMergeDraft("4",
                [
                    GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                        "map-1", inputs[CompositionAddressSpaceIds.DpInput], "0", "0", "2"),
                ]),
                build: true,
                TestContext.Current.CancellationToken,
                outputPath: destination)
            : await StandardMergeTestSupport.RunAsync(
                BootstrapTestHost.Services,
                "NT51923",
                inputs,
                build: true,
                TestContext.Current.CancellationToken,
                outputPath: destination);
    }

    private static void AssertEarlierDeliveryUnchanged(
        FileStream locked,
        TempWorkspace workspace,
        string[] before)
    {
        locked.Position = 0;
        byte[] bytes = new byte[2];
        locked.ReadExactly(bytes);
        Assert.Equal(2, locked.Length);
        Assert.Equal([0x77, 0x88], bytes);
        Assert.Equal(before.Order(StringComparer.Ordinal), Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }
}
