// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises complete source envelopes through both independent declaration paths.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Every DP length retains complete independent output and the informational warning.</summary>
        [Theory]
        [InlineData("NT51950", 0x40000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x80000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x100000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x37000, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x40001, "nt51950-standard-merge-256k")]
        [InlineData("NT51950", 0x100001, "nt51950-standard-merge-256k")]
        [InlineData("NT51951", 0x40000, "nt51951-standard-merge-512k")]
        [InlineData("NT51951", 0x80000, "nt51951-standard-merge-512k")]
        [InlineData("NT51951", 0x100000, "nt51951-standard-merge-512k")]
        [InlineData("NT51951", 0x37000, "nt51951-standard-merge-512k")]
        [InlineData("NT51951", 0x40001, "nt51951-standard-merge-512k")]
        public void StandardSourceEnvelopeMatchesIndependentOutputAndWarnings(string ic, int length, string layout)
        {
            Comparison.CompareStandardEnvelope(ic, length, layout);
        }
    }

    private void CompareStandardEnvelope(string ic, int length, string layout)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule) = EnvelopeSelection(ic, layout);
        byte[] dp = new byte[length];
        Array.Fill(dp, (byte)0xFF);
        dp[0] = 7;
        byte[] tp = new byte[0x37000];
        Array.Fill(tp, (byte)0xA5);
        IcRuleCompileRequest request = new([new IcResolvedInput("dp-input", "dp-input", length),
            new IcResolvedInput("tp-input", "tp-input", tp.Length)], [], []);
        IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, request)).Value;
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal) { ["dp-input"] = dp, ["tp-input"] = tp };

        AssertCapacityFreeStandardOutput(candidate.Plan, inputs);
        Assert.Empty(IcContractProjector.SourceEnvelopeViewIssues(rule, request.Inputs));
        Assert.Equal(length is not (0x40000 or 0x80000 or 0x100000),
            CompositionEngine.Execute(candidate.Plan, new CompositionExecutionInput(inputs)).Issues.Any(
                static issue => issue.Code == "DP_NONSTANDARD_SIZE_WARNING"));
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>The removed DP minimum accepts the first byte below TP coverage against the independent oracle.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-standard-merge-256k")]
        [InlineData("NT51951", "nt51951-standard-merge-512k")]
        public void StandardSourceEnvelopeBelowTpCoverageMatchesIndependentOracle(string ic, string layout)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(layout);
            Comparison.CompareStandardEnvelope(ic, 0x36FFF, layout);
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
