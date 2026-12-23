// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionRunServiceTests
{
    /// <summary>The shared host uses the captured run time and never reads its clock during execution.</summary>
    [Fact]
    public async Task PreviewUsesOneCapturedLocalTimeForFooter()
    {
        CompositionRunRequest request = CreateRequest();
        CompositionPlan original = request.CompiledComposition.Plan;
        DateTimeOffset started = new(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8));
        FakeArtifactReader reader = new(new Dictionary<string, byte[]>
        {
            ["dp-artifact"] = [1, 2, 3, 4],
            ["tp-artifact"] = [9, 8, 7, 6],
        });
        request = request.WithVendorFooter(new VendorFooterDefinition(0, "checksum32", "INX"));
        FakeClock clock = new([started.ToUniversalTime(), started.AddSeconds(2).ToUniversalTime()],
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"));
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await new CompositionRunService(reader, clock)
            .PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([1, 2, 3, 4, 9, 8, 7, 6,
            0x20, 0x26, 0x12, 0x06, 0x23, 0x59, 0x59, 0, 0xD8, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0], result.OutputBytes.ToArray());
        Assert.Empty(result.Report.Issues);
        Assert.Equal("synthetic-standard-merge_INX.bin", result.Report.Output.FileName);
        Assert.Same(original, request.CompiledComposition.Plan);
        Assert.Equal(new ByteRange(8, 16), result.Report.Mutations[^1].TargetRange);
    }
}
