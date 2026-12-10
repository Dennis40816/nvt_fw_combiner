// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Derives synthetic count variants from canonical references; these rows are not Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Synthetic references set FW byte 0x702B and FWConfig to the count; complete outputs, names and hashes must match.</summary>
        [Theory]
        [MemberData(nameof(CtrlRamDeclaredCascadeCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        [InlineData("NT51919", 2)]
        [InlineData("NT51929", 2)]
        [InlineData("NT51932", 2)]
        public async Task CtrlRamCascadeCountPublicHostMatchesV2(string ic, int count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-parity");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeInputs(ic, count);
            // The product sends the cascade selector token for these routes. The chip count comes from the reference firmware.
            string number = IcNumberSelectionTokens.CascadeTwoToEight;
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, number, paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
            TopologySelection topology = Assert.IsType<TopologySelection>(
                capability.CompiledComposition.V2Details.Provenance.ResolvedMap.TopologySelection);
            Assert.Equal(count, topology.ChipCount);

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, null, workspace);
        }

        /// <summary>Selecting four chips for a synthetic three-chip FW and FWConfig retains the complete host refusal.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public async Task CtrlRamCascadeCountPublicHostMismatchMatchesV2(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("ctrlram-count-mismatch");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeInputs(ic, 3);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "4", paths, inputs);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.Contains(expected.Issues, static issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
        }
    }

    private Dictionary<string, byte[]> SyntheticPerfectCascadeInputs(string ic, int count)
    {
        return SyntheticPerfectCascadeInputs(RouteIdentity(CtrlRamCascadePublication(products.Catalog, ic).RouteId), count);
    }

    private Dictionary<string, byte[]> SyntheticPerfectCascadeInputs(CapabilityRouteIdentity identity, int count)
    {
        string ic = identity.IcId;
        byte[] reference = count == 1
            ? IcRuleGoldenExecutionTests.ReadPath(CanonicalGoldenTestData.ArtifactPath(
                ExperienceIds.StandardMerge, ic, "expected-output", caseId: ic switch
                {
                    "NT51929" => "nt51929-gen-flash",
                    "NT51932" => "nt51932-gen-flash",
                    _ => throw new InvalidDataException($"No single-chip Standard Merge witness is declared for '{ic}'."),
                }))
            : CtrlRamHostInputs("nt51932-fw200-cascade3-auto-prj-525-20260718", 0x40000)
                [CompositionSlotIds.ReplaceBase];
        V2BuiltInFirmwareSource source = new();
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
            .Require().ResolvePlan(definition.Selector, count);
        if (count > 1)
        {
            LegacyCombinerDiffDlmPolicy policy = Assert.IsType<LegacyCombinerDiffDlmPolicy>(command.Profile.DiffDlmPolicy);
            int stride = checked((int)policy.TargetRecordStride);
            int originalRecords = policy.GetActiveRecordCount(reference[0x702B]);
            byte[] lastRecord = reference.AsSpan(checked((int)policy.TargetBase + ((originalRecords - 1) * stride)), stride).ToArray();
            CanonicalFormalRouteRuntimeFixtureCatalog.PlaceFirmwareConfigBackupForTopology(reference, identity, checked((byte)count));
            for (int record = originalRecords; record < policy.GetActiveRecordCount(count); record++)
            {
                lastRecord.CopyTo(reference, checked((int)policy.TargetBase + (record * stride)));
            }
        }
        else
        {
            CanonicalFormalRouteRuntimeFixtureCatalog.PlaceFirmwareConfigBackupForTopology(reference, identity, checked((byte)count));
        }
        int primaryStart = checked((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(reference.AsSpan(0x7038)));
        reference[checked(primaryStart + FirmwareConfigLayout.ChipNumberOffset)] = checked((byte)count);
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
