// Copyright (c) 2026. All rights reserved.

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
        /// <summary>512k/1024k paste only the primary LDC windows.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, 0x80000, 0x5E000)]
        [InlineData(LdcStandard1024Layout, 0x100000, 0x5E000)]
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

    // The pin generator uses the same independent evidence, never a plan-derived expected image.
    internal IcCompiledRulePlan CompareIndependentLdcPlan(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        IcCompiledRulePlan compiled = CompileLdcCase(rule, request);
        AssertIndependentLdcOutput(compiled.Plan, request);
        return compiled;
    }

    private static void AssertIndependentLdcOutput(CompositionPlan plan, IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = LdcSyntheticInputs(request);
        byte[] dp = inputs["dp-input"];
        byte[] tp = inputs["tp-input"];
        byte[] ldc = inputs["ldc-input"];
        Array.Fill(tp, (byte)0x22);
        ldc[0x41001] = 0xFF;
        int length = Math.Max(dp.Length, tp.Length);
        byte[] expected = new byte[length];
        Array.Fill(expected, (byte)0xFF);
        dp.CopyTo(expected, 0);
        tp.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        CopyExpectedLdcPrimary(expected, ldc, 1);
        byte[] originalLdc = [.. ldc];

        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(length, result.OutputBytes.Length);
        GoldenAssert.AssertEqualsGolden(expected, result.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(originalLdc, ldc);
        Assert.DoesNotContain(result.Issues, static issue =>
            issue.Code is CompositionIssueCodes.ExecutionExclusiveMergeOverlap or CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);

        // Equal DP/TP bytes raise no warning, and an LDC byte outside the declared windows never reaches the output.
        dp[0xA000] = 0x22;
        ldc[0xA000] = 5;
        CompositionExecutionResult outsideWindow = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        Assert.Equal(CompositionExecutionStatus.Succeeded, outsideWindow.Status);
        GoldenAssert.AssertEqualsGolden(expected, outsideWindow.OutputBytes.ToArray());
        Assert.DoesNotContain(outsideWindow.Issues, static issue =>
            issue.Code is CompositionIssueCodes.ExecutionExclusiveMergeOverlap or CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);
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
