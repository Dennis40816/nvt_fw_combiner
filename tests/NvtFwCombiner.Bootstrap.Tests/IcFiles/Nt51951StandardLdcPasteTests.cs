// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises real Standard plans against independent primary-window expectations.</summary>
public sealed class Nt51951StandardLdcPasteTests(IcRuleComparisonProducts products, ITestOutputHelper output)
{
    /// <summary>TP metadata selects same-address primary pastes; all other DP and TP bytes survive.</summary>
    [Theory]
    [InlineData(0x80000, 1)]
    [InlineData(0x100000, 1)]
    [InlineData(0x80000, 2)]
    [InlineData(0x100000, 2)]
    public void ObservedTpCountSelectsOnlyPrimaryWindows(int capacity, byte count)
    {
        Dictionary<string, byte[]> inputs = Inputs(capacity, count);
        AssertPrimaryOutputs(inputs, count, "synthetic");
    }

    /// <summary>Owner-provided TP counts choose the same primary windows with a synthetic LDC.</summary>
    [Theory]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "dp-input", "tp-input", 1)]
    [InlineData("nt51951-fw200-cascade2-auto-prj-599-20260731", "initial-code-input", "tp-firmware-input", 2)]
    public void OwnerInputsWithSyntheticLdcKeepOnlyPrimaryChanges(string caseId, string dpId, string tpId, byte count)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        ArgumentNullException.ThrowIfNull(dpId);
        ArgumentNullException.ThrowIfNull(tpId);
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace, caseId);
        byte[] dp = V2StandardMergeGoldenTestSupport.ReadManifestFile(CanonicalGoldenTestData.Artifact(golden, dpId));
        byte[] tp = V2StandardMergeGoldenTestSupport.ReadManifestFile(CanonicalGoldenTestData.Artifact(golden, tpId));
        byte[] ldc = [.. dp.Select(static value => (byte)(value ^ 0xFF))];
        AssertPrimaryOutputs(new(StringComparer.Ordinal) { ["dp-input"] = dp, ["tp-input"] = tp, ["ldc-input"] = ldc }, count, caseId);
    }

    private void AssertPrimaryOutputs(Dictionary<string, byte[]> inputs, byte count, string label)
    {
        int capacity = inputs["dp-input"].Length;
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CapabilityRouteIdentity identity = Identity(capacity);
        FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        CanonicalCompiledRoute baseline = compiler.CompileMapBoundPublication(identity, capacity, captures[..2],
            ["dp-input", "tp-input"], null, null).Require();
        CanonicalCompiledRoute selected = compiler.CompileMapBoundPublication(identity, capacity, captures,
            ["dp-input", "tp-input", "ldc-input"], null, null).Require();
        Dictionary<string, byte[]> baselineInputs = new(inputs, StringComparer.Ordinal);
        _ = baselineInputs.Remove("ldc-input");
        CompositionExecutionResult before = CompositionEngine.Execute(baseline.Composition.Plan, new CompositionExecutionInput(baselineInputs));
        CompositionExecutionResult after = CompositionEngine.Execute(selected.Composition.Plan, new CompositionExecutionInput(inputs));
        Assert.Empty(ExclusiveMergeByteOracle.Evaluate(Math.Max(capacity, inputs["ldc-input"].Length), 0xFF,
            [(inputs["dp-input"], 0, 0, capacity), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000),
                (inputs["ldc-input"], 0, 0, inputs["ldc-input"].Length)]));
        byte[] expected = [.. inputs["dp-input"]];
        inputs["tp-input"].AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        byte[] baselineExpected = [.. expected];
        IcRuleRouteComparisonTests.CopyExpectedLdcPrimary(expected, inputs["ldc-input"], count);

        Assert.Equal(CompositionExecutionStatus.Succeeded, before.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, after.Status);
        Assert.Equal(baselineExpected, before.OutputBytes.ToArray());
        Assert.Equal(expected, after.OutputBytes.ToArray());
        Assert.Equal(inputs["tp-input"].AsSpan(0xA000, 0x2D000).ToArray(), after.OutputBytes.Span.Slice(0xA000, 0x2D000).ToArray());
        Assert.Equal(inputs["dp-input"].AsSpan(0x37000, 0x1000).ToArray(), after.OutputBytes.Span.Slice(0x37000, 0x1000).ToArray());
        Assert.Equal(inputs["dp-input"].AsSpan(0x5E000).ToArray(), after.OutputBytes.Span[0x5E000..].ToArray());
        IReadOnlyList<ByteRange> expectedChanges = ByteDiff.FindChangedRanges(baselineExpected, expected);
        Assert.Equal(expectedChanges, ByteDiff.FindChangedRanges(before.OutputBytes.Span, after.OutputBytes.Span));
        // Owner decision 2026-12-15: DP base copy, TP replace, then only the primary LDC windows replace on top.
        Assert.Equal(count == 1 ? 4 : 3, selected.Composition.Plan.OrderedOperations.Count);
        Assert.Equal(["copy-dp-container", "overlay-tp"], selected.Composition.Plan.OrderedOperations.Take(2).Select(static operation => operation.OperationId));
        Assert.DoesNotContain(selected.Composition.Plan.OrderedOperations.Take(2), static operation => operation.SourceSpaceId == "ldc-input");
        output.WriteLine($"LDC evidence | source={label} | capacity=0x{capacity:X} | count={count} | before={CanonicalSha256.Compute(before.OutputBytes.Span)} | after={CanonicalSha256.Compute(after.OutputBytes.Span)} | changed={string.Join(", ", expectedChanges.Select(static range => $"[0x{range.Start:X}, 0x{range.EndExclusive:X})"))} | bytes={expectedChanges.Sum(static range => range.Length)}");
    }

    /// <summary>A selected LDC requires readable supported TP metadata and complete source coverage.</summary>
    [Theory]
    [InlineData(false, 1, 0x5E000, "STANDARD_LDC_TP_IC_COUNT_UNREADABLE")]
    [InlineData(true, 1, 0x5DFFF, CompositionIssueCodes.InputSourceViewIncomplete)]
    public void InvalidSelectedLdcReturnsTypedRefusal(bool readable, byte count, int ldcLength, string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        Dictionary<string, byte[]> inputs = Inputs(0x80000, count);
        if (!readable)
        {
            inputs["tp-input"].AsSpan(0x36FFC, 4).Clear();
        }
        inputs["ldc-input"] = inputs["ldc-input"][..ldcLength];
        FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(Identity(0x80000),
            0x80000, captures, ["dp-input", "tp-input", "ldc-input"], null, null);

        _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result);
        Assert.Contains(result.GetIssues(), issue => issue.Code == code);
    }

    /// <summary>
    /// 256k keeps the 1.2.1 whole-file LDC exclusive step: no TP IC count gate, output extends to the LDC length,
    /// and every byte equals the independent exclusive-merge oracle. Without LDC the output stays DP plus TP.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map256kKeepsTheWholeFileLdcExclusiveMerge(bool readableTpCount)
    {
        Dictionary<string, byte[]> inputs = Inputs(0x40000, 1);
        inputs["dp-input"].AsSpan(0xA000, 0x2D000).Fill(0xFF);
        if (!readableTpCount)
        {
            inputs["tp-input"].AsSpan(0x36FFC, 4).Clear();
        }
        byte[] ldc = new byte[0x5D000];
        Array.Fill(ldc, (byte)0xFF);
        ldc.AsSpan(0x40000).Fill(0x33);
        ldc[0x41000] = 0x61;
        ldc[0x100] = 0x11;
        inputs["ldc-input"] = ldc;
        FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", "nt51951-standard-merge-256k");
        CanonicalCompiledRoute baseline = compiler.CompileMapBoundPublication(identity, 0x40000, captures[..2],
            ["dp-input", "tp-input"], null, null).Require();
        CanonicalCompiledRoute selected = compiler.CompileMapBoundPublication(identity, 0x40000, captures,
            ["dp-input", "tp-input", "ldc-input"], null, null).Require();
        Dictionary<string, byte[]> baselineInputs = new(inputs, StringComparer.Ordinal);
        _ = baselineInputs.Remove("ldc-input");

        CompositionExecutionResult before = CompositionEngine.Execute(baseline.Composition.Plan, new CompositionExecutionInput(baselineInputs));
        CompositionExecutionResult after = CompositionEngine.Execute(selected.Composition.Plan, new CompositionExecutionInput(inputs));

        byte[] baselineExpected = [.. inputs["dp-input"]];
        inputs["tp-input"].AsSpan(0xA000, 0x2D000).CopyTo(baselineExpected.AsSpan(0xA000));
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(0x5D000, 0xFF,
            [(inputs["dp-input"], 0, 0, 0x40000), (inputs["tp-input"], 0xA000, 0xA000, 0x2D000), (ldc, 0, 0, ldc.Length)]);
        Assert.Equal(CompositionExecutionStatus.Succeeded, before.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, after.Status);
        Assert.Equal(baselineExpected, before.OutputBytes.ToArray());
        Assert.Equal(0x5D000, expected.Length);
        Assert.Equal(expected, after.OutputBytes.ToArray());
        Assert.Equal(baselineExpected, after.OutputBytes.Span[..0x40000].ToArray());
        Assert.Equal(ldc.AsSpan(0x40000).ToArray(), after.OutputBytes.Span[0x40000..].ToArray());
        CompositionOperation overlay = Assert.Single(selected.Composition.Plan.OrderedOperations);
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, overlay.Kind);
        Assert.Equal(new ByteRange(0, 0x5D000), Assert.Single(overlay.ExclusiveMergeSlots,
            static slot => slot.SlotId == "ldc-input").SourceWindow);
        output.WriteLine($"LDC evidence | source=synthetic | capacity=0x40000 | whole-file exclusive | before={CanonicalSha256.Compute(before.OutputBytes.Span)} | after={CanonicalSha256.Compute(after.OutputBytes.Span)}");
    }

    /// <summary>The preservation owner accepts optional bounded copies and rejects an unguarded or preserved-byte writer.</summary>
    [Theory]
    [InlineData("valid")]
    [InlineData("missing-present")]
    [InlineData("preserved-byte")]
    public void OptionalCopyPreservationUsesTheExistingProof(string fault)
    {
        ArgumentNullException.ThrowIfNull(fault);
        IcRuleCatalog catalog = products.Catalog;
        IcFacts ic = catalog.Ics["ic/nt51951.yaml"];
        IcRuleBinding binding = ic.Bindings["nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k"];
        IcPlanBinding link = binding.Plans[0];
        IcLayout layout = ic.Layouts[link.LayoutId];
        IcRule rule = catalog.Rules[binding.RuleId];
        IcRulePlan plan = rule.Plans[link.PlanId];
        IcStep copy = plan.Steps[2];
        if (fault == "missing-present")
        {
            plan = plan with { Steps = plan.Steps.SetItem(2, copy with { When = new IcWhen([copy.When.Conditions[1]]) }) };
            rule = rule with { Plans = rule.Plans.SetItem(plan.Id, plan) };
        }
        if (fault == "preserved-byte")
        {
            IcAddressedRange location = new("output-image", new ByteRange(0x41000, 1));
            link = link with { Integrity = [link.Integrity[0] with { ReadLocations = [location] }] };
            layout = layout with { Integrity = [.. layout.Integrity.Select(item => item.Id == "header-crc" ? item with { ReadLocations = [location] } : item)] };
        }
        if (fault == "valid")
        {
            IcLayout effective = IcRuleBinder.IntegrityLayout(layout, link, rule, ic, catalog.Invocations);
            Assert.Equal("preserve", Assert.Single(effective.Integrity, static item => item.Id == "header-crc").Kind);
        }
        else
        {
            IcBindingException error = Assert.Throws<IcBindingException>(() =>
                IcRuleBinder.IntegrityLayout(layout, link, rule, ic, catalog.Invocations));
            Assert.Equal("integrity.header-crc", error.Error.Subject);
        }
    }

    private static CapabilityRouteIdentity Identity(int capacity)
    {
        return new("NT51951", ExperienceIds.StandardMerge, "selector-free",
            capacity == 0x80000 ? "nt51951-standard-merge-512k" : "nt51951-standard-merge-1024k");
    }

    internal static Dictionary<string, byte[]> Inputs(int capacity, byte count)
    {
        byte[] dp = new byte[capacity];
        Array.Fill(dp, (byte)0x11);
        byte[] tp = new byte[0x37000];
        Array.Fill(tp, (byte)0x22);
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36017] = count;
        byte[] ldc = new byte[0x100000];
        Array.Fill(ldc, (byte)0x33);
        ldc[0x41000] = 0x61;
        ldc[0x43000] = 0x71;
        return new(StringComparer.Ordinal) { ["dp-input"] = dp, ["tp-input"] = tp, ["ldc-input"] = ldc };
    }

}
