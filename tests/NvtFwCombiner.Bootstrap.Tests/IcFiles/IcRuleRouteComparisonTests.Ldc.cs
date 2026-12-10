// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises optional NT51951 display copies using synthetic inputs and the shared compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const string LdcStandard512Layout = "nt51951-standard-merge-512k";
    private const string LdcStandard1024Layout = "nt51951-standard-merge-1024k";
    private const string LdcAbLayout = "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks";

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Host transport changes only the display slices, including both banks with or without a DP seed.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, true)]
        [InlineData(LdcAbLayout, false)]
        public void LdcCopyChangesOnlyDeclaredOutputSlices(string layout, bool includeDp)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true, includeDp))
            {
                return;
            }

            (IcRuleSelection absent, IcRuleCompileRequest beforeRequest) = Comparison.LdcCase(layout, false, includeDp);
            (IcRuleSelection present, IcRuleCompileRequest afterRequest) = Comparison.LdcCase(layout, true, includeDp);
            IcCompiledRulePlan before = Comparison.CompileLdcCase(absent, beforeRequest);
            IcCompiledRulePlan after = Comparison.CompileLdcCase(present, afterRequest);
            Dictionary<string, byte[]> inputs = LdcSyntheticInputs(afterRequest);

            // Reuse host transport execution; external processor bytes are not simulated or certified.
            CompositionExecutionResult baseline = CompositionEngine.Execute(TransportPlan(before.Plan),
                new CompositionExecutionInput(LdcSyntheticInputs(beforeRequest)));
            CompositionExecutionResult result = CompositionEngine.Execute(TransportPlan(after.Plan),
                new CompositionExecutionInput(inputs));

            Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
            byte[] expected = baseline.OutputBytes.ToArray();
            int[] targetStarts = layout == LdcAbLayout ? [0x41000, 0xC1000] : [0x41000];
            foreach (int start in targetStarts)
            {
                inputs["ldc-input"].AsSpan(0x41000, 0x1C000).CopyTo(expected.AsSpan(start, 0x1C000));
            }
            Assert.Equal(expected, result.OutputBytes.ToArray());

            CompositionOperation[] copies = [.. after.Plan.OrderedOperations.Where(static operation => operation.SourceSpaceId == "ldc-input")];
            Assert.Equal(targetStarts.Length, copies.Length);
            Assert.Equal(targetStarts.Select(static start => new ByteRange(start, 0x1C000)), copies.Select(static copy => copy.TargetRange));
            Assert.All(copies, copy =>
            {
                Assert.Equal(CompositionOperationKind.CopyRange, copy.Kind);
                Assert.Equal(new ByteRange(0x41000, 0x1C000), copy.SourceRange);
                Assert.Equal("output-image", copy.TargetSpaceId);
                Assert.Equal(includeDp ? OverlapPolicy.ReplaceExisting : OverlapPolicy.Reject, copy.OverlapPolicy);
            });
        }

        /// <summary>Omitting LDC preserves the V2 operation fingerprint and complete synthetic host-stage output.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcAbsentPreservesPublishedPlan(string layout)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, false);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection("NT51951", layout);
            CompiledComposition existing = layout == LdcAbLayout
                ? Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule)
                : Comparison.CompileSelectedStandard(Comparison.RouteIdentity(route.RouteId), rule);
            IcCompiledRulePlan candidate = Comparison.CompileLdcCase(rule, request);

            Assert.Equal(CompiledComposition.FingerprintRulePlan(existing.Plan), CompiledComposition.FingerprintRulePlan(candidate.Plan));
            Assert.Empty(NeutralPlanComparison.Compare(existing.Plan, candidate.Plan));
            Assert.Empty(CompareNeutralExecution(TransportPlan(existing.Plan), TransportPlan(candidate.Plan)));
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

        /// <summary>Long LDC containers warn while only the declared source coverage reaches the output.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcLongInputWarnsWithoutCopyingItsTail(string layout)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest exactRequest) = Comparison.LdcCase(layout, true);
            (IcRuleSelection _, IcRuleCompileRequest longRequest) = Comparison.LdcCase(layout, true, ldcLength: 0x5D001);
            IcCompiledRulePlan exact = Comparison.CompileLdcCase(rule, exactRequest);
            IcCompiledRulePlan longer = Comparison.CompileLdcCase(rule, longRequest);

            CompositionExecutionResult exactResult = CompositionEngine.Execute(TransportPlan(exact.Plan),
                new CompositionExecutionInput(LdcSyntheticInputs(exactRequest)));
            CompositionExecutionResult longResult = CompositionEngine.Execute(TransportPlan(longer.Plan),
                new CompositionExecutionInput(LdcSyntheticInputs(longRequest)));

            Assert.Equal(CompositionExecutionStatus.Succeeded, exactResult.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, longResult.Status);
            Assert.Empty(exactResult.Issues);
            CompositionIssue warning = Assert.Single(longResult.Issues);
            Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthUnexpected, warning.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
            Assert.Equal(exactResult.OutputBytes.ToArray(), longResult.OutputBytes.ToArray());
        }

        /// <summary>Uniform detection shares the existing evaluator and examines exactly the LDC source slice.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout)]
        [InlineData(LdcStandard1024Layout)]
        [InlineData(LdcAbLayout)]
        public void LdcUniformWarningUsesOnlyItsDeclaredSourceRange(string layout)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true))
            {
                return;
            }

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
            ? seed.Facts.SetItem("ldc-input", IcFactValue.String("selected")) : seed.Facts.Remove("ldc-input");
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
