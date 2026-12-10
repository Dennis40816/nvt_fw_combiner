// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares runtime ordering without a version edit against the actual V2 compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Sparse reversed mappings produce the same complete V2 plan without a version edit.</summary>
        [Fact]
        public void RuntimeMappingsWithoutVersionEditMatchV2Plan()
        {
            (V2CompositionPlanCompileResult expected, IcFileResult<IcCompiledRulePlan> actual) = Comparison.CompareVersionOrder(200, null);

            Assert.True(expected.IsCompiled, string.Join("; ", expected.Issues.Select(static issue => issue.Message)));
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(actual).Value;
            CompositionPlan expectedPlan = Assert.IsType<CompiledComposition>(expected.CompiledComposition).Plan;
            Assert.Empty(NeutralPlanComparison.Compare(expectedPlan, compiled.Plan));
            Assert.Equal(expectedPlan.OrderedOperations.Select(static operation => operation.Sequence),
                compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
            Assert.Equal<int>([100, 200, int.MaxValue], compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
        }

        /// <summary>A mapping at the actual V2 processor sequence is refused even without a version edit.</summary>
        [Fact]
        public void RuntimeMappingAtProcessorSequenceWithoutVersionEditMatchesV2Refusal()
        {
            (V2CompositionPlanCompileResult expected, IcFileResult<IcCompiledRulePlan> actual) = Comparison.CompareVersionOrder(int.MaxValue, null);

            Assert.False(expected.IsCompiled);
            Assert.Equal(V2CompositionPlanCompiler.RuntimeReferenceProcessorOrderInvalid, Assert.Single(expected.Issues).Code);
            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error;
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal(Assert.Single(expected.Issues).Code, error.Subject);
        }
    }
}
