// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares prepared bank sources and checks that matching execution failures remain differences.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>Identical scalar precondition failures are not successful output equality.</summary>
        [Fact]
        public void NeutralExecutionRejectsMatchingScalarFailures()
        {
            CompositionPlan plan = new(ImageInitialization.Blank("output", 2, 0),
                [new AddressSpace("output", 2, AddressSpaceMutability.Mutable)],
                [CompositionOperation.TransformScalar("normalize", 0, "output", new ByteRange(0, 2),
                    "output", new ByteRange(0, 2),
                    new ScalarTransform(ScalarTransformWidth.TwoBytes, ScalarTransformByteOrder.LittleEndian,
                        1, expectedBefore: 1, ScalarTransformOverflowPolicy.Reject),
                    OverlapPolicy.Reject, "Scalar precondition regression.")]);
            CompositionExecutionInput input = new(new Dictionary<string, byte[]>(StringComparer.Ordinal));

            ImmutableArray<PlanDifference> differences = CompareNeutralExecution(plan, plan, input);

            Assert.Equal(["execution.status", "execution.issues"], differences.Select(static difference => difference.Path));
            Assert.Equal(new PlanDifference("execution.status", "Failed", "Failed"), differences[0]);
            Assert.Equal(differences[1].Expected, differences[1].Actual);
            Assert.Contains("execution.scalar-transform.expected-value-mismatch", differences[1].Expected, StringComparison.Ordinal);
        }
    }

}
