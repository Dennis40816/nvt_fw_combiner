// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures distinct source-length and preservation rules outside fixed Golden recipes.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Legal subsets compare complete output; invalid source lengths compare complete typed refusals.</summary>
        [Theory]
        [InlineData("NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "single", 1, "NORMAL", "one", true)]
        [InlineData("NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "single", 1, "MP", "long", true)]
        [InlineData("NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "single", 1, "NORMAL,MP", "exact", true)]
        [InlineData("NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "single", 1, "NORMAL", "empty", false)]
        [InlineData("NT51927", "nt51927-ctrlram-fw132-twochip-full-flash", "2", 2, "NF", "short", false)]
        [InlineData("NT51927", "nt51927-ctrlram-fw132-twochip-full-flash", "2", 2, "NF", "exact", true)]
        [InlineData("NT51929", "nt51929-ctrlram-fw1x-cascade-full-flash", "cascade_2to8", 2, "NORMAL", "exact", true)]
        [InlineData("NT51929", "nt51929-ctrlram-fw1x-cascade-full-flash", "cascade_2to8", 2, "DIFF", "exact", true)]
        [InlineData("NT51929", "nt51929-ctrlram-fw1x-cascade-full-flash", "cascade_2to8", 2, "NORMAL,DIFF", "long", true)]
        [InlineData("NT51929", "nt51929-ctrlram-fw1x-cascade-full-flash", "cascade_2to8", 2, "DIFF", "short", false)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", "cascade", 2, "NORMAL", "exact", true)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", "cascade", 2, "DIFF", "exact", true)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", "cascade", 2, "NORMAL,DIFF", "long", true)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", "cascade", 2, "DIFF", "short", false)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash", "cascade", 2, "DIFF", "long", true)]
        public async Task MeasurementCtrlRamSourceSubsetHostsMatchV2(string ic, string map, string number, int count,
            string families, string lengthKind, bool expectedSuccess)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(map);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(families);
            ArgumentNullException.ThrowIfNull(lengthKind);
            using TempWorkspace workspace = TempWorkspace.Create("measure-ctrlram-source-subset");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.Policy.Identity.IcId == ic && item.Policy.Identity.MapVariant == map &&
                    item.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                    item.Policy.Identity.IcCountVariant == (count == 1 ? "1-ic" : ic == "NT51929" ? "2-8-ic" : "2-ic"));
            CanonicalFormalRouteRuntimeCase witness = Assert.Single(
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2),
                item => item.ExpectedFirmwareConfigChipCount == count);
            byte[] reference = ic == "NT51929"
                ? Comparison.SyntheticPerfectCascadeInputs(ic, count)[CompositionSlotIds.ReplaceBase]
                : IcRuleGoldenExecutionTests.ReadPath(witness.SlotPaths[CompositionSlotIds.ReplaceBase]);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(
                Comparison.Products.FindCtrlRamDefinition(fixture.Policy.Identity));
            V2BuiltInFirmwareSource source = new();
            LegacyCombinerPostbuildCommandPlan command = source.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
                .Require().ResolvePlan(definition.Selector, count);
            TpFlashMapProfile flashMap = source.ReadTpFlashMap(ic, command.Profile.EffectiveCommonFwVersion.ToString()).Require();
            string[] selectedFamilies = families.Split(',');
            TpCtrlRamPostbuildSource[] selected = [.. BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(flashMap, command)
                .Where(item => selectedFamilies.Contains(DynamicCtrlRamReplacementIds.GetRegionFamilyToken(item.SourceId), StringComparer.Ordinal))];
            Assert.All(selectedFamilies, family => Assert.Contains(selected,
                item => DynamicCtrlRamReplacementIds.GetRegionFamilyToken(item.SourceId) == family));
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal) { [CompositionSlotIds.ReplaceBase] = reference };
            foreach (TpCtrlRamPostbuildSource replacement in selected)
            {
                int required = checked((int)replacement.RequiredLength);
                int length = lengthKind switch
                {
                    "one" => 1,
                    "short" => required - 1,
                    "long" => required + 0x101,
                    "empty" => 0,
                    _ => required,
                };
                inputs.Add(DynamicCtrlRamReplacementIds.Create(replacement.SourceId),
                    CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(length, 0x59));
            }
            IReadOnlyList<MemoryLayoutPreservationDetail> preservation = command.Profile.DiffDlmPolicy is { } policy && policy.AppliesTo(count)
                ? policy.GetPreservationDetails(count) : [];
            foreach (MemoryLayoutPreservationDetail detail in preservation)
            {
                reference.AsSpan(checked((int)detail.ResolvedRange.Start), checked((int)detail.ResolvedRange.Length)).Fill(0xA3);
            }
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CtrlRamAuthoringSessionPreparation prepared = v2.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs);
            Assert.True(expectedSuccess == prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
            Comparison.CapturedOutput.WriteLine($"synthetic: existing formal-route/pattern builders; {families}; {lengthKind}; not Golden");

            _ = await Comparison.AssertMeasuredCtrlRamOutcomeAsync(ic, number, inputs, workspace);

            if (expectedSuccess)
            {
                byte[] actual = IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("ic/result.bin"));
                Assert.All(preservation, detail => Assert.Equal(
                    reference.AsSpan(checked((int)detail.ResolvedRange.Start), checked((int)detail.ResolvedRange.Length)).ToArray(),
                    actual.AsSpan(checked((int)detail.ResolvedRange.Start), checked((int)detail.ResolvedRange.Length)).ToArray()));
            }
        }
    }
}
