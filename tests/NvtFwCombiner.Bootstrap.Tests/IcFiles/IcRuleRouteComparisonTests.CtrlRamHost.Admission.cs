// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distinguishes source wiring from missing executable authority in the unchanged publication.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>A V2-admitted mapping outside the pinned example retains complete plan and output parity.</summary>
        [Fact]
        public async Task CtrlRamPublicHostRuntimeMappingMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-mapping-admission");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-single-auto-prj-597-20260718", 0x40000);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, "NT51926", "single", paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
            IcPublishedRoute row = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, row => row.RouteId == capability.Identity.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            string actualDigest = CompiledComposition.FingerprintRulePlan(capability.CompiledComposition.Plan);

            Assert.NotEqual(declaration.V2PlanFingerprint, actualDigest);
            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", "single", inputs, null, workspace);
            Comparison.CapturedOutput.WriteLine($"{row.RouteId}: published={declaration.V2PlanFingerprint}; requested={actualDigest}");
        }

        /// <summary>A V2-admitted cascade count uses the declared binding interval and retains complete output parity.</summary>
        [Fact]
        public async Task CtrlRamPublicHostRuntimeCascadeCountMatchesV2()
        {
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-admission");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000);
            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51926", "cascade", inputs, null, workspace);
        }
    }
}
