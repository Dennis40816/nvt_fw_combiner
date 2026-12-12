// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.IcFiles.RuleRunSavedRuleTests;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Real Saved Rule size regression and built-in/publication negative controls.</summary>
public sealed partial class RuleRunWarningDeliveryTests
{
    /// <summary>The real policy requests size classification and preserves overlap and restricted-write warnings.</summary>
    [Fact]
    public async Task SavedServiceForwardsNoncanonicalSizeToExistingClassifier()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        IcRuleCatalog catalog = Catalog();
        IcFacts ic = catalog.Ics["ic/synthetic.yaml"];
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Sizes = [64] }) };
        RuleRunRequest request = SavedRequest(workspace);
        using RuleRunService service = CreateService(catalog, workspace);

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal("user-rule.output.length-not-declared", result.Report.Checks[0].Code);
        Assert.Equal(CompositionIssueSeverity.Warning, result.Report.Checks[0].Severity);
        Assert.Equal(4, result.Report.CheckEvidence.Length);
        Assert.Empty(result.Report.CheckEvidence[0].Locations);
        Assert.Equal(32, result.Receipt.OutputSize);
        using FileStream output = File.OpenRead(result.Receipt.OutputId);
        Assert.Equal(0x22, output.ReadByte());
    }

    /// <summary>A built-in Standard request retains its admission refusal and preserves existing output.</summary>
    [Fact]
    public async Task BuiltInStandardKeepsBlockingAndPreservesOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string input = workspace.Write("input.bin", new byte[16]);
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        string oldOutput = workspace.Write("output/image.bin", [0xA5]);
        using RuleRunService service = CreateService(Catalog(), workspace);
        RuleRunRequest request = new(new RuleReference.BuiltIn("merge-flash", "SYNTHETIC-IC", []),
            ImmutableDictionary<string, string>.Empty.Add("source", input), [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "image.bin");

        RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.builtin.admission-required", blocked.Code);
        using FileStream stream = File.OpenRead(oldOutput);
        Assert.Equal(1, stream.Length);
        Assert.Equal(0xA5, stream.ReadByte());
        _ = Assert.Single(Directory.EnumerateFiles(workspace.PathFor("output")));
    }

    /// <summary>Report refusal precedes the existing atomic BIN publisher and preserves old output.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnresolvedReportTransactionPublishesNothing(bool existingOutput)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        RuleRunRequest request = SavedRequest(workspace) with { ReportPath = workspace.PathFor("report.json") };
        SeedOutput(workspace, existingOutput);
        using RuleRunService service = CreateService(Catalog(), workspace);

        RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.report.atomic-target-required", blocked.Code);
        Assert.False(File.Exists(workspace.PathFor("report.json")));
        AssertOutputPreserved(workspace, existingOutput);
    }

    private static void SeedOutput(TempWorkspace workspace, bool existingOutput)
    {
        if (existingOutput) { _ = workspace.Write("output/image.bin", [0xA5]); }
    }

    private static void AssertOutputPreserved(TempWorkspace workspace, bool existingOutput)
    {
        Assert.Equal(existingOutput, File.Exists(workspace.PathFor("output/image.bin")));
        if (existingOutput)
        {
            using FileStream stream = File.OpenRead(workspace.PathFor("output/image.bin"));
            Assert.Equal(1, stream.Length);
            Assert.Equal(0xA5, stream.ReadByte());
        }
    }

    private static RuleRunService CreateService(IcRuleCatalog catalog, TempWorkspace workspace)
    {
        return new RuleRunService(Stages(Adapter(catalog, workspace), workspace), new ManualTimeProvider());
    }

    private static RuleRunRequest SavedRequest(TempWorkspace workspace)
    {
        _ = workspace.Write("input.bin", [1]);
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes("""
            schema-version: 1
            rule: "warning-rule"
            ic: "SYNTHETIC-IC"
            layout: "flash"
            base: "synthetic-base"
            settings: []
            inputs:
              -
                id: "source"
                file: "input.bin"
            pre: []
            steps:
              -
                kind: "fill"
                id: "first"
                to:
                  space: "output-image"
                  region: "flash"
                  offset: "0x0"
                  length: "0x1"
                fill: "0x11"
                overlap: "reject"
              -
                kind: "fill"
                id: "second"
                to:
                  space: "output-image"
                  region: "flash"
                  offset: "0x0"
                  length: "0x1"
                fill: "0x22"
                overlap: "reject"
            post: []
            """));
        return new RuleRunRequest(new RuleReference.SavedFile(path), [], [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "image.bin");
    }
}
