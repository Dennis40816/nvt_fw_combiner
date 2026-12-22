// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class ExclusiveMergeTests
{
    /// <summary>Adding exclusive merge cannot change the frozen v1 bytes of any older primitive.</summary>
    [Fact]
    public void AllSixOlderPrimitivesKeepTheirFingerprintBytes()
    {
        // Synthetic v1 wire calculated independently from the pre-exclusive-merge format.
        CompositionOperation[] operations =
        [
            CompositionOperation.CopyRange("copy", 0, "a", new ByteRange(0, 1), "output",
                new ByteRange(0, 1), OverlapPolicy.Reject, "Copy"),
            CompositionOperation.ReplaceRange("replace", 1, "a", new ByteRange(1, 1), "output",
                new ByteRange(2, 1), OverlapPolicy.Reject, "Replace"),
            CompositionOperation.FillRange("fill", 2, "output", new ByteRange(4, 1),
                0x5A, OverlapPolicy.Reject, "Fill"),
            CompositionOperation.PatchScalar("patch", 3, "output", new ByteRange(6, 1),
                [0xC3], OverlapPolicy.Reject, "Patch"),
            CompositionOperation.TransformScalar("transform", 4, "a", new ByteRange(2, 1), "output",
                new ByteRange(8, 1), new ScalarTransform(ScalarTransformWidth.OneByte,
                    ScalarTransformByteOrder.LittleEndian, 1, null, ScalarTransformOverflowPolicy.Reject),
                OverlapPolicy.Reject, "Transform"),
            CompositionOperation.RunExternalProcessor("processor", 5, "output", new ByteRange(0, 16),
                new ExternalProcessorInvocation("identity", "tool", [new ByteRange(0, 16)], [new ByteRange(14, 1)]),
                OverlapPolicy.Reject, "Processor"),
        ];
        CompositionPlan plan = new(ImageInitialization.Blank("output", 16, 0),
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable),
                new AddressSpace("a", 16, AddressSpaceMutability.Immutable)], operations);

        string fingerprint = CompiledComposition.FingerprintRulePlan(plan);

        Assert.Equal("2cc65ba55d87610fd4a32daf8d6fb0d2510f14ba3be683d561bbdb94e287dfdd", fingerprint);
    }
}
