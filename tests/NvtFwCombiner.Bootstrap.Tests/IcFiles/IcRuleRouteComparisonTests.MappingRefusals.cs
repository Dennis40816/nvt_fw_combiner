// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves complete V2 refusal lists for runtime mapping requests.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Each mapping counterexample retains admission and every ordered issue at public and binding boundaries.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(10)]
        public void RuntimeMappingRefusalMatchesCompleteV2Issues(int counterexample)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceAdmissionBoundary(seed => ChangeMappingAdmission(seed, counterexample));

            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            Assert.Equal(expected.IsCompiled, actual is BuiltInFirmwareSourceResult<CompiledComposition>.Available);
            Assert.Equal(expected.IsCompiled, binding is IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success);
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>The unchanged mapping remains admitted with the complete V2 plan.</summary>
        [Fact]
        public void RuntimeMappingAdmissionRetainsV2Success()
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceAdmissionBoundary(static seed => seed);

            Assert.True(expected.IsCompiled);
            Assert.Empty(expected.Issues);
            Assert.Empty(actual.GetIssues());
            Assert.Empty(NeutralPlanComparison.Compare(Assert.IsType<CompiledComposition>(expected.CompiledComposition).Plan, actual.Require().Plan));
            _ = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(binding);
        }
    }

    private static IcRuleCompileRequest ChangeMappingAdmission(IcRuleCompileRequest seed, int counterexample)
    {
        ExplicitMapping original = seed.Mappings[0];
        ExplicitMapping Mapping(string id, int sequence, ExplicitMappingOperationKind kind, string source, ByteRange target, int alignment)
        {
            return new ExplicitMapping(id, sequence, kind, source, original.SourceRange,
                original.TargetSpaceId, target, original.OverlapPolicy, alignment, original.Reason);
        }

        ExplicitMapping second = Mapping("second", original.Sequence + 1, original.OperationKind,
            original.SourceBindingId, original.TargetRange, 1);
        ImmutableArray<ExplicitMapping> mappings = counterexample switch
        {
            0 => [original, Mapping("second", original.Sequence, original.OperationKind, original.SourceBindingId, original.TargetRange, 1)],
            1 => [Mapping(original.MappingId, original.Sequence, original.OperationKind, "unknown-source", original.TargetRange, 1)],
            2 => [Mapping(original.MappingId, original.Sequence, ExplicitMappingOperationKind.CopyRange, original.SourceBindingId, original.TargetRange, 1)],
            3 => [Mapping(original.MappingId, original.Sequence, original.OperationKind, original.SourceBindingId, original.TargetRange, 2)],
            4 => [Mapping(original.MappingId, original.Sequence, original.OperationKind, original.SourceBindingId, new ByteRange(seed.Inputs[0].Length - 1, 3), 1)],
            5 => [original, Mapping(original.MappingId, original.Sequence + 1, original.OperationKind, original.SourceBindingId, original.TargetRange, 1)],
            6 => [original, second, Mapping("third", original.Sequence + 2, original.OperationKind, original.SourceBindingId, original.TargetRange, 1)],
            7 => [Mapping(original.MappingId, original.Sequence, original.OperationKind, original.SourceBindingId, new ByteRange(0, 3), 1)],
            8 => [original],
            9 => [original, second],
            10 => [Mapping(original.MappingId, original.Sequence, original.OperationKind, "unknown-source", original.TargetRange, 1),
                Mapping("second", original.Sequence + 1, ExplicitMappingOperationKind.CopyRange, original.SourceBindingId, original.TargetRange, 1)],
            _ => throw new ArgumentOutOfRangeException(nameof(counterexample)),
        };
        return seed with { Mappings = mappings, FirmwareVersionEdit = counterexample is 8 or 9 ? VersionEdit(0) : null };
    }
}
