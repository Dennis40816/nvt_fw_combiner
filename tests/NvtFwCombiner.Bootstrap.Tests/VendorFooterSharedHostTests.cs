// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises footer execution through the same Application Composition service.</summary>
public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>The shared host retains a completed overlay and appends the supplied local run instant.</summary>
    [Fact]
    public async Task SharedHostAppendsFooterAfterOverlay()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output", 20, 0),
            [new AddressSpace("source", 4, AddressSpaceMutability.Immutable),
                new AddressSpace("output", 20, AddressSpaceMutability.Mutable)],
            [CompositionOperation.ExclusiveMerge("overlay", 1, "output",
                [new ExclusiveMergeSlot("source", "source", new ByteRange(0, 4), new ByteRange(0, 4))],
                OverlapPolicy.Reject, "synthetic overlay"),
                CompositionOperation.AppendVendorFooter("footer", 2, "output", 4, 0, "checksum32", "declared footer")]);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("synthetic-footer", "1.0.0", "NT-SYNTHETIC",
                ExperienceIds.StandardMerge, ExperienceIds.StandardMerge, CompositionKind.Merge),
            "synthetic-footer.bin", nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
        CompositionRunRequest request = new("synthetic-footer", composition,
            [new InputArtifactBinding("source", "source", "source-artifact", "source.bin", CompiledInputArtifactClass.Auxiliary)],
            "synthetic-footer.bin");
        FakeArtifactReader reader = new(new Dictionary<string, byte[]> { ["source-artifact"] = [1, 2, 3, 4] });
        DateTimeOffset started = new(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8));
        FakeClock clock = new([started.ToUniversalTime(), started.AddSeconds(2).ToUniversalTime()],
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"));
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await new CompositionRunService(reader, clock)
            .PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        GoldenAssert.AssertEqualsGolden((byte[])[1, 2, 3, 4, 0x20, 0x26, 0x12, 0x06, 0x23, 0x59, 0x59, 0,
            0xF6, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0], result.OutputBytes.ToArray());
        Assert.Equal([CompositionOperationKind.ExclusiveMerge, CompositionOperationKind.AppendVendorFooter],
            result.Report.Mutations.Select(static mutation => mutation.Kind));
        Assert.Empty(result.Report.Issues);
    }
}
