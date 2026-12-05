// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Measures in-memory adoption candidates against independent full-output expectations.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>All six canonical capacities and dynamic lengths use the same operation and independent byte oracle.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000, 0x37000, 0)]
    [InlineData("NT51950", 0x80000, 0x37000, 0)]
    [InlineData("NT51950", 0x100000, 0x37000, 0)]
    [InlineData("NT51951", 0x40000, 0x37000, 0)]
    [InlineData("NT51951", 0x80000, 0x37000, 0)]
    [InlineData("NT51951", 0x100000, 0x37000, 0)]
    [InlineData("NT51950", 0x40001, 0x80000, 0)]
    [InlineData("NT51951", 0x40001, 0x80000, 0)]
    [InlineData("NT51951", 0x80000, 0x37000, 0x90000)]
    [InlineData("NT51951", 0x100000, 0x37000, 0x110000)]
    [InlineData("NT51951", 0x80000, 0x100001, 0x5D001)]
    public void StandardOverlayCandidateMatchesCompleteIndependentOracle(string icId, int dpLength, int tpLength, int ldcLength)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = RouteExample(icId, dpLength, tpLength, ldcLength);
        Dictionary<string, byte[]> inputs = request.Inputs.ToDictionary(static input => input.BindingId,
            static input => EmptyBytes(checked((int)input.Length)), StringComparer.Ordinal);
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
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(Math.Max(dpLength, Math.Max(tpLength, ldcLength)), 0xFF, windows);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, IcOverlayCandidate.Adopt(selection), request));
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, Assert.Single(compiled.Plan.OrderedOperations).Kind);
        Assert.Equal(dpLength, compiled.SourceEnvelope?.ActualSourceLength ?? dpLength);
        Assert.Equal(expected.Length, compiled.SourceEnvelope?.ActualOutputLength ?? expected.Length);
        Assert.DoesNotContain(compiled.Plan.OrderedOperations, static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor);
    }

    /// <summary>The retained LDC minimum rejects a short file even when DP already covers the output.</summary>
    [Theory]
    [InlineData(0x80000)]
    [InlineData(0x100000)]
    public void StandardOverlayCandidateRetainsLdcMinimum(int dpLength)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = RouteExample("NT51951", dpLength, 0x37000, 0x5CFFF);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, IcOverlayCandidate.Adopt(selection), request), IcFileErrorCode.InvalidField);

        Assert.Equal("ldc-input", error.Subject);
    }

    private static byte[] EmptyBytes(int length)
    {
        byte[] bytes = new byte[length];
        Array.Fill(bytes, (byte)0xFF);
        return bytes;
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection, IcRuleCompileRequest Request) RouteExample(
        string icId, int dpLength, int tpLength, int ldcLength)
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
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, icId, binding, facts));
        return (catalog, selection, new IcRuleCompileRequest([.. inputs], [], []));
    }
}
