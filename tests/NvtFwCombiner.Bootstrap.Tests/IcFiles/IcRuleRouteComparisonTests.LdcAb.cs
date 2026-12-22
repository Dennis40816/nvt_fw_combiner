// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runs the real NT51951 AB Merge 1024k plan with a synthetic LDC file against address expectations.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    // Synthetic sample: built here, never a Golden. Each 4 KiB LDC page carries its own fill byte.
    private const string LdcAbSyntheticSample = "synthetic-ldc-ab-1024k";

    // Owner map 2026-12-10, columns F and K (W/i BK & W/i LDC), half-open flash ranges.
    private static readonly ByteRange[] LdcAbWindows1Ic =
        [new(0x41000, 0x1000), new(0x43000, 0x1B000), new(0xC0000, 0x18000), new(0xDF000, 0x2000)];

    private static readonly ByteRange[] LdcAbWindows2Ic =
        [new(0x41000, 0x1D000), new(0xC0000, 0x18000), new(0xDF000, 0x2000)];

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Synthetic LDC: the TP IC count selects the AB windows; every other byte keeps the no-LDC output.</summary>
        [Theory]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(1, false)]
        [InlineData(2, false)]
        public void SyntheticLdcAbPastesOnlyTheMapWindows(int count, bool includeDp)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcAbCase(count, 0xE1000);
            Dictionary<string, byte[]> inputs = LdcAbSyntheticInputs(request, count);
            Dictionary<string, byte[]> absentInputs = new(inputs, StringComparer.Ordinal);
            _ = absentInputs.Remove("ldc-input");

            if (!includeDp)
            {
                _ = inputs.Remove("dp-ab-input");
                _ = absentInputs.Remove("dp-ab-input");
                rule = rule with { Facts = rule.Facts.Remove("dp-ab-input") };
                request = request with { Inputs = [.. request.Inputs.Where(static input => input.SlotId != "dp-ab-input")] };
            }
            IcCompiledRulePlan template = Comparison.CompareIndependentAbLdcTemplate(rule, request);
            Comparison.CapturedOutput.WriteLine($"AB LDC template | count={count} | dp={includeDp} | fingerprint={CompiledComposition.FingerprintRulePlan(template.Plan)}");
            byte[] before = ExecuteLdcAb(Comparison.CompilePublishedLdcAb(absentInputs), absentInputs);
            byte[] after = ExecuteLdcAb(Comparison.CompilePublishedLdcAb(inputs), inputs);
            Assert.Equal(0x100000, after.Length);
            GoldenAssert.AssertEqualsGolden(before.AsSpan(0xD8000, 0x7000).ToArray(), after.AsSpan(0xD8000, 0x7000).ToArray());

            ByteRange[] windows = count == 1 ? LdcAbWindows1Ic : LdcAbWindows2Ic;
            byte[] expected = [.. before];
            foreach (ByteRange window in windows)
            {
                inputs["ldc-input"].AsSpan(checked((int)window.Start), checked((int)window.Length)).CopyTo(expected.AsSpan(checked((int)window.Start)));
            }
            GoldenAssert.AssertEqualsGolden(expected, after);
            GoldenAssert.AssertEqualsGolden(before.AsSpan(0xA000, 0x2D000).ToArray(), after.AsSpan(0xA000, 0x2D000).ToArray());
            GoldenAssert.AssertEqualsGolden(before.AsSpan(0x8A000, 0x2D000).ToArray(), after.AsSpan(0x8A000, 0x2D000).ToArray());
            if (count == 1)
            {
                GoldenAssert.AssertEqualsGolden(before.AsSpan(0x42000, 0x1000).ToArray(), after.AsSpan(0x42000, 0x1000).ToArray());
            }
            IReadOnlyList<ByteRange> changed = ByteDiff.FindChangedRanges(before, after);
            Assert.Equal(windows, changed);
            Comparison.CapturedOutput.WriteLine($"{LdcAbSyntheticSample} | ic-count={count} | changed={string.Join(", ", changed.Select(static range => $"[0x{range.Start:X}, 0x{range.EndExclusive:X})"))}");
        }

        /// <summary>Synthetic LDC: a selected AB LDC one byte shorter than 0xE1000 is a typed structural refusal.</summary>
        [Fact]
        public void SyntheticLdcAbShortFileIsRefused()
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcAbCase(1, 0xE0FFF);

            IcFileError failure = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, failure.Code);
            Assert.Equal("ldc-input", failure.Subject);
        }
    }

    private (IcRuleSelection Rule, IcRuleCompileRequest Request) LdcAbCase(int count, int ldcLength)
    {
        (IcRuleCatalog catalog, IcRuleSelection seed) = EnvelopeSelection("NT51951", LdcAbLayout);
        ImmutableDictionary<string, IcFactValue> facts = seed.Facts.SetItem("ldc-input", IcFactValue.String("selected"))
            .SetItem("tp-ic-count", IcFactValue.Integer(count));
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51951", seed.Binding.Id, facts)).Value;
        IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, 0x100000);
        return (rule, request with
        {
            Inputs = [.. request.Inputs.Where(static input => input.SlotId != "ldc-input"),
                new IcResolvedInput("ldc-input", "ldc-input", ldcLength)],
        });
    }

    private static Dictionary<string, byte[]> LdcAbSyntheticInputs(IcRuleCompileRequest request, int count)
    {
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
        foreach (IcResolvedInput input in request.Inputs)
        {
            byte[] bytes = new byte[checked((int)input.Length)];
            if (input.SlotId == "ldc-input")
            {
                for (int page = 0; page < bytes.Length; page += 0x1000)
                {
                    bytes.AsSpan(page, Math.Min(0x1000, bytes.Length - page)).Fill(checked((byte)(0x80 | ((page >> 12) & 0x7F))));
                }
            }
            else
            {
                Array.Fill(bytes, input.SlotId switch
                {
                    "dp-ab-input" => (byte)0x11,
                    "tp-a-input" => (byte)0x22,
                    _ => (byte)0x44,
                });
                if (input.SlotId != "dp-ab-input")
                {
                    NvtEndFlagTestData.WriteBackup(bytes, 0x36FFC);
                    bytes[0x36017] = checked((byte)count);
                }
            }
            inputs.Add(input.BindingId, bytes);
        }
        return inputs;
    }

    private IcCompiledRulePlan CompareIndependentAbLdcTemplate(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["tp-ic-count"]));
        bool includeDp = rule.Facts.ContainsKey("dp-ab-input");
        IcCompiledRulePlan compiled = CompileLdcCase(rule, request);
        Dictionary<string, byte[]> inputs = LdcAbSyntheticInputs(request, count);
        Dictionary<string, byte[]> baselineInputs = new(inputs, StringComparer.Ordinal);
        _ = baselineInputs.Remove("ldc-input");
        (IcRuleSelection baseline, IcRuleCompileRequest baselineRequest) = LdcCase(LdcAbLayout, false, includeDp);
        byte[] expected = ExecuteLdcAb(CompileLdcCase(baseline, baselineRequest).Plan, baselineInputs);
        foreach (ByteRange range in count == 1 ? LdcAbWindows1Ic : LdcAbWindows2Ic)
        {
            inputs["ldc-input"].AsSpan(checked((int)range.Start), checked((int)range.Length)).CopyTo(expected.AsSpan(checked((int)range.Start)));
        }
        GoldenAssert.AssertEqualsGolden(expected, ExecuteLdcAb(compiled.Plan, inputs));
        return compiled;
    }

    private CompositionPlan CompilePublishedLdcAb(Dictionary<string, byte[]> inputs)
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        return compiler.CompileMapBoundPublication(identity, 0x100000, captures, [.. inputs.Keys], null, null).Require().Composition.Plan;
    }

    private static byte[] ExecuteLdcAb(CompositionPlan plan, Dictionary<string, byte[]> inputs)
    {
        // The external Combiner writes only three TP-B header words; both runs drop it the same way.
        CompositionExecutionResult result = CompositionEngine.Execute(TransportPlan(plan), new CompositionExecutionInput(inputs));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        return result.OutputBytes.ToArray();
    }
}
