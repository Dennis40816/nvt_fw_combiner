// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures NT51928 CtrlRAM execution with synthetic witnesses, not Golden evidence.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates every NT51928 CtrlRAM map with unchanged and edited firmware versions.</summary>
    public static TheoryData<string, bool> Nt51928CtrlRamHostCases()
    {
        TheoryData<string, bool> rows = [];
        string[] maps =
        [
            "nt51928-ctrlram-fw141-single-full-flash",
            "nt51928-ctrlram-fw141-single-tp-work-212k",
            "nt51928-ctrlram-fw132-twochip-full-flash",
            "nt51928-ctrlram-fw132-twochip-tp-work-212k",
            "nt51928-ctrlram-fw140-threechip-full-flash",
            "nt51928-ctrlram-fw140-threechip-tp-work-212k",
        ];
        foreach (string map in maps)
        {
            rows.Add(map, false);
            rows.Add(map, true);
        }
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Synthetic, not Golden: Preview and Build retain complete bytes, names, hashes and report facts.</summary>
        [Theory]
        [MemberData(nameof(Nt51928CtrlRamHostCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task Nt51928CtrlRamPublicHostsMatchV2Async(string map, bool editVersion)
        {
            ArgumentNullException.ThrowIfNull(map);
            using TempWorkspace workspace = TempWorkspace.Create("nt51928-ctrlram-host-parity");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.Policy.Identity.IcId == "NT51928" &&
                    item.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && item.Policy.Identity.MapVariant == map);
            CanonicalFormalRouteRuntimeCase witness = Assert.Single(
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, v2));
            string number = Assert.IsType<string>(witness.SelectionToken);
            Dictionary<string, byte[]> inputs = witness.SlotPaths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
                out FirmwareConfigMetadata original));
            CtrlRamFirmwareVersionDraftState? draft = editVersion
                ? new(unchecked((byte)(original.FirmwareVersion + 1)), unchecked((byte)(original.FirmwareSubVersion + 1)))
                : null;
            Comparison.CapturedOutput.WriteLine($"synthetic: existing formal-route witness; map={map}; selector={number}; edit={editVersion}; not Golden");

            ActiveSessionSnapshot expectedSession = PrepareCtrlRamHost(v2, "NT51928", number, paths, inputs, draft);
            ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            Assert.Equal(fixture.Policy.Identity, expectedCapability.Identity);

            await Comparison.AssertCtrlRamHostRunsEqualAsync("NT51928", number, inputs, draft, workspace);
            byte[] expectedBytes = IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("v2/result.bin"));
            byte[] actualBytes = IcRuleGoldenExecutionTests.ReadPath(workspace.PathFor("ic/result.bin"));
            Assert.Equal(expectedBytes, actualBytes);
            Assert.Equal(IcRuleComparisonProducts.HashBytes(expectedBytes), IcRuleComparisonProducts.HashBytes(actualBytes));
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(actualBytes, out FirmwareConfigMetadata metadata));
            Assert.True(metadata.IsFirmwareVersionBarValid);
            Assert.Equal(draft?.FirmwareVersion ?? original.FirmwareVersion, metadata.FirmwareVersion);
            Assert.Equal(draft?.FirmwareSubVersion ?? original.FirmwareSubVersion, metadata.FirmwareSubVersion);
            byte[] reference = inputs[CompositionSlotIds.ReplaceBase];
            Assert.Equal(reference.Length, actualBytes.Length);
            // Output-image address space: the non-TP tail [0x34800, reference.Length) must remain immutable.
            Assert.Equal(reference.AsSpan(0x34800).ToArray(), actualBytes.AsSpan(0x34800).ToArray());
            Assert.All(witness.SlotPaths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }
}
