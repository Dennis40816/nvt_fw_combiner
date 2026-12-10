// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises optional NT51951 overlays and unchanged AB refusals through the shared compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcStandard512Layout = "nt51951-standard-merge-512k";
    private const string LdcAbLayout = "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks";

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Different Standard LDC values fail atomically; unpublished AB LDC remains refused.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcAbLayout, true)]
        [InlineData(LdcAbLayout, false)]
        public void LdcOverlayRejectsDifferentValuesWithoutOutput(string layout, bool includeDp)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true, includeDp))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, includeDp);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcSyntheticInputs(request);

            CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
            Assert.Empty(result.OutputBytes.ToArray());
            Assert.Contains(result.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeOverlap);
            CompositionOperation overlay = Assert.Single(compiled.Plan.OrderedOperations);
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, overlay.Kind);
            Assert.Equal(new ByteRange(0, 0x5D000), Assert.Single(overlay.ExclusiveMergeSlots,
                static slot => slot.SlotId == "ldc-input").SourceWindow);
        }

        /// <summary>Omitting LDC preserves its absent slot and complete overlay output; AB retains the V2 plan.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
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

        /// <summary>A selected empty LDC is a typed structural failure rather than an absent optional input.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0)]
        [InlineData(LdcAbLayout, 0)]
        [InlineData(LdcAbLayout, 0x5CFFF)]
        public void LdcEmptySelectionIsRefused(string layout, int length)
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

        /// <summary>Standard LDC lengths have no fixed-window minimum or size warning and retain every byte.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0x5CFFF)]
        [InlineData(LdcStandard512Layout, 0x5D001)]
        public void LdcAnyNonemptyLengthIncludesItsWholeFileWithoutSizeWarning(string layout, int length)
        {
            ArgumentNullException.ThrowIfNull(layout);
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, ldcLength: length);

            IcCompiledRulePlan compiled = Comparison.CompareIndependentLdcPlan(rule, request);
            Dictionary<string, byte[]> inputs = LdcCompatibleInputs(request);
            CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
            Assert.Empty(result.Issues);
        }

        /// <summary>The smallest nonempty LDC contributes its byte without truncation or a size warning.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        public void LdcSingleByteSelectionParticipatesAtItsOwnAddress(string layout)
        {
            ArgumentNullException.ThrowIfNull(layout);
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, ldcLength: 1);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            AssertSingleByteLdcOutput(compiled.Plan, request);
        }

        /// <summary>A uniform LDC contributes its complete file without a plausibility warning; DP and TP checks remain.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcUniformContentHasNoWarningAndKeepsDpTpChecks(string layout)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcCompatibleInputs(request);
            Array.Fill(inputs["ldc-input"], (byte)0xFF);
            byte[] expected = ExclusiveMergeByteOracle.Evaluate(inputs.Values.Max(static bytes => bytes.Length), 0xFF,
                [(inputs["dp-input"], 0, 0, inputs["dp-input"].Length), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000),
                    (inputs["ldc-input"], 0, 0, inputs["ldc-input"].Length)]);

            CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
            Assert.Equal(expected, result.OutputBytes.ToArray());
            Assert.Empty(result.Issues);
            Assert.DoesNotContain(compiled.Validations, static validation => validation.IssueCode == "LDC_UNIFORM_CONTENT_WARNING");
            Assert.Contains(compiled.Validations, static validation => validation.IssueCode == "DP_UNIFORM_CONTENT_WARNING");
            Assert.Contains(compiled.Validations, static validation => validation.IssueCode == "TP_UNIFORM_CONTENT_WARNING");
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

        /// <summary>A short DP extends to the selected LDC whole-file length in the shared template.</summary>
        [Fact]
        public void LdcShortDpSelectionExtendsOutput()
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcStandard512Layout, true);
            request = request with { Inputs = [.. request.Inputs.Select(static input => input.SlotId == "dp-input" ? input with { Length = 0x40000 } : input)] };
            IcCompiledRulePlan compiled = Comparison.CompareIndependentLdcPlan(rule, request);

            Assert.Equal(0x5D000, compiled.Plan.OutputInitialization.Capacity);
        }

    }

    private (IcRuleSelection Rule, IcRuleCompileRequest Request) LdcCase(
        string layout, bool includeLdc, bool includeDp = true, int ldcLength = 0x5D000)
    {
        (IcRuleCatalog catalog, IcRuleSelection seed) = EnvelopeSelection("NT51951", layout);
        ImmutableDictionary<string, IcFactValue> facts = includeLdc
            ? seed.Facts.SetItem("ldc-input", IcFactValue.String("selected")) : seed.Facts.Remove("ldc-input");
        facts = includeDp ? facts : facts.Remove("dp-ab-input");
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51951", seed.Binding.Id, facts)).Value;
        IcRuleCompileRequest request = layout == LdcAbLayout
            ? AbEnvelopeRequest(catalog, rule, 0x100000)
            : new IcRuleCompileRequest([new IcResolvedInput("dp-input", "dp-input", 0x80000),
                new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
        ImmutableArray<IcResolvedInput> inputs = [.. request.Inputs.Where(static input => input.SlotId != "ldc-input")];
        return (rule, request with { Inputs = includeLdc ? [.. inputs, new IcResolvedInput("ldc-input", "ldc-input", ldcLength)] : inputs });
    }

    private IcCompiledRulePlan CompileLdcCase(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        return Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(products.Catalog, rule, request)).Value;
    }

    private static void AssertSingleByteLdcOutput(CompositionPlan plan, IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = request.Inputs.ToDictionary(static input => input.BindingId,
            static input => Enumerable.Repeat((byte)0xFF, checked((int)input.Length)).ToArray(), StringComparer.Ordinal);
        _ = Assert.Single(inputs["ldc-input"]);
        inputs["dp-input"][0x100] = 7;
        inputs["tp-input"][0xA000] = 1;
        inputs["ldc-input"][0] = 2;
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(inputs.Values.Max(static bytes => bytes.Length), 0xFF,
            [(inputs["dp-input"], 0, 0, inputs["dp-input"].Length), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000),
                (inputs["ldc-input"], 0, 0, 1)]);

        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Empty(result.Issues);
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
                bytes.AsSpan(0x41000, Math.Min(0x1C000, bytes.Length - 0x41000)).Fill(0xA5);
                bytes[0x41000] = 0x31;
                bytes[Math.Min(0x5CFFF, bytes.Length - 1)] = 0x73;
            }
            inputs.Add(input.BindingId, bytes);
        }
        return inputs;
    }
}
