// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises complete source envelopes through both independent declaration paths.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Exact maps and shorter/longer template envelopes retain equal plans and warning behavior.</summary>
        [Theory]
        [InlineData("NT51950", 0x40000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x80000, "nt51950-standard-merge-512k")]
        [InlineData("NT51950", 0x100000, "nt51950-standard-merge-1024k")]
        [InlineData("NT51950", 0x37000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x40001, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x100001, "nt51950-standard-merge-256k")]
        [InlineData("NT51951", 0x40000, "nt51951-standard-merge-256k")]
        [InlineData("NT51951", 0x80000, "nt51951-standard-merge-512k")]
        [InlineData("NT51951", 0x100000, "nt51951-standard-merge-1024k")]
        [InlineData("NT51951", 0x37000, "nt51951-standard-merge-256k")]
        [InlineData("NT51951", 0x40001, "nt51951-standard-merge-256k")]
        public void StandardSourceEnvelopeMatchesProductPlanAndWarnings(string ic, int length, string layout)
        {
            Comparison.CompareStandardEnvelope(ic, length, layout);
        }
    }

    private void CompareStandardEnvelope(string ic, int length, string layout)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule) = EnvelopeSelection(ic, layout);
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.StandardMergeByIc[ic];
        byte[] dp = new byte[length];
        dp.AsSpan(0xA000, 0x2D000).Fill(0xFF);
        byte[] tp = new byte[0x37000];
        Array.Fill(tp, (byte)0xA5);
        (CompiledComposition? existing, IReadOnlyList<CompositionIssue> issues) = CompileRegisteredProduct(
            registration, length, null, ["dp-input", "tp-input"], [new FirmwareArtifactPayload("dp-input", dp)]);
        Assert.NotNull(existing);
        Assert.Empty(issues);
        IcRuleCompileRequest request = new([new IcResolvedInput("dp-input", "dp-input", length),
            new IcResolvedInput("tp-input", "tp-input", tp.Length)], [], []);
        IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, request)).Value;

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(existing.Plan, candidate.Plan);
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal) { ["dp-input"] = dp, ["tp-input"] = tp };
        CompositionExecutionResult productOutput = CompositionEngine.Execute(existing.Plan, new CompositionExecutionInput(inputs));
        CompositionExecutionResult icOutput = CompositionEngine.Execute(candidate.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(NeutralPlanComparison.StandardOverlayDifferences(length, candidate.Plan.OrderedOperations[0].Kind == CompositionOperationKind.ExclusiveMerge), differences);
        Assert.Empty(NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, candidate.Validations));
        AssertEnvelopeMetadata(existing, candidate);
        Assert.Equal(CompositionExecutionStatus.Succeeded, productOutput.Status);
        Assert.Equal(productOutput.Status, icOutput.Status);
        Assert.Equal(productOutput.OutputBytes.ToArray(), icOutput.OutputBytes.ToArray());
        Assert.Equal(productOutput.Issues.Select(static issue => (issue.Code, issue.Severity)),
            icOutput.Issues.Select(static issue => (issue.Code, issue.Severity)));
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Both compilers refuse the first byte below the required TP write coverage.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-standard-merge-256k")]
        [InlineData("NT51951", "nt51951-standard-merge-256k")]
        public void StandardSourceEnvelopeRefusalMatchesProduct(string ic, string layout)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.StandardMergeByIc[ic];
            (CompiledComposition? existing, IReadOnlyList<CompositionIssue> issues) = Comparison.CompileRegisteredProduct(
                registration, 0x36FFF, null, ["dp-input", "tp-input"], [new FirmwareArtifactPayload("dp-input", new byte[0x36FFF])]);

            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
                new IcRuleCompileRequest([new IcResolvedInput("dp-input", "dp-input", 0x36FFF),
                    new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []));

            Assert.Null(existing);
            IcFileError refusal = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error;
            Assert.Contains(issues, issue => issue.Code == refusal.Subject);
        }
    }

    private static void AssertEnvelopeMetadata(CompiledComposition product, IcCompiledRulePlan candidate)
    {
        SourceEnvelopeExtent? expected = product.V2Details.Provenance.Context switch
        {
            ResolvedMapV2CompilationContext resolved => resolved.SourceEnvelope,
            RuntimeReferenceReplaceV2CompilationContext runtime => runtime.SourceEnvelope,
            _ => throw new InvalidDataException("Expected an existing map-bound envelope context."),
        };
        SourceEnvelopeExtent? actual = candidate.SourceEnvelope;
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal(expected.RootRegionId, actual.RootRegionId);
        Assert.Equal(expected.LayoutTemplateMapId, actual.LayoutTemplateMapId);
        Assert.Equal(expected.LayoutTemplateCapacity, actual.LayoutTemplateCapacity);
        Assert.Equal(expected.ActualOutputLength, actual.ActualOutputLength);
        Assert.Equal<long>(expected.ExpectedOuterLengths, actual.ExpectedOuterLengths);
        Assert.Equal(expected.UnexpectedLengthIssueCode, actual.UnexpectedLengthIssueCode);
    }

    private (IcRuleCatalog Catalog, IcRuleSelection Rule) EnvelopeSelection(string ic, string layout)
    {
        (IcRuleInventoryRoute _, IcRuleInventorySelection inventory) = InventorySelection(ic, layout);
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;
        return (catalog, rule);
    }
}
