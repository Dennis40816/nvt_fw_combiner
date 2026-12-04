// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures the version-selected Standard map and textual version admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>NT51925 Standard compares both map boundaries and missing metadata through Preview and Build.</summary>
        [Theory]
        [InlineData(0, 255, 255, false)]
        [InlineData(1, 0, 0, false)]
        [InlineData(1, 0, 1, false)]
        [InlineData(1, 255, 255, false)]
        [InlineData(2, 0, 0, false)]
        [InlineData(2, 0, 1, false)]
        [InlineData(2, 0, 0, true)]
        public async Task MeasurementCommonFwStandardMapHostsMatchV2(byte major, byte minor, byte additional, bool missing)
        {
            using TempWorkspace workspace = TempWorkspace.Create("measure-standard-common-fw");
            byte[] tp = Nt51925MapClassificationTests.CreateReference(major, 0x30000);
            tp[0x2F000 + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
            tp[0x2F000 + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;
            if (missing)
            {
                tp.AsSpan(0x2FFFC, 4).Clear();
            }
            Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.TpInput] = tp,
                [CompositionAddressSpaceIds.DpInput] = CanonicalFormalRouteRuntimeFixtureCatalog.CreatePattern(0x40000, 0x37),
            };
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
            CompiledAuthoringSelectedInput[] inputs = [.. paths.Select(pair =>
                new CompiledAuthoringSelectedInput(pair.Key, pair.Value, bytes[pair.Key]))];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            CompiledAuthoringSessionPreparation expected = v2.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51925", inputs);
            CompiledAuthoringSessionPreparation actual = current.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge), "NT51925", inputs);
            Comparison.CapturedOutput.WriteLine($"synthetic: existing valid FWConfig reference/pattern builders; {major}.{minor}.{additional}; missing={missing}; not Golden");
            Assert.True(expected.Succeeded == (!missing && major >= 1),
                CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.Equal(expected.Succeeded, actual.Succeeded);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
            Assert.Equal(expected.SessionIssue, actual.SessionIssue);
            if (!expected.Succeeded)
            {
                Assert.NotEmpty(expected.Issues);
                Assert.Null(expected.Snapshot?.ExactCapability);
                Assert.Null(actual.Snapshot?.ExactCapability);
                return;
            }
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
            ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            ResolvedCapability actualCapability = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
            Assert.Equal(major < 2 ? "nt51925-standard-merge-256k" : "nt51925-standard-merge-fw2-256k",
                expectedCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Equal(expectedCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId,
                actualCapability.CompiledComposition.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
            Assert.Empty(NeutralPlanComparison.Compare(expectedCapability.CompiledComposition.Plan,
                actualCapability.CompiledComposition.Plan));
            _ = await Comparison.AssertMeasuredAcceptedRunsEqualAsync(v2, expectedSession, current, actualSession, paths, workspace);
        }
    }

    /// <summary>Enumerates missing and illegal textual versions for every IC with a postbuild declaration.</summary>
    public static TheoryData<string, string?> MeasurementInvalidCommonFwVersions()
    {
        TheoryData<string, string?> rows = [];
        string?[] versions = [null, "", "invalid", "2.0", "256.0.0", "-1.0.0"];
        foreach (string ic in BuiltInPostbuildProfileCatalog.All.Select(static profile => profile.IcId).Distinct(StringComparer.Ordinal))
        {
            foreach (string? version in versions)
            {
                rows.Add(ic, version);
            }
        }
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>Text absent from the three-byte host representation compares the complete typed source result.</summary>
        [Theory]
        [MemberData(nameof(MeasurementInvalidCommonFwVersions), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void MeasurementCommonFwTextAdmissionMatchesV2(string ic, string? version)
        {
            ArgumentNullException.ThrowIfNull(ic);
            V2BuiltInFirmwareSource v2 = new();
            BuiltInFirmwareSourceResult<TpFlashMapProfile> expected = v2.ReadTpFlashMap(ic, version);
            BuiltInFirmwareSourceResult<TpFlashMapProfile> actual = Comparison.Products.DynamicSource.ReadTpFlashMap(ic, version);

            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "TpFlashMap.Result"));
        }
    }
}
