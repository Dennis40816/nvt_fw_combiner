// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Measures declared absolute/replace and exclusive routes against independent full-output expectations.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>All six canonical capacities and dynamic lengths match complete independent byte expectations.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000, 0x37000, 0)]
    [InlineData("NT51950", 0x80000, 0x37000, 0)]
    [InlineData("NT51950", 0x100000, 0x37000, 0)]
    [InlineData("NT51951", 0x40000, 0x37000, 0)]
    [InlineData("NT51951", 0x80000, 0x37000, 0)]
    [InlineData("NT51951", 0x100000, 0x37000, 0)]
    [InlineData("NT51950", 0x40001, 0x37000, 0)]
    [InlineData("NT51951", 0x40001, 0x37000, 0)]
    [InlineData("NT51950", 0x40000, 0x40000, 0)]
    [InlineData("NT51950", 0x80000, 0x80000, 0)]
    [InlineData("NT51950", 0x100000, 0x100000, 0)]
    [InlineData("NT51951", 0x40000, 0x40000, 0)]
    [InlineData("NT51951", 0x80000, 0x80000, 0)]
    [InlineData("NT51951", 0x100000, 0x100000, 0)]
    [InlineData("NT51951", 0x40000, 0x37000, 0x5D000)]
    public void StandardRoutesMatchCompleteIndependentOracle(string icId, int dpLength, int tpLength, int ldcLength)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = RouteExample(icId, dpLength, tpLength, ldcLength);
        Dictionary<string, byte[]> inputs = request.Inputs.ToDictionary(static input => input.BindingId,
            static input => EmptyBytes(checked((int)input.Length)), StringComparer.Ordinal);
        bool exclusive = selection.Plan.Steps[0].Kind == IcStepKind.Overlay;
        inputs["dp-input"][0] = 0;
        inputs["dp-input"][^1] = 7;
        inputs["tp-input"][0xA000] = 1;
        inputs["tp-input"][0x36FFF] = 2;
        inputs["tp-input"][0] = 9;
        List<(byte[] Bytes, int SourceStart, int DestinationStart, int Length)> windows =
            [(inputs["dp-input"], 0, 0, dpLength), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000)];
        if (ldcLength > 0)
        {
            inputs["ldc-input"][0x41000] = 3;
            inputs["ldc-input"][^1] = 4;
            windows.Add((inputs["ldc-input"], 0, 0, ldcLength));
        }
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(Math.Max(dpLength, ldcLength), 0xFF, windows);
        if (!exclusive)
        {
            Array.Fill(inputs["dp-input"], (byte)0x11);
            Array.Fill(inputs["tp-input"], (byte)0x22);
            inputs["dp-input"].CopyTo(expected, 0);
            inputs["tp-input"].AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        }

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        if (exclusive)
        {
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, Assert.Single(compiled.Plan.OrderedOperations).Kind);
        }
        else
        {
            Assert.Equal(2, compiled.Plan.OrderedOperations.Count);
            Assert.All(compiled.Plan.OrderedOperations, static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));
        }
        Assert.DoesNotContain(result.Issues, static issue =>
            issue.Code is CompositionIssueCodes.ExecutionExclusiveMergeOverlap or CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);
        Assert.Equal(dpLength, compiled.SourceEnvelope?.ActualSourceLength ?? dpLength);
        Assert.Equal(expected.Length, compiled.SourceEnvelope?.ActualOutputLength ?? expected.Length);
        Assert.DoesNotContain(compiled.Plan.OrderedOperations, static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor);
    }

    /// <summary>
    /// The 512k and 1024k LDC route copies DP and replaces the TP window, then replaces only the declared primary
    /// LDC windows at the same flash addresses; a pasted window replaces DP bytes, blank bytes included.
    /// </summary>
    [Theory]
    [InlineData(0x80000, 1)]
    [InlineData(0x80000, 2)]
    [InlineData(0x100000, 1)]
    [InlineData(0x100000, 2)]
    public void StandardLdcPasteMatchesCompleteIndependentOracle(int dpLength, int tpIcCount)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) =
            RouteExample("NT51951", dpLength, 0x37000, 0x5E000, tpIcCount);
        Dictionary<string, byte[]> inputs = request.Inputs.ToDictionary(static input => input.BindingId,
            static input => EmptyBytes(checked((int)input.Length)), StringComparer.Ordinal);
        byte[] dp = inputs["dp-input"];
        byte[] tp = inputs["tp-input"];
        byte[] ldc = inputs["ldc-input"];
        dp[0] = 0;
        dp[^1] = 7;
        dp[0x40FFF] = 0x21;
        dp[0x41000] = 5;
        dp[0x42000] = 6;
        dp[0x50000] = 0x11;
        dp[0x5E000] = 0x22;
        tp[0] = 9;
        tp[0xA000] = 1;
        tp[0x36FFF] = 2;
        ldc[0x40FFF] = 0x31;
        ldc[0x41000] = 3;
        ldc[0x42000] = 8;
        ldc[0x5DFFF] = 4;
        (int Start, int Length)[] ldcWindows = tpIcCount == 1
            ? [(0x41000, 0x1000), (0x43000, 0x1B000)]
            : [(0x41000, 0x1D000)];
        dp.AsSpan(0xA000, 0x2D000).Fill(0x11);
        byte[] expected = [.. dp];
        tp.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        foreach ((int start, int length) in ldcWindows)
        {
            Array.Copy(ldc, start, expected, start, length);
        }

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(tpIcCount == 1 ? (byte)6 : (byte)8, expected[0x42000]);
        Assert.Equal(2 + ldcWindows.Length, compiled.Plan.OrderedOperations.Count);
        Assert.All(compiled.Plan.OrderedOperations, static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));
        Assert.DoesNotContain(result.Issues, static issue =>
            issue.Code is CompositionIssueCodes.ExecutionExclusiveMergeOverlap or CompositionIssueCodes.ExecutionExclusiveMergeEqualValues);
        Assert.DoesNotContain(compiled.Plan.OrderedOperations, static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor);
    }

    /// <summary>DP-versus-TP admission also applies with LDC selected and with nonstandard DP lengths.</summary>
    [Theory]
    [InlineData("NT51950", 0x40001, 0)]
    [InlineData("NT51951", 0x40000, 0x5D000)]
    [InlineData("NT51951", 0x80000, 0x5E000)]
    [InlineData("NT51951", 0x100000, 0x5E000)]
    public void LongerTpCannotExtendStandardOutput(string icId, int dpLength, int ldcLength)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) =
            RouteExample(icId, dpLength, dpLength + 1, ldcLength, 1);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(FormattableString.Invariant(
            $"DP must be the longest input: DP effective length = 0x{dpLength:X} bytes; TP effective length = 0x{dpLength + 1:X} bytes."), issue.Message);
    }

    /// <summary>The retained LDC minimum rejects a short file even when DP already covers the output.</summary>
    [Theory]
    [InlineData(0x80000)]
    [InlineData(0x100000)]
    public void StandardCopiesRetainLdcMinimum(int dpLength)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = RouteExample("NT51951", dpLength, 0x37000, 0x5CFFF);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("ldc-input", error.Subject);
    }

    private static byte[] EmptyBytes(int length)
    {
        byte[] bytes = new byte[length];
        Array.Fill(bytes, (byte)0xFF);
        return bytes;
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection, IcRuleCompileRequest Request) RouteExample(
        string icId, int dpLength, int tpLength, int ldcLength, int tpIcCount = 0)
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        string capacity = dpLength switch { 0x80000 => "512k", 0x100000 => "1024k", _ => "256k" };
        string layout = icId.ToLowerInvariant() + "-standard-merge-" + capacity;
        string binding = icId.ToLowerInvariant() + "-standard-merge-dp-perspective@" + layout;
        ImmutableDictionary<string, IcFactValue> facts = ImmutableDictionary<string, IcFactValue>.Empty
            .Add("dp-input", IcFactValue.Boolean(true)).Add("tp-input", IcFactValue.Boolean(true))
            .Add("dp-input.length", IcFactValue.Integer(dpLength)).Add("ic-count", IcFactValue.Integer(1));
        List<IcResolvedInput> inputs = [new IcResolvedInput("dp-input", "dp-input", dpLength), new IcResolvedInput("tp-input", "tp-input", tpLength)];
        if (ldcLength > 0)
        {
            facts = facts.Add("ldc-input", IcFactValue.Boolean(true));
            inputs.Add(new IcResolvedInput("ldc-input", "ldc-input", ldcLength));
        }
        if (tpIcCount > 0)
        {
            facts = facts.Add("tp-ic-count", IcFactValue.Integer(tpIcCount));
        }
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, icId, binding, facts));
        return (catalog, selection, new IcRuleCompileRequest([.. inputs], [], []));
    }
}
