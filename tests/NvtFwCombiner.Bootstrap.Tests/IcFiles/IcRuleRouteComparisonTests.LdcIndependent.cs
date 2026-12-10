// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the complete selected LDC output against the source-first oracle.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group06
    {
        /// <summary>The accepted rule is independent of map capacity and retains every whole-file contributor.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0x40000, 0x5D000)]
        [InlineData(LdcStandard512Layout, 0x80000, 0x5D000)]
        [InlineData(LdcStandard512Layout, 0x100000, 0x5D000)]
        [InlineData(LdcStandard512Layout, 0x40000, 0x110001)]
        [InlineData(LdcStandard512Layout, 0x80000, 0x110001)]
        [InlineData(LdcStandard512Layout, 0x100000, 0x110001)]
        public void LdcIndependentOracleComparesFullOutputAndAtomicOverlaps(string layout, int dpLength, int ldcLength)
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
            new IcResolvedInput("tp-input", "tp-input", 0x37000), new IcResolvedInput("ldc-input", "ldc-input", 0x5D000)], [], []);
        IcCompiledRulePlan compiled = CompareIndependentLdcPlan(rule, request);
        long ldcTemplateLength = IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(
            rule.Layout.Inputs["ldc-input"], rule.Plan.Mark).Length;
        IcRuleCompileRequest templateRequest = request with
        {
            Inputs = [.. request.Inputs.Select(input => input.SlotId == "ldc-input" ? input with { Length = ldcTemplateLength } : input)],
        };
        IcCompiledRulePlan template = CompileLdcCase(rule, templateRequest);
        AssertSingleByteLdcOutput(template.Plan, templateRequest);
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", rule.Layout.Id);
        CompiledComposition namingBaseline = CompileSelectedStandard(identity, rule with { Facts = rule.Facts.Remove("ldc-input") });
        return new IcRuleRouteComparisonResult("PASS", true, "Complete synthetic output and atomic overlaps match the independent rule oracle.")
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(template.Plan),
            Projection = CompareContractProjection(namingBaseline, rule, compiled, request.Inputs),
        };
    }

    // The pin generator uses the same independent evidence, never a plan-derived expected image.
    internal IcCompiledRulePlan CompareIndependentLdcPlan(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        IcCompiledRulePlan compiled = CompileLdcCase(rule, request);
        AssertIndependentLdcOutput(compiled.Plan, request);
        return compiled;
    }

    private static void AssertIndependentLdcOutput(CompositionPlan plan, IcRuleCompileRequest request)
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

    private CanonicalCompiledRoute CompileIndependentPublishedLdc(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        (IcRuleSelection _, IcRuleCompileRequest request) = LdcCase(selection.Layout.Id, true);
        FirmwareArtifactPayload[] captures = [.. LdcCompatibleInputs(request).Select(static pair =>
            new FirmwareArtifactPayload(pair.Key, pair.Value))];
        // Like the product runtime compiler, captured inputs select the single published map; an explicit
        // map ID is reserved for routes that declare a map-selection prerequisite.
        CanonicalCompiledRoute actual = compiler.CompileMapBoundPublication(identity, selection.Layout.Size.Length!.Value,
            captures, ["dp-input", "tp-input", "ldc-input"], null, null).Require();
        AssertIndependentLdcOutput(actual.Composition.Plan, request);
        Assert.Equal(["dp-input", "ldc-input", "tp-input"], actual.Composition.V2Details.InputContract.Slots
            .Select(static slot => slot.SlotId).Order(StringComparer.Ordinal));
        products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract.ValidateCompilation(
            identity, actual.Composition, actual.MetadataPlan, null);
        return actual;
    }
}
