// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises optional NT51951 pastes and unchanged AB refusals through the shared compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcStandard256Layout = "nt51951-standard-merge-256k";
    private const string LdcStandard512Layout = "nt51951-standard-merge-512k";
    private const string LdcStandard1024Layout = "nt51951-standard-merge-1024k";
    private const string LdcAbLayout = "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks";

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Different Standard LDC values replace DP inside primary windows; unpublished AB LDC remains refused.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, true)]
        [InlineData(LdcAbLayout, false)]
        public void LdcPasteReplacesDifferentDpValues(string layout, bool includeDp)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true, includeDp))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, includeDp);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcCompatibleInputs(request);
            inputs["dp-input"][0x41000] = 0x71;
            inputs["ldc-input"][0x41000] = 0x29;

            CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
            Assert.Equal(0x29, result.OutputBytes.Span[0x41000]);
            Assert.Equal(3, compiled.Plan.OrderedOperations.Count);
            Assert.DoesNotContain(compiled.Plan.OrderedOperations[0].ExclusiveMergeSlots,
                static slot => slot.SlotId == "ldc-input");
        }

        /// <summary>Omitting LDC preserves its absent slot and complete overlay output; AB retains the V2 plan.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcAbsentPreservesPublishedPlan(string layout)
        {
            if (layout == LdcAbLayout)
            {
                (IcRuleSelection ab, IcRuleCompileRequest abRequest) = Comparison.LdcCase(layout, false);
                (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection("NT51951", layout);
                CompiledComposition existing = Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), ab);
                IcCompiledRulePlan actual = Comparison.CompileLdcCase(ab, abRequest);
                Assert.Empty(NeutralPlanComparison.Compare(existing.Plan, actual.Plan));
                Assert.Empty(CompareNeutralExecution(TransportPlan(existing.Plan), TransportPlan(actual.Plan)));
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, false);
            IcCompiledRulePlan candidate = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcSyntheticInputs(request);
            byte[] expected = ExclusiveMergeByteOracle.Evaluate(checked((int)candidate.Plan.OutputInitialization.Capacity), 0xFF,
                [(inputs["dp-input"], 0, 0, inputs["dp-input"].Length), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000)]);

            CompositionExecutionResult result = CompositionEngine.Execute(candidate.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(expected, result.OutputBytes.ToArray());
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, Assert.Single(candidate.Plan.OrderedOperations).Kind);
            Assert.DoesNotContain(candidate.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input");
            Assert.DoesNotContain(candidate.Validations, static validation => validation.IssueCode == "LDC_UNIFORM_CONTENT_WARNING");
        }

        /// <summary>A selected empty or short LDC is a typed structural failure rather than an absent optional input.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0)]
        [InlineData(LdcStandard512Layout, 0x5DFFF)]
        [InlineData(LdcStandard1024Layout, 0)]
        [InlineData(LdcStandard1024Layout, 0x5DFFF)]
        [InlineData(LdcAbLayout, 0)]
        [InlineData(LdcAbLayout, 0x5DFFF)]
        public void LdcShortSelectionIsRefused(string layout, int length)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, ldcLength: length);

            IcFileError failure = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, failure.Code);
            Assert.Equal("ldc-input", failure.Subject);
        }

        /// <summary>Long Standard LDC containers neither warn nor extend output or paste their tail.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcLongInputKeepsDpExtentAndIgnoresItsTail(string layout)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }
            (IcRuleSelection rule, IcRuleCompileRequest exactRequest) = Comparison.LdcCase(layout, true);
            (IcRuleSelection _, IcRuleCompileRequest longRequest) = Comparison.LdcCase(layout, true, ldcLength: 0x110001);
            IcCompiledRulePlan exact = Comparison.CompileLdcCase(rule, exactRequest);
            IcCompiledRulePlan longer = Comparison.CompileLdcCase(rule, longRequest);
            Dictionary<string, byte[]> exactInputs = LdcCompatibleInputs(exactRequest);
            Dictionary<string, byte[]> longInputs = LdcCompatibleInputs(longRequest);
            longInputs["ldc-input"][^1] = 0x73;

            CompositionExecutionResult exactResult = CompositionEngine.Execute(exact.Plan, new CompositionExecutionInput(exactInputs));
            CompositionExecutionResult longResult = CompositionEngine.Execute(longer.Plan, new CompositionExecutionInput(longInputs));

            Assert.Equal(CompositionExecutionStatus.Succeeded, exactResult.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, longResult.Status);
            Assert.Empty(longResult.Issues);
            Assert.Equal(exactResult.OutputBytes.ToArray(), longResult.OutputBytes.ToArray());
        }

        /// <summary>Standard Merge pastes uniform LDC bytes without a plausibility warning; AB is unchanged.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcUniformBytesHaveNoStandardPlausibilityCheck(string layout)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Assert.DoesNotContain(compiled.Validations, static validation => validation.IssueCode == "LDC_UNIFORM_CONTENT_WARNING");
        }

        /// <summary>Desay with LDC has no admitted variant; without LDC the existing selection remains available.</summary>
        [Fact]
        public void LdcDesaySelectionIsRefusedBeforeCompilation()
        {
            const string binding = "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay";
            IcRuleInventorySelection inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes()
                .Where(static route => route.IcId == "NT51951").SelectMany(static route => route.Selections),
                static selection => selection.Binding == binding);
            IcRuleSelection absent = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(Comparison.Products.Catalog, "NT51951", binding, inventory.Facts)).Value;

            IcFileError refusal = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.Select(
                Comparison.Products.Catalog, "NT51951", binding, inventory.Facts.SetItem("ldc-input", IcFactValue.String("selected")))).Error;

            Assert.Equal(LdcAbLayout, absent.Layout.Id);
            Assert.Equal(IcFileErrorCode.NoVariant, refusal.Code);
        }

        /// <summary>The nominal 256K layout keeps the 1.2.1 overlay and extends to the selected LDC whole-file length.</summary>
        [Fact]
        public void LdcStandard256SelectionExtendsOutput()
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcStandard256Layout, true);
            IcCompiledRulePlan compiled = Comparison.CompareIndependentLdcPlan(rule, request);

            Assert.Equal(0x5D000, compiled.Plan.OutputInitialization.Capacity);
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, Assert.Single(compiled.Plan.OrderedOperations).Kind);
        }

    }

    private (IcRuleSelection Rule, IcRuleCompileRequest Request) LdcCase(
        string layout, bool includeLdc, bool includeDp = true, int? ldcLength = null)
    {
        (IcRuleCatalog catalog, IcRuleSelection seed) = EnvelopeSelection("NT51951", layout);
        ImmutableDictionary<string, IcFactValue> facts = includeLdc
            ? seed.Facts.SetItem("ldc-input", IcFactValue.String("selected")) : seed.Facts.Remove("ldc-input");
        facts = includeDp ? facts : facts.Remove("dp-ab-input");
        // 256k keeps the 1.2.1 whole-file overlay: no TP IC count fact and the 0x5D000 LDC container.
        facts = includeLdc && layout is not LdcAbLayout and not LdcStandard256Layout
            ? facts.SetItem("tp-ic-count", IcFactValue.Integer(1)) : facts;
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51951", seed.Binding.Id, facts)).Value;
        IcRuleCompileRequest request = layout == LdcAbLayout
            ? AbEnvelopeRequest(catalog, rule, 0x100000)
            : new IcRuleCompileRequest([new IcResolvedInput("dp-input", "dp-input", layout == LdcStandard256Layout ? 0x40000 : layout == LdcStandard512Layout ? 0x80000 : 0x100000),
                new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
        ImmutableArray<IcResolvedInput> inputs = [.. request.Inputs.Where(static input => input.SlotId != "ldc-input")];
        int length = ldcLength ?? (layout == LdcStandard256Layout ? 0x5D000 : 0x5E000);
        return (rule, request with { Inputs = includeLdc ? [.. inputs, new IcResolvedInput("ldc-input", "ldc-input", length)] : inputs });
    }

    private IcCompiledRulePlan CompileLdcCase(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        return Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(products.Catalog, rule, request)).Value;
    }

    private static Dictionary<string, byte[]> LdcCompatibleInputs(IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = LdcSyntheticInputs(request);
        foreach (byte[] bytes in inputs.Values)
        {
            Array.Fill(bytes, (byte)0xFF);
        }
        inputs["dp-input"][0] = 0;
        inputs["tp-input"][0xA000] = 1;
        inputs["ldc-input"][0x41000] = 2;
        return inputs;
    }

    private static Dictionary<string, byte[]> LdcSyntheticInputs(IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
        foreach (IcResolvedInput input in request.Inputs)
        {
            byte[] bytes = new byte[checked((int)input.Length)];
            Array.Fill(bytes, (byte)0x12);
            if (input.SlotId == "ldc-input")
            {
                bytes.AsSpan(0x41000, 0x1C000).Fill(0xA5);
                bytes[0x41000] = 0x31;
                bytes[input.Length == 0x5D000 ? 0x5CFFF : 0x5DFFF] = 0x73;
            }
            inputs.Add(input.BindingId, bytes);
        }
        return inputs;
    }
}
