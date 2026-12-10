// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the original formal naming inputs that V2 itself refuses during execution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets every successful formal naming route, retaining the FW1x single witness as a refusal below.</summary>
    public static TheoryData<string> NamingProposalFormalSuccessRoutes =>
        [.. CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static fixture => !G5HasV2WriteRangeRefusal(fixture)).Select(static fixture => fixture.RouteId)];

    /// <summary>Gets the four observed V2 refusals without inventing expected firmware bytes.</summary>
    public static TheoryData<string, string> NamingProposalFormalRefusalCases()
    {
        TheoryData<string, string> rows = [];
        foreach (CanonicalFormalRouteRuntimeFixture fixture in CanonicalFormalRouteRuntimeFixtureCatalog.Create())
        {
            string? issue = NamingProposalV2RefusalCode(fixture.Policy.Identity);
            if (issue is not null)
            {
                rows.Add(fixture.RouteId, issue);
            }
        }
        Assert.Equal(4, rows.Count);
        return rows;
    }

    private static string? NamingProposalV2RefusalCode(CapabilityRouteIdentity identity)
    {
        return identity.MapVariant switch
        {
            "nt51932-ctrlram-fw1x-single-full-flash" or "nt51929-ctrlram-fw1x-cascade-full-flash" =>
                "external-tool.write-range.violation",
            "nt51932-ctrlram-fw200-cascade-full-flash" =>
                CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
            _ => null,
        };
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Original refused witnesses retain exact proposals, plans and reports and publish no bundle.</summary>
        [Theory]
        [MemberData(nameof(NamingProposalFormalRefusalCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task NamingProposalFormalV2RefusalsMatchAsync(string routeId, string issueCode)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(issueCode);
            using TempWorkspace workspace = TempWorkspace.Create("naming-proposal-refusal");
            CompositionHostServices witnessHost = await Comparison.CtrlRamHostAsync(false);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.RouteId == routeId);
            // The log observed the first witness (count 1 or 2); do not infer a refusal for unexecuted counts.
            CanonicalFormalRouteRuntimeCase witness = CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, witnessHost)[0];
            Dictionary<string, string> paths = MetadataNamingPaths(witness);
            Dictionary<string, byte[]> inputs = paths.ToDictionary(static pair => pair.Key,
                static pair => IcRuleGoldenExecutionTests.ReadPath(pair.Value), StringComparer.Ordinal);
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            CapabilityRouteIdentity identity = fixture.Policy.Identity;
            string? selection = MetadataNamingSelection(v2, witness);
            ActiveSessionSnapshot expectedSession = await PrepareMetadataNamingSessionAsync(v2, identity.WorkflowId,
                identity.IcId, selection, paths);
            ActiveSessionSnapshot actualSession = await PrepareMetadataNamingSessionAsync(current, identity.WorkflowId,
                identity.IcId, MetadataNamingSelection(current, witness), paths);
            Assert.Equal(routeId, expectedSession.SelectedRouteId);
            Assert.Equal(routeId, actualSession.SelectedRouteId);
            CapabilityActionReadinessSnapshot? expectedReadiness = await MetadataNamingReadinessAsync(v2, expectedSession, selection, paths);
            CapabilityActionReadinessSnapshot? actualReadiness = await MetadataNamingReadinessAsync(current, actualSession, selection, paths);
            FakeClock clock = new(Enumerable.Repeat(new DateTimeOffset(2026, 7, 28, 20, 0, 0, TimeSpan.Zero), 32));

            (CompositionOutputBundleProposal expected, CompositionRunResult expectedBuild, CompositionOutputBundleDestinationValidation[] expectedValidations) =
                await PrepareAndExecuteNamingProposalHostAsync(v2, expectedSession, paths, expectedReadiness, clock, workspace, "v2");
            (CompositionOutputBundleProposal actual, CompositionRunResult actualBuild, CompositionOutputBundleDestinationValidation[] actualValidations) =
                await PrepareAndExecuteNamingProposalHostAsync(current, actualSession, paths, actualReadiness, clock, workspace, "ic");

            AssertNamingProposalFieldsEqual(routeId, expected, actual, expectedValidations, actualValidations);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(
                Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability).CompiledComposition.Plan,
                Assert.IsType<ResolvedCapability>(actualSession.ExactCapability).CompiledComposition.Plan, "Plan"));
            Assert.All<CompositionRunResult>([expectedBuild, actualBuild], build => AssertNamingProposalRefused(build, issueCode));
            Assert.Equal(expectedBuild.OutputBytes.ToArray(), actualBuild.OutputBytes.ToArray());
            Comparison.AssertReportProjectionEqual(JsonNode.Parse(CompositionRunReportJson.Serialize(expectedBuild))!.AsObject(),
                JsonNode.Parse(CompositionRunReportJson.Serialize(actualBuild))!.AsObject(),
                Assert.IsType<ResolvedCapability>(expectedBuild.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualBuild.ResolvedCapability), expectedBuild.OutputBytes.ToArray());
            Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("v2")));
            Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("ic")));
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
            Comparison.CapturedOutput.WriteLine($"{witness.CaseId} | V2 refusal: {issueCode}; no delivery; not Golden");
        }
    }

    private static void AssertNamingProposalRefused(CompositionRunResult build, string issueCode)
    {
        Assert.Equal(CompositionExecutionStatus.Failed, build.Status);
        Assert.False(build.Succeeded);
        Assert.Contains(build.Report.Issues, issue => issue.Code == issueCode);
        Assert.Null(build.CommittedOutputId);
        Assert.False(build.Report.Output.Committed);
        Assert.Null(build.Report.BundleDelivery);
    }
}
