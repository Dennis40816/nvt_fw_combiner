// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionRunServiceTests
{
    /// <summary>The shared host uses the captured run time and never reads its clock during execution.</summary>
    [Fact]
    public async Task RuleRunBridgePassesCapturedTimeToFooterWithoutReadingClock()
    {
        CompositionRunRequest request = CreateRequest();
        CompositionPlan original = request.CompiledComposition.Plan;
        DateTimeOffset started = new(2026, 12, 6, 23, 59, 59, TimeSpan.FromHours(8));
        CompositionPlan plan = new(ImageInitialization.Blank(original.OutputSpaceId, 24, 0),
            [.. original.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable),
                new AddressSpace(original.OutputSpaceId, 24, AddressSpaceMutability.Mutable)],
            [.. original.OrderedOperations,
                CompositionOperation.AppendVendorFooter("footer", 300, original.OutputSpaceId, 8, 0, "checksum32", "declared footer")]);
        FakeArtifactReader reader = new(new Dictionary<string, byte[]>
        {
            ["dp-artifact"] = [1, 2, 3, 4],
            ["tp-artifact"] = [9, 8, 7, 6],
        });
        CompositionRuleRunBridge bridge = new CompositionRunService(reader, new FakeClock([])).ForRuleRun();
        BoundInputs inputs = await bridge.ReadInputs(request, TestContext.Current.CancellationToken);

        CompositionExecutionResult result = await bridge.Execute(request, inputs,
            new Dictionary<string, IReadOnlyList<ExternalProcessInvocation>>(),
            new CompositionRunProgressPublisher(request, false, null), TestContext.Current.CancellationToken, plan, started);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([1, 2, 3, 4, 9, 8, 7, 6,
            0x20, 0x26, 0x12, 0x06, 0x23, 0x59, 0x59, 0, 0xD8, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0], result.OutputBytes.ToArray());
        Assert.Empty(result.Issues);
        Assert.Equal(new ByteRange(8, 16), result.Mutations[^1].TargetRange);
    }
}
