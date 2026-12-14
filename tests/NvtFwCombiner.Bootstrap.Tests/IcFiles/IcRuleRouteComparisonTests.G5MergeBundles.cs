// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends complete bundle delivery comparisons to every retained Standard and General Merge route.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets both folder intents for all Standard Merge routes with formal runtime witnesses.</summary>
    public static TheoryData<string, int, bool> G5StandardMergeBundleCases()
    {
        TheoryData<string, int, bool> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static fixture => fixture.Policy.Identity.WorkflowId == ExperienceIds.StandardMerge))
        {
            rows.Add(fixture.RouteId, 0, false);
            rows.Add(fixture.RouteId, 0, true);
            if (fixture.Policy.Identity.IcId == "NT51928")
            {
                rows.Add(fixture.RouteId, 1, false);
                rows.Add(fixture.RouteId, 1, true);
            }
        }
        Assert.Equal(30, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Standard delivery retains each V2 map's complete bundle, including NT51928 LDC source copies.</summary>
        [Theory]
        [MemberData(nameof(G5StandardMergeBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5StandardMergeBundlesMatchV2Async(string routeId, int witnessIndex, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("g5-standard-merge-bundle");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                candidate => candidate.RouteId == routeId);
            CanonicalFormalRouteRuntimeCase witness =
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2)[witnessIndex];
            Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            string[] sources = [.. witness.SlotPaths.SelectMany<KeyValuePair<string, string>, string>(static pair =>
            [
                pair.Key switch
                {
                    CompositionAddressSpaceIds.DpInput => "--dp",
                    CompositionAddressSpaceIds.TpInput => "--tp",
                    CompositionAddressSpaceIds.LdcInput => "--ldc",
                    _ => throw new InvalidOperationException("The Standard delivery witness contains an undeclared CLI input."),
                },
                pair.Value,
            ])];
            Comparison.CapturedOutput.WriteLine($"canonical-derived, not Golden | {routeId} | automatic={automatic}");

            JsonObject report = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.StandardMerge,
                ["--profile", fixture.Policy.Identity.IcId, .. sources], automatic);

            Assert.Equal(witness.ExpectedMapId, report["MapId"]!.GetValue<string>());
            Assert.All(witness.SlotPaths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }

        /// <summary>Synthetic NT51925 FW1 and FW2 maps retain complete V2 delivery under both folder intents.</summary>
        [Theory]
        [InlineData(1, false)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        [InlineData(2, true)]
        public async Task G5Nt51925StandardMergeBundlesMatchV2Async(byte major, bool automatic)
        {
            using TempWorkspace workspace = TempWorkspace.Create("g5-nt51925-standard-bundle");
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.TpInput] = Nt51925SingleIcSyntheticBuildTests.CreateReference(
                    Nt51925SingleIcSyntheticBuildTests.GetMap(major, 0x30000, "single"), major, 1),
                [CompositionAddressSpaceIds.DpInput] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x40000, 0x37),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompiledComposition declared = Nt51925VersionSelectionTests.CompileStandard(inputs[CompositionAddressSpaceIds.TpInput]);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | NT51925 Standard FW{major} | automatic={automatic}");

            JsonObject report = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.StandardMerge,
                ["--profile", "NT51925", "--dp", paths[CompositionAddressSpaceIds.DpInput],
                    "--tp", paths[CompositionAddressSpaceIds.TpInput]], automatic);

            Assert.Equal(declared.V2Details.Provenance.ResolvedMap.ImageMap.MapId, report["MapId"]!.GetValue<string>());
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    /// <summary>Gets both folder intents for every retained General Merge route from the existing V2 policy.</summary>
    public static TheoryData<string, bool> G5GeneralMergeBundleCases()
    {
        TheoryData<string, bool> rows = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes
            .Where(static route => route.Identity.WorkflowId == ExperienceIds.GeneralMerge))
        {
            rows.Add(route.Identity.IcId, false);
            rows.Add(route.Identity.IcId, true);
        }
        Assert.Equal(20, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Synthetic General mappings retain all V2 names, copied sources, bytes and receipt fields.</summary>
        [Theory]
        [MemberData(nameof(G5GeneralMergeBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5GeneralMergeBundlesMatchV2Async(string ic, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("g5-general-merge-bundle");
            string[] options = RemainingDeliveryArguments(workspace, ExperienceIds.GeneralMerge, ic, "");
            Dictionary<string, byte[]> inputs = Directory.EnumerateFiles(workspace.Root, "*.bin", SearchOption.AllDirectories)
                .ToDictionary(static path => path, IcRuleGoldenExecutionTests.ReadPath, StringComparer.Ordinal);
            Comparison.CapturedOutput.WriteLine($"synthetic mappings, not Golden | {ic} | automatic={automatic}");

            _ = await Comparison.AssertG5WorkflowDeliveryAsync(workspace, ExperienceIds.GeneralMerge, options, automatic);

            Assert.All(inputs, pair => Assert.Equal(pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Key)));
        }
    }
}
