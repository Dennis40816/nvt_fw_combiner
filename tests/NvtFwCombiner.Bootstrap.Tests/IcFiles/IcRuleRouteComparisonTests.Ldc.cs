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
    private const string LdcStandard1024Layout = "nt51951-standard-merge-1024k";
    private const string LdcAbLayout = "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks";

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Different Standard and AB LDC values fail atomically before postbuild.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, true)]
        [InlineData(LdcAbLayout, false)]
        public void LdcOverlayRejectsDifferentValuesWithoutOutput(string layout, bool includeDp)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, includeDp);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcSyntheticInputs(request);
            inputs["ldc-input"][0xA000] = 0x13;

            CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
            Assert.Empty(result.OutputBytes.ToArray());
            Assert.Contains(result.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeOverlap);
            CompositionOperation overlay = Assert.Single(compiled.Plan.OrderedOperations,
                static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, overlay.Kind);
            Assert.Equal(new ByteRange(0, 0x5D000), Assert.Single(overlay.ExclusiveMergeSlots,
                static slot => slot.SlotId == "ldc-input").SourceWindow);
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
        [InlineData(LdcStandard512Layout, 0x5CFFF)]
        [InlineData(LdcStandard1024Layout, 0)]
        [InlineData(LdcStandard1024Layout, 0x5CFFF)]
        [InlineData(LdcAbLayout, 0)]
        [InlineData(LdcAbLayout, 0x5CFFF)]
        public void LdcShortSelectionIsRefused(string layout, int length)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, ldcLength: length);

            IcFileError failure = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, failure.Code);
            Assert.Equal("ldc-input", failure.Subject);
        }

        /// <summary>Long Standard LDC containers keep their warning and contribute their complete tail.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcLongInputWarnsAndIncludesItsTail(string layout)
        {
            (IcRuleSelection rule, IcRuleCompileRequest exactRequest) = Comparison.LdcCase(layout, true);
            (IcRuleSelection _, IcRuleCompileRequest longRequest) = Comparison.LdcCase(layout, true, ldcLength: 0x5D001);
            IcCompiledRulePlan exact = Comparison.CompileLdcCase(rule, exactRequest);
            IcCompiledRulePlan longer = Comparison.CompileLdcCase(rule, longRequest);

            Dictionary<string, byte[]> exactInputs = layout == LdcAbLayout ? LdcAbInputs(rule, exactRequest) : LdcCompatibleInputs(exactRequest);
            Dictionary<string, byte[]> longInputs = layout == LdcAbLayout ? LdcAbInputs(rule, longRequest) : LdcCompatibleInputs(longRequest);
            longInputs["ldc-input"][0x5CFFF] = exactInputs["ldc-input"][0x5CFFF];
            longInputs["ldc-input"][0x5D000] = 0x73;

            CompositionExecutionResult exactResult = layout == LdcAbLayout ? ExecuteLdcAbBeforeProcessor(exact.Plan, exactInputs)
                : CompositionEngine.Execute(exact.Plan, new CompositionExecutionInput(exactInputs));
            CompositionExecutionResult longResult = layout == LdcAbLayout ? ExecuteLdcAbBeforeProcessor(longer.Plan, longInputs)
                : CompositionEngine.Execute(longer.Plan, new CompositionExecutionInput(longInputs));
            byte[] expected = exactResult.OutputBytes.ToArray();
            expected[0x5D000] = 0x73;

            Assert.Equal(CompositionExecutionStatus.Succeeded, exactResult.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, longResult.Status);
            Assert.Empty(exactResult.Issues);
            CompositionIssue warning = Assert.Single(longResult.Issues);
            Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthUnexpected, warning.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
            Assert.Equal(expected, longResult.OutputBytes.ToArray());
        }

        /// <summary>Uniform detection shares the existing evaluator and examines exactly the LDC source slice.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcUniformWarningUsesOnlyItsDeclaredSourceRange(string layout)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompiledUniformInputRangeValidation requirement = Assert.Single(compiled.Validations
                .OfType<CompiledUniformInputRangeValidation>(), static validation => validation.AddressSpaceId == "ldc-input");
            Assert.Equal(new ByteRange(0x41000, 0x1C000), Assert.Single(requirement.Ranges));
            byte[] bytes = new byte[0x5D001];
            bytes[0x40FFF] = 1;
            bytes[0x5D000] = 2;

            CompositionIssue warning = Assert.IsType<CompositionIssue>(CompiledInputLoadValidationEvaluator.Evaluate(bytes, requirement).Issue);

            Assert.Equal("LDC_UNIFORM_CONTENT_WARNING", warning.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
            int[] boundaryOffsets = [0x41000, 0x5CFFF];
            foreach (int offset in boundaryOffsets)
            {
                bytes[offset] = 3;
                Assert.Null(CompiledInputLoadValidationEvaluator.Evaluate(bytes, requirement).Issue);
                bytes[offset] = 0;
            }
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

        /// <summary>The smaller Standard layout cannot admit an LDC input whose target would escape its image.</summary>
        [Fact]
        public void LdcStandard256SelectionIsNotSupported()
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection("NT51951", "nt51951-standard-merge-256k");
            IcRuleCompileRequest request = new([new IcResolvedInput("dp-input", "dp-input", 0x40000),
                new IcResolvedInput("tp-input", "tp-input", 0x37000), new IcResolvedInput("ldc-input", "ldc-input", 0x5D000)], [], []);

            IcFileError refusal = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.DanglingReference, refusal.Code);
            Assert.Equal("ldc-input", refusal.Subject);
        }
    }

    private (IcRuleSelection Rule, IcRuleCompileRequest Request) LdcCase(
        string layout, bool includeLdc, bool includeDp = true, int ldcLength = 0x5D000)
    {
        (IcRuleCatalog catalog, IcRuleSelection seed) = EnvelopeSelection("NT51951", layout);
        ImmutableDictionary<string, IcFactValue> facts = includeLdc
            ? seed.Facts.SetItem("ldc-input", IcFactValue.String("present")) : seed.Facts.Remove("ldc-input");
        facts = includeDp ? facts : facts.Remove("dp-ab-input");
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51951", seed.Binding.Id, facts)).Value;
        IcRuleCompileRequest request = layout == LdcAbLayout
            ? AbEnvelopeRequest(catalog, rule, 0x100000)
            : new IcRuleCompileRequest([new IcResolvedInput("dp-input", "dp-input", layout == LdcStandard512Layout ? 0x80000 : 0x100000),
                new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
        ImmutableArray<IcResolvedInput> inputs = [.. request.Inputs.Where(static input => input.SlotId != "ldc-input")];
        return (rule, request with { Inputs = includeLdc ? [.. inputs, new IcResolvedInput("ldc-input", "ldc-input", ldcLength)] : inputs });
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
                bytes[0x5CFFF] = 0x73;
            }
            inputs.Add(input.BindingId, bytes);
        }
        return inputs;
    }
}
