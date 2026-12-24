// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Three CtrlRAM Replace routes have no owner FW 1.x Base. On the derived Base of the runtime closure tests the
/// registered Combiner writes outside the declared ranges, and the product refuses the output. These tests record
/// that result. They prove no output byte, and they do not say whether the ranges or the derived Base are wrong.
/// </summary>
public sealed class CtrlRamRefusedRouteTests
{
    private const string Cascade =
        "0x2EFFD-0x2EFFF (len 0x3).";

    private const string Single =
        "0x33017-0x33017 (len 0x1), 0x33A00-0x33AA5 (len 0xA6), 0x33AA7-0x33BA5 (len 0xFF), " +
        "0x33BA7-0x33CA5 (len 0xFF), 0x33CA7-0x33DA5 (len 0xFF), 0x33DA7-0x33EA5 (len 0xFF), " +
        "0x33EA7-0x33FA5 (len 0xFF), 0x33FA7-0x33FFB (len 0x55).";

    /// <summary>The real Combiner result on a route without an owner Base is a refused write.</summary>
    [Theory]
    [InlineData("route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", Cascade)]
    [InlineData("route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash", Cascade)]
    [InlineData("route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash", Single)]
    public async Task RealCombinerWriteIsRefusedOnTheDerivedBaseAsync(string routeId, string refusedRanges)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        using var workspace = TempWorkspace.Create("nfc-ctrlram-refused");
        CanonicalFormalRouteRuntimeFixture fixture = CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Single(item => item.RouteId == routeId);

        foreach (CanonicalFormalRouteRuntimeCase runtimeCase in
            CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, BootstrapTestHost.Services))
        {
            string outputPath = workspace.PathFor(runtimeCase.ExpectedFirmwareConfigChipCount + "-output.bin");
            CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
                fixture.Policy.Identity.IcId,
                runtimeCase.SelectionToken!,
                ExperienceIds.CtrlRamReplace,
                runtimeCase.SlotPaths,
                build: true,
                TestContext.Current.CancellationToken,
                outputPath);

            Assert.False(result.Succeeded);
            Assert.False(File.Exists(outputPath));
            CompositionIssue refusal = Assert.Single(
                result.Report.Issues, static issue => issue.Code == "external-tool.write-range.violation");
            Assert.Equal(
                "External processor changed bytes outside declared write ranges: " + refusedRanges, refusal.Message);
        }
    }
}
