// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Uses synthetic count variants of an official reference template; counts 3–8 have no canonical Golden.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Synthetic references set FW byte 0x702B and FWConfig to the count; complete outputs, names and hashes must match.</summary>
    [Theory]
    [MemberData(nameof(CtrlRamDeclaredCascadeCounts))]
    [InlineData("NT51919", 2)]
    [InlineData("NT51929", 2)]
    [InlineData("NT51932", 2)]
    public async Task CtrlRamCascadeCountPublicHostMatchesV2(string ic, int count)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-parity");
        Dictionary<string, byte[]> inputs = SyntheticPerfectCascadeInputs(ic, count);
        // The product sends the cascade selector token for these routes. The chip count comes from the reference firmware.
        string number = IcNumberSelectionTokens.CascadeTwoToEight;
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, number, paths, inputs, null);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
        TopologySelection topology = Assert.IsType<TopologySelection>(
            capability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection);
        Assert.Equal(count, topology.ChipCount);

        await AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, null, workspace);
    }

    /// <summary>Selecting four chips for a synthetic three-chip FW and FWConfig retains the complete host refusal.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public async Task CtrlRamCascadeCountPublicHostMismatchMatchesV2(string ic)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-mismatch");
        Dictionary<string, byte[]> inputs = SyntheticPerfectCascadeInputs(ic, 3);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.Contains(expected.Issues, static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
    }

    private Dictionary<string, byte[]> SyntheticPerfectCascadeInputs(string ic, int count)
    {
        CapabilityRouteIdentity identity = RouteIdentity(CtrlRamCascadePublication(products.Catalog, ic).RouteId);
        byte[] reference = CanonicalFormalRouteRuntimeFixtureCatalog.ReadCtrlRamCanonicalBase(identity, count).Bytes;
        CanonicalFormalRouteRuntimeFixtureCatalog.PlaceFirmwareConfigBackupForTopology(reference, identity, checked((byte)count));
        V2BuiltInFirmwareSource source = new();
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
            .Require().ResolvePlan(definition.Selector, count);
        FirmwareRegion primary = Assert.Single(definition.Map.Regions, static region => region.RegionId == "fw-config-source");
        reference[checked((int)primary.Range.Start + FirmwareConfigLayout.ChipNumberOffset)] = checked((byte)count);
        reference[0x702B] = checked((byte)count);
        Assert.True(BuiltInTpFlashMapCatalog.TrySelect(ic, command.Profile.EffectiveCommonFwVersion.ToString(),
            out TpFlashMapProfile? flashMap, out string? issue), issue);
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal) { [CompositionSlotIds.ReplaceBase] = reference };
        foreach (TpCtrlRamPostbuildSource replacement in BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(flashMap, command))
        {
            inputs.Add(DynamicCtrlRamReplacementIds.Create(replacement.SourceId),
                CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(checked((int)replacement.RequiredLength), 0x5A));
        }
        return inputs;
    }
}
