// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the complete selected LDC output against the source-first oracle.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group06
    {
        /// <summary>512k/1024k paste only the primary LDC windows; 256k keeps every whole-file contributor.</summary>
        [Theory]
        [InlineData(LdcStandard256Layout, 0x40000, 0x5D000)]
        [InlineData(LdcStandard512Layout, 0x80000, 0x5E000)]
        [InlineData(LdcStandard1024Layout, 0x100000, 0x5E000)]
        [InlineData(LdcStandard256Layout, 0x40000, 0x110001)]
        [InlineData(LdcStandard512Layout, 0x80000, 0x110001)]
        [InlineData(LdcStandard1024Layout, 0x100000, 0x110001)]
        public void LdcIndependentOracleComparesFullOutputAndPrimaryPastes(string layout, int dpLength, int ldcLength)
        {
            ArgumentNullException.ThrowIfNull(layout);
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, ldcLength: ldcLength);
            request = request with
            {
                Inputs = [.. request.Inputs.Select(input => input.SlotId == "dp-input" ? input with { Length = dpLength } : input)],
            };

            _ = Comparison.CompareIndependentLdcPlan(rule, request);
        }
    }

    internal IcRuleRouteComparisonResult CompareIndependentLdcTemplate(IcRuleSelection rule)
    {
        IcRuleCompileRequest request = new([new IcResolvedInput("dp-input", "dp-input", rule.Layout.Size.Length!.Value),
            new IcResolvedInput("tp-input", "tp-input", 0x37000),
            new IcResolvedInput("ldc-input", "ldc-input", rule.Layout.Id == LdcStandard256Layout ? 0x5D000 : 0x5E000)], [], []);
        IcCompiledRulePlan compiled = CompareIndependentLdcPlan(rule, request);
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", rule.Layout.Id);
        CompiledComposition namingBaseline = CompileSelectedStandard(identity, rule with { Facts = rule.Facts.Remove("ldc-input") });
        return new IcRuleRouteComparisonResult("PASS", true, "Complete synthetic output and atomic overlaps match the independent rule oracle.")
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan),
            Plan = compiled.Plan,
            Projection = CompareContractProjection(namingBaseline, rule, compiled, request.Inputs),
        };
    }

    // The pin generator uses the same independent evidence, never a plan-derived expected image.
    internal IcCompiledRulePlan CompareIndependentLdcPlan(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        IcCompiledRulePlan compiled = CompileLdcCase(rule, request);
        AssertIndependentLdcOutput(compiled.Plan, request, rule.Layout.Id == LdcStandard256Layout);
        return compiled;
    }

    private static void AssertIndependentLdcOutput(CompositionPlan plan, IcRuleCompileRequest request, bool wholeFileOverlay)
    {
        if (wholeFileOverlay)
        {
            AssertIndependentWholeFileLdcOutput(plan, request);
            return;
        }

        Dictionary<string, byte[]> inputs = LdcCompatibleInputs(request);
        byte[] dp = inputs["dp-input"];
        byte[] tp = inputs["tp-input"];
        byte[] ldc = inputs["ldc-input"];
        ldc[0x20] = 3;
        ldc[^1] = 4;
        tp[0] = 0x63;
        int length = Math.Max(dp.Length, tp.Length);
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(length, 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000)]);
        CopyExpectedLdcPrimary(expected, ldc, 1);
        byte[] originalLdc = [.. ldc];

        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(length, result.OutputBytes.Length);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(originalLdc, ldc);
        Assert.Equal(0, result.OutputBytes.Span[0]);
        Assert.Equal(0xFF, result.OutputBytes.Span[0x37000]);
        Assert.DoesNotContain(result.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);

        dp[0xA000] = 1;
        ldc[0xA000] = 1;
        CompositionExecutionResult same = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        CompositionIssue warning = Assert.Single(same.Issues, static issue =>
            issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);
        Assert.Equal(CompositionExecutionStatus.Succeeded, same.Status);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        Assert.Equal(expected, same.OutputBytes.ToArray());
        ExclusiveMergeOverlapDiagnostic diagnostic = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(warning.ExclusiveMergeOverlap);
        Assert.Equal(["dp-input", "tp-input"], Assert.Single(diagnostic.Ranges).SlotIds);

        ldc[0xA000] = 5;
        CompositionExecutionResult outsideWindow = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        Assert.Equal(CompositionExecutionStatus.Succeeded, outsideWindow.Status);
        Assert.Equal(expected, outsideWindow.OutputBytes.ToArray());

    }

    private CanonicalCompiledRoute CompileIndependentPublishedLdc(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CanonicalCompiledRoute actual = compiler.CompileMapBoundPublication(identity, selection.Layout.Size.Length!.Value,
            [], ["dp-input", "tp-input", "ldc-input"], selection.Layout.Id, null, declarationOnly: true).Require();
        (IcRuleSelection _, IcRuleCompileRequest request) = LdcCase(selection.Layout.Id, true);
        AssertIndependentLdcOutput(actual.Composition.Plan, request, selection.Layout.Id == LdcStandard256Layout);
        Assert.Equal(["dp-input", "ldc-input", "tp-input"], actual.Composition.V2Details.InputContract.Slots
            .Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
        products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract.ValidateCompilation(
            identity, actual.Composition, actual.MetadataPlan, null);
        return actual;
    }

    // The 256k route keeps the 1.2.1 whole-file LDC overlay; this is the trunk oracle unchanged.
    private static void AssertIndependentWholeFileLdcOutput(CompositionPlan plan, IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = LdcCompatibleInputs(request);
        byte[] dp = inputs["dp-input"];
        byte[] tp = inputs["tp-input"];
        byte[] ldc = inputs["ldc-input"];
        ldc[0x20] = 3;
        ldc[^1] = 4;
        tp[0] = 0x63;
        int length = Math.Max(dp.Length, Math.Max(tp.Length, ldc.Length));
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(length, 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000), (ldc, 0, 0, ldc.Length)]);
        byte[] originalLdc = [.. ldc];

        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(length, result.OutputBytes.Length);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(originalLdc, ldc);
        Assert.Equal(0, result.OutputBytes.Span[0]);
        Assert.Equal(0xFF, result.OutputBytes.Span[0x37000]);
        Assert.DoesNotContain(result.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);

        dp[0xA000] = 1;
        ldc[0xA000] = 1;
        CompositionExecutionResult same = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        CompositionIssue warning = Assert.Single(same.Issues, static issue =>
            issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);
        Assert.Equal(CompositionExecutionStatus.Succeeded, same.Status);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        Assert.Equal(expected, same.OutputBytes.ToArray());
        ExclusiveMergeOverlapDiagnostic diagnostic = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(warning.ExclusiveMergeOverlap);
        Assert.Equal(["dp-input", "tp-input", "ldc-input"], Assert.Single(diagnostic.Ranges).SlotIds);

        ldc[0xA000] = 5;
        byte[] conflictingLdc = [.. ldc];
        Assert.Empty(ExclusiveMergeByteOracle.Evaluate(length, 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000), (ldc, 0, 0, ldc.Length)]));
        CompositionExecutionResult different = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        Assert.Equal(CompositionExecutionStatus.Failed, different.Status);
        Assert.Empty(different.OutputBytes.ToArray());
        Assert.Contains(different.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeOverlap);
        Assert.Equal(conflictingLdc, ldc);
    }

    internal static void CopyExpectedLdcPrimary(byte[] expected, byte[] ldc, byte count)
    {
        if (count == 1)
        {
            ldc.AsSpan(0x41000, 0x1000).CopyTo(expected.AsSpan(0x41000));
            ldc.AsSpan(0x43000, 0x1B000).CopyTo(expected.AsSpan(0x43000));
        }
        else
        {
            ldc.AsSpan(0x41000, 0x1D000).CopyTo(expected.AsSpan(0x41000));
        }
    }
}
