// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends AB bundle comparisons across admitted DP modes, formats and additional deliveries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets Common and Desay, Normal and Dummy, shared and distinct TP files, and both folder intents.</summary>
    public static TheoryData<string, string?, byte, byte, AbMergeDpMode, bool, bool> G5AbFormatBundleCases()
    {
        TheoryData<string, string?, byte, byte, AbMergeDpMode, bool, bool> rows = [];
        (string Ic, string? Topology, byte Count)[] routes =
        [
            ("NT51950", "single", 1),
            ("NT51950", "cascade", 2),
            ("NT51951", null, 2),
        ];
        byte[] formats = [0x84, 0x97];
        AbMergeDpMode[] modes = [AbMergeDpMode.Normal, AbMergeDpMode.Dummy];
        foreach ((string ic, string? topology, byte count) in routes)
        {
            foreach (byte format in formats)
            {
                foreach (AbMergeDpMode mode in modes)
                {
                    rows.Add(ic, topology, count, format, mode, false, false);
                    rows.Add(ic, topology, count, format, mode, false, true);
                    rows.Add(ic, topology, count, format, mode, true, false);
                    rows.Add(ic, topology, count, format, mode, true, true);
                }
            }
        }
        Assert.Equal(48, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Synthetic, not Golden: both hosts deliver every file and receipt identically for each admitted format/mode.</summary>
        [Theory]
        [MemberData(nameof(G5AbFormatBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5AbFormatBundlesMatchV2Async(string ic, string? topology, byte count, byte format,
            AbMergeDpMode mode, bool sameTp, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("g5-ab-format-bundle");
            Dictionary<string, string> paths = CreateG5AbFormatPaths(workspace, ic, topology, count, format, mode, sameTp);
            Dictionary<string, byte[]> inputs = paths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | {ic}/{topology}/{count}/{format:X2}/{mode} | shared TP={sameTp}");

            _ = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.AbMerge,
                DeliveryArguments(ic, topology, paths, mode, false), automatic);

            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    private static Dictionary<string, string> CreateG5AbFormatPaths(TempWorkspace workspace, string ic, string? topology,
        byte count, byte format, AbMergeDpMode mode, bool sameTp)
    {
        byte[] tpA = AbMergeFormatRuntimeTests.CreateTp(format, count);
        byte[] tpB = sameTp ? tpA : AbMergeFormatRuntimeTests.CreateTp(format == 0x97 ? (byte)0xA6 : format, count);
        string a = workspace.Write("a/tp.bin", tpA);
        string b = sameTp ? a : workspace.Write("b/tp.bin", tpB);
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpAInput] = a,
            [CompositionAddressSpaceIds.TpBInput] = b,
        };
        if (mode == AbMergeDpMode.Normal)
        {
            int dpLength = ic == "NT51950" && topology == "single" ? 0x80000 : 0x100000;
            paths.Add(CompositionAddressSpaceIds.DpAbInput, workspace.Write("dp.bin",
                CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(dpLength, 0x39)));
        }
        return paths;
    }

    /// <summary>Gets all three Perfect AB routes, both DP modes, both folder intents and optional A FlashCode delivery.</summary>
    public static TheoryData<string, AbMergeDpMode, bool, bool> G5PerfectAbBundleCases()
    {
        TheoryData<string, AbMergeDpMode, bool, bool> rows = [];
        string[] ics = ["NT51919", "NT51929", "NT51932"];
        AbMergeDpMode[] modes = [AbMergeDpMode.Normal, AbMergeDpMode.Dummy];
        foreach (string ic in ics)
        {
            foreach (AbMergeDpMode mode in modes)
            {
                rows.Add(ic, mode, false, false);
                rows.Add(ic, mode, false, true);
                rows.Add(ic, mode, true, false);
                rows.Add(ic, mode, true, true);
            }
        }
        Assert.Equal(24, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Perfect AB preserves the complete V2 bundle with and without its admitted A FlashCode export.</summary>
        [Theory]
        [MemberData(nameof(G5PerfectAbBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5PerfectAbBundlesMatchV2Async(string ic, AbMergeDpMode mode, bool includeA, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("g5-perfect-ab-bundle");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                candidate => candidate.Policy.Identity.IcId == ic && candidate.Policy.Identity.WorkflowId == ExperienceIds.AbMerge);
            CanonicalFormalRouteRuntimeCase witness = Assert.Single(
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2));
            Dictionary<string, string> paths = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => pair.Value, StringComparer.Ordinal);
            Dictionary<string, byte[]> inputs = paths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Comparison.CapturedOutput.WriteLine($"canonical-derived, not Golden | {fixture.RouteId}/{mode} | A FlashCode={includeA}");

            _ = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.AbMerge,
                DeliveryArguments(ic, null, paths, mode, includeA), automatic);

            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    private static string[] DeliveryArguments(string ic, string? topology, Dictionary<string, string> paths,
        AbMergeDpMode mode, bool includeA)
    {
        List<string> arguments = [.. DeliveryArguments(ic, topology,
            paths[CompositionAddressSpaceIds.TpAInput], paths[CompositionAddressSpaceIds.TpBInput], includeA)];
        if (mode == AbMergeDpMode.Normal)
        {
            arguments[arguments.IndexOf("--dp-mode") + 1] = "normal";
            _ = arguments.Remove("--acknowledge-non-tp-ff");
            arguments.AddRange(["--dp-ab", paths[CompositionAddressSpaceIds.DpAbInput]]);
        }
        return [.. arguments];
    }
}
