// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank-local map, topology and attribution without changing output bytes.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Selected and preserved banks retain the same canonical focus facts as V2.</summary>
        [Theory]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.A)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.B)]
        [InlineData("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.A)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.B)]
        [InlineData("NT51950", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.A)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.B)]
        [InlineData("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.A)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.B)]
        [InlineData("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51919", "single", "nt51929-fw200-single-auto-prj-594-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51929", "single", "nt51929-fw200-single-auto-prj-594-20260717", AbCtrlRamBankSelection.Both)]
        [InlineData("NT51932", "cascade_2to8", "nt51932-fw200-cascade3-auto-prj-525-20260718", AbCtrlRamBankSelection.Both)]
        public async Task BankDisplayRetainsResolvedMapAndMatchesV2Async(string ic, string number, string caseId, AbCtrlRamBankSelection banks)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("bank-display-source-comparison");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            Dictionary<string, byte[]> inputs = Comparison.AbCtrlRamHostInputs(ic, number, caseId);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            ActiveSessionSnapshot expectedSession = PrepareCtrlRamHost(v2, ic, number, paths, inputs, new AbCtrlRamDraftState(banks));
            ActiveSessionSnapshot actualSession = PrepareCtrlRamHost(current, ic, number, paths, inputs, new AbCtrlRamDraftState(banks));
            IReadOnlyList<CtrlRamRegion> regions = v2.CtrlRamAuthoring.GetDiscoveryDisplay(ic, number).Regions;

            MemoryLayoutSnapshot expected = ProjectBankDisplay(expectedSession, regions);
            MemoryLayoutSnapshot actual = ProjectBankDisplay(actualSession, regions);

            Assert.Equal(expected.Banks, actual.Banks);
            Assert.Null(IcContractStructuralComparer.FirstDifference(expected.SectionLocators, actual.SectionLocators, "Sections"));
            Assert.Equal(expected.CanViewIndividualBanks, actual.CanViewIndividualBanks);
            Assert.Equal(expected.BeforeSegments.Select(BankDisplayFacts), actual.BeforeSegments.Select(BankDisplayFacts));
            Assert.Equal(expected.AfterSegments.Select(BankDisplayFacts), actual.AfterSegments.Select(BankDisplayFacts));
            Assert.Contains(actual.AfterSegments, static segment => segment.BankRegion is not null);
            IReferenceBankCompilationContext context = actualSession.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference!;
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap local = context.Banks[0].LocalComposition.V2Details.Provenance.ResolvedMap;
            Assert.All(actual.AfterSegments.Where(static segment => segment.BankRegion is not null), segment =>
            {
                MemoryLayoutBankRegion attribution = Assert.IsType<MemoryLayoutBankRegion>(segment.BankRegion);
                Assert.Same(local, attribution.LocalMap);
                Assert.Same(local.ImageMap.Geometry, attribution.LocalGeometry);
                Assert.Contains(local.ImageMap.Regions, candidate => ReferenceEquals(candidate, attribution.LocalRegion));
                Assert.True(attribution.Bank.Range.Contains(attribution.Range));
            });
        }
    }

    private static MemoryLayoutSnapshot ProjectBankDisplay(ActiveSessionSnapshot session, IReadOnlyList<CtrlRamRegion> regions)
    {
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        return MemoryLayoutProjector.Project(capability, session, capability.CompiledComposition, regions);
    }

    private static (string AddressSpaceId, ByteRange Range, MemoryContentRole ContentRole,
        MemoryWorkflowDisposition Disposition, ReplaceRegionGroup RegionGroup, CtrlRamRegionRole CtrlRamRegionRole,
        MemoryFocusState Focus, MemoryLayoutBankLocator? Bank, ByteRange? BankRange, FirmwareRegion? LocalRegion,
        string? MapId, string? MemberId, TopologySelection? TopologySelection) BankDisplayFacts(MemoryLayoutSegment segment)
    {
        MemoryLayoutBankRegion? bank = segment.BankRegion;
        return (segment.AddressSpaceId, segment.Range, segment.ContentRole, segment.Disposition, segment.RegionGroup,
            segment.CtrlRamRegionRole, segment.Focus, bank?.Bank, bank?.Range, bank?.LocalRegion,
            bank?.LocalMap.ImageMap.MapId, bank?.LocalMap.MemberId, bank?.LocalMap.TopologySelection);
    }
}
