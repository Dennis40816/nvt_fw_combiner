// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Closes Standard output comparison gaps with existing synthetic and canonical-derived inputs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Formal-route witnesses require complete V2 parity for unedited and paired-version requests; these are not Golden.</summary>
        [Theory]
        [InlineData("S01U", "NT51917", "nt51927-ctrlram-fw132-twochip-tp-work-212k", "2-ic", false)]
        [InlineData("S02U", "NT51917", "nt51927-ctrlram-fw132-twochip-full-flash", "2-ic", false)]
        [InlineData("S03U", "NT51917", "nt51927-ctrlram-fw140-threechip-tp-work-212k", "3-ic", false)]
        [InlineData("S04U", "NT51917", "nt51927-ctrlram-fw140-threechip-full-flash", "3-ic", false)]
        [InlineData("S05U", "NT51917", "nt51927-ctrlram-fw141-single-tp-work-212k", "1-ic", false)]
        [InlineData("S23U", "NT51926", "nt51926-ctrlram-fw141-tp-work-240k", "1-ic", false)]
        [InlineData("S29U", "NT51927", "nt51927-ctrlram-fw132-twochip-tp-work-212k", "2-ic", false)]
        [InlineData("S31U", "NT51927", "nt51927-ctrlram-fw140-threechip-tp-work-212k", "3-ic", false)]
        [InlineData("S32U", "NT51927", "nt51927-ctrlram-fw140-threechip-full-flash", "3-ic", false)]
        [InlineData("S33U", "NT51927", "nt51927-ctrlram-fw141-single-tp-work-212k", "1-ic", false)]
        [InlineData("S45U", "NT51950", "nt51950-ctrlram-fw1x-cascade-tp-work", "2-ic", false)]
        [InlineData("S01E", "NT51917", "nt51927-ctrlram-fw132-twochip-tp-work-212k", "2-ic", true)]
        [InlineData("S02E", "NT51917", "nt51927-ctrlram-fw132-twochip-full-flash", "2-ic", true)]
        [InlineData("S03E", "NT51917", "nt51927-ctrlram-fw140-threechip-tp-work-212k", "3-ic", true)]
        [InlineData("S04E", "NT51917", "nt51927-ctrlram-fw140-threechip-full-flash", "3-ic", true)]
        [InlineData("S05E", "NT51917", "nt51927-ctrlram-fw141-single-tp-work-212k", "1-ic", true)]
        [InlineData("S29E", "NT51927", "nt51927-ctrlram-fw132-twochip-tp-work-212k", "2-ic", true)]
        [InlineData("S30E", "NT51927", "nt51927-ctrlram-fw132-twochip-full-flash", "2-ic", true)]
        [InlineData("S31E", "NT51927", "nt51927-ctrlram-fw140-threechip-tp-work-212k", "3-ic", true)]
        [InlineData("S32E", "NT51927", "nt51927-ctrlram-fw140-threechip-full-flash", "3-ic", true)]
        [InlineData("S33E", "NT51927", "nt51927-ctrlram-fw141-single-tp-work-212k", "1-ic", true)]
        public async Task StandardMatrixFormalHostOutputsMatchV2(string row, string ic, string mapId, string icCountVariant, bool editVersion)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(mapId);
            ArgumentNullException.ThrowIfNull(icCountVariant);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-formal");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.Policy.Identity.IcId == ic && item.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                    item.Policy.Identity.MapVariant == mapId && item.Policy.Identity.IcCountVariant == icCountVariant);
            CanonicalFormalRouteRuntimeCase witness = Assert.Single(
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2));
            string number = Assert.IsType<string>(witness.SelectionToken);
            Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            CtrlRamFirmwareVersionDraftState? draft = editVersion ? StandardMatrixVersionPair(ic, inputs) : null;
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, ic, number, paths, inputs, draft);
            Assert.Equal(fixture.Policy.Identity, Assert.IsType<ResolvedCapability>(session.ExactCapability).Identity);
            Comparison.CapturedOutput.WriteLine($"{row} | synthetic/canonical-derived formal-route witness; not Golden | {fixture.Policy.Identity}");

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, draft, workspace);
        }

        /// <summary>Canonical-derived references require both version fields to change and retain complete V2 outputs.</summary>
        [Theory]
        [InlineData("S09E", "NT51923", "cascade", "nt51923-fw141-cascade3-auto-prj-734-20260717", 0x3C000)]
        [InlineData("S21E", "NT51926", "cascade", "nt51926-fw141-cascade2-auto-prj-597-20260717", 0x3C000)]
        [InlineData("S22E", "NT51926", "cascade", "nt51926-fw141-cascade2-auto-prj-597-20260717", 0x40000)]
        [InlineData("S23E", "NT51926", "single", "nt51926-fw141-single-auto-prj-747-20260717", 0x3C000)]
        [InlineData("S25E", "NT51926", "cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", 0x3C000)]
        [InlineData("S06E", "NT51917", "single", "nt51927-fw141-single-auto-prj-529-20260717", 0x40000)]
        [InlineData("S08E", "NT51919", "single", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000)]
        [InlineData("S10E", "NT51923", "cascade", "nt51923-fw141-cascade3-auto-prj-734-20260717", 0x40000)]
        [InlineData("S11E", "NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x3C000)]
        [InlineData("S12E", "NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x40000)]
        [InlineData("S24E", "NT51926", "single", "nt51926-fw141-single-auto-prj-747-20260717", 0x40000)]
        [InlineData("S26E", "NT51926", "cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000)]
        [InlineData("S34E", "NT51927", "single", "nt51927-fw141-single-auto-prj-529-20260717", 0x40000)]
        [InlineData("S47E", "NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x37000)]
        [InlineData("S48E", "NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x40000)]
        [InlineData("S51E", "NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x37000)]
        [InlineData("S52E", "NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000)]
        public async Task StandardMatrixVersionPairHostOutputsMatchV2(string row, string ic, string number, string caseId, int length)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-version-pair");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
            CtrlRamFirmwareVersionDraftState draft = StandardMatrixVersionPair(ic, inputs);
            Comparison.CapturedOutput.WriteLine($"{row} | canonical-derived reference with paired version edit; not Golden | {caseId} | length={length}");

            await Comparison.AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, draft, workspace);
        }

        /// <summary>Perfect cascade version edits retain the pre-existing V2 preparation refusal and produce no output.</summary>
        [Theory]
        [InlineData("S07E", "NT51919")]
        [InlineData("S41E", "NT51929")]
        public async Task StandardMatrixPerfectVersionPreExistingPreparationRefusalsMatchV2(string row, string ic)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-perfect-version");
            Dictionary<string, byte[]> inputs = Comparison.SyntheticPerfectCascadeInputs(ic, 2);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            Comparison.CapturedOutput.WriteLine($"{row} | pre-existing V2 preparation defect; no output support | synthetic Perfect cascade | count=2");

            await Comparison.AssertStandardMatrixPreparationExceptionsEqualAsync(v2, ic, "cascade_2to8", inputs, workspace, StandardMatrixVersionPair(ic, inputs));
        }

        /// <summary>Every NT51925 version-edit row retains the pre-existing V2 duplicate-patch refusal and produces no output.</summary>
        [Theory]
        [InlineData("S13E", 1, 0x30000, "cascade", 2, "nt51925-ctrlram-fw141-cascade-tp-work-192k")]
        [InlineData("S14E", 1, 0x40000, "cascade", 2, "nt51925-ctrlram-fw141-cascade-full-flash-256k")]
        [InlineData("S15E", 1, 0x30000, "single", 1, "nt51925-ctrlram-fw141-single-tp-work-192k")]
        [InlineData("S16E", 1, 0x40000, "single", 1, "nt51925-ctrlram-fw141-single-full-flash-256k")]
        [InlineData("S17E", 2, 0x30000, "cascade", 2, "nt51925-ctrlram-fw200-cascade-tp-work-192k")]
        [InlineData("S18E", 2, 0x40000, "cascade", 2, "nt51925-ctrlram-fw200-cascade-full-flash-256k")]
        [InlineData("S19E", 2, 0x30000, "single", 1, "nt51925-ctrlram-fw200-single-tp-work-192k")]
        [InlineData("S20E", 2, 0x40000, "single", 1, "nt51925-ctrlram-fw200-single-full-flash-256k")]
        public async Task StandardMatrixNt51925VersionPreExistingPreparationRefusalsMatchV2(
            string row, byte major, int capacity, string number, byte count, string mapId)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(number);
            ArgumentNullException.ThrowIfNull(mapId);
            using TempWorkspace workspace = TempWorkspace.Create("standard-matrix-nt51925-version");
            FirmwareImageMap map = Nt51925SingleIcSyntheticBuildTests.GetMap(major, capacity, number);
            Assert.Equal(mapId, map.MapId);
            Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = Nt51925SingleIcSyntheticBuildTests.CreateReference(map, major, count),
                ["replace-ctrlram-vn"] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x120, 0x5A),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, "NT51925", number, paths, inputs, null);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
            Assert.Equal(mapId, capability.Identity.MapVariant);
            Comparison.CapturedOutput.WriteLine($"{row} | pre-existing V2 preparation defect; no output support | synthetic NT51925 | {mapId} | count={count}");

            (InvalidOperationException expected, InvalidOperationException actual) =
                await Comparison.AssertStandardMatrixPreparationExceptionsEqualAsync<InvalidOperationException>(v2, "NT51925", number,
                    inputs, workspace, "Sequence contains more than one matching element", StandardMatrixVersionPair("NT51925", inputs));
            const string source = "RuntimeReferenceCompilationProof.GetFirmwareVersionBackupWriteRanges";
            Assert.Contains(source, expected.StackTrace, StringComparison.Ordinal);
            Assert.Contains(source, actual.StackTrace, StringComparison.Ordinal);
        }
    }

    private static CtrlRamFirmwareVersionDraftState StandardMatrixVersionPair(string ic, Dictionary<string, byte[]> inputs)
    {
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
            CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag(ic), out FirmwareConfigMetadata original, out _));
        return new CtrlRamFirmwareVersionDraftState(unchecked((byte)(original.FirmwareVersion + 1)),
            unchecked((byte)(original.FirmwareSubVersion + 1)));
    }
}
