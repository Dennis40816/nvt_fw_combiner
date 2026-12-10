// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares public naming, confirmation, destination validation and Build with a shared local calendar.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Formal physical witnesses keep every public proposal field and complete automatic Build result.</summary>
        [Theory]
        [MemberData(nameof(NamingProposalFormalSuccessRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task NamingProposalFormalPublicHostsMatchV2Async(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("naming-proposal-formal");
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            CanonicalFormalRouteRuntimeFixture fixture = Assert.Single(CanonicalFormalRouteRuntimeFixtureCatalog.Create(),
                item => item.RouteId == routeId);

            await Comparison.CompareNamingProposalWitnessesAsync(fixture, workspace, v2, current);
        }
    }

    private async Task CompareNamingProposalWitnessesAsync(CanonicalFormalRouteRuntimeFixture fixture,
        TempWorkspace workspace, CompositionHostServices v2, CompositionHostServices current)
    {
        // Discovery while materializing witnesses must not advance either comparison host's publications.
        CompositionHostServices witnessHost = await CtrlRamHostAsync(false);
        foreach (CanonicalFormalRouteRuntimeCase witness in CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(fixture, workspace, witnessHost))
        {
            CapabilityRouteIdentity identity = fixture.Policy.Identity;
            // Only the cascade routes whose original witness V2 refuses use consistent synthetic inputs for success.
            Dictionary<string, string> paths = identity.IcCountVariant == "2-8-ic" && NamingProposalV2RefusalCode(identity) is not null
                ? CompositionExecutionTestSupport.WriteInputFiles(workspace, SyntheticPerfectCascadeInputs(
                    identity.IcId, Assert.IsType<int>(witness.ExpectedResolvedIcCount)))
                : MetadataNamingPaths(witness);
            string? selection = MetadataNamingSelection(v2, witness);
            ActiveSessionSnapshot expectedSession = await PrepareMetadataNamingSessionAsync(v2, identity.WorkflowId,
                identity.IcId, selection, paths);
            ActiveSessionSnapshot actualSession = await PrepareMetadataNamingSessionAsync(current, identity.WorkflowId,
                identity.IcId, MetadataNamingSelection(current, witness), paths);
            Assert.Equal(identity.RouteId, expectedSession.SelectedRouteId);
            Assert.Equal(identity.RouteId, actualSession.SelectedRouteId);
            CapabilityActionReadinessSnapshot? expectedReadiness = await MetadataNamingReadinessAsync(v2, expectedSession, selection, paths);
            CapabilityActionReadinessSnapshot? actualReadiness = await MetadataNamingReadinessAsync(current, actualSession, selection, paths);
            output.WriteLine($"{witness.CaseId} | formal/synthetic naming witness; runtime parity only, not Golden");
            using TempWorkspace outputs = TempWorkspace.Create("naming-proposal-output");

            await CompareNamingProposalAndBuildAsync(v2, expectedSession, current, actualSession, paths,
                outputs, expectedReadiness, actualReadiness);
        }
    }

    private async Task CompareNamingProposalAndBuildAsync(CompositionHostServices v2, ActiveSessionSnapshot expectedSession,
        CompositionHostServices current, ActiveSessionSnapshot actualSession, Dictionary<string, string> paths,
        TempWorkspace workspace, CapabilityActionReadinessSnapshot? expectedReadiness, CapabilityActionReadinessSnapshot? actualReadiness)
    {
        // UTC is still July 28 while the injected local date is July 29. Both graphs consume this same clock.
        DateTimeOffset instant = new(2026, 7, 28, 20, 0, 0, TimeSpan.Zero);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("naming-test-plus-eight", TimeSpan.FromHours(8), "Test +08", "Test +08");
        FakeClock clock = new(Enumerable.Repeat(instant, 32), zone);
        (CompositionOutputBundleProposal expected, CompositionRunResult expectedBuild, CompositionOutputBundleDestinationValidation[] expectedValidations) =
            await ExecuteNamingProposalHostAsync(v2, expectedSession, paths, expectedReadiness, clock, workspace, "v2");
        (CompositionOutputBundleProposal actual, CompositionRunResult actualBuild, CompositionOutputBundleDestinationValidation[] actualValidations) =
            await ExecuteNamingProposalHostAsync(current, actualSession, paths, actualReadiness, clock, workspace, "ic");

        AssertNamingProposalFieldsEqual(expectedSession.SelectedRouteId, expected, actual, expectedValidations, actualValidations);
        // Each entire prepared naming summary was matched to its own Build below. The existing report owner
        // then compares all fields across sources, retaining only its already-declared provenance normalization.
        AssertCtrlRamHostOutputsEqual(expectedBuild, actualBuild);
        JsonObject expectedReport = JsonNode.Parse(CompositionRunReportJson.Serialize(expectedBuild))!.AsObject();
        JsonObject actualReport = JsonNode.Parse(CompositionRunReportJson.Serialize(actualBuild))!.AsObject();
        AssertReportProjectionEqual(expectedReport, actualReport,
            Assert.IsType<ResolvedCapability>(expectedBuild.ResolvedCapability), Assert.IsType<ResolvedCapability>(actualBuild.ResolvedCapability));
        AssertDeliveredBundlesEqual(expectedReport, actualReport);
        Assert.Equal(instant, expectedBuild.Report.StartedAtUtc);
        Assert.Equal(instant, actualBuild.Report.StartedAtUtc);
    }

    private static void AssertNamingProposalFieldsEqual(string? routeId, CompositionOutputBundleProposal expected,
        CompositionOutputBundleProposal actual, CompositionOutputBundleDestinationValidation[] expectedValidations,
        CompositionOutputBundleDestinationValidation[] actualValidations)
    {
        // Only the exact owner-decided overlay length differences of the named route may remain.
        List<PlanDifference> proposal = IcContractStructuralComparer.AllDifferences(
            new { expected.FolderName, expected.ResolvedAtUtc, expected.Sources, expected.Confirmation },
            new { actual.FolderName, actual.ResolvedAtUtc, actual.Sources, actual.Confirmation }, "Proposal");
        string key = NamingProposalKey(routeId ?? string.Empty);
        Assert.True(MatchesExpectedDifferences(key, [.. proposal]), key + " | " + string.Join("; ", proposal));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedValidations, actualValidations, "DestinationValidation"));
        CompositionOutputPreparation left = expected.OutputPreparation;
        CompositionOutputPreparation right = actual.OutputPreparation;
        Assert.Empty(IcContractStructuralComparer.AllDifferences(
            new { left.OutputName.FileName, left.OutputName.CanUseAutomaticName, left.OutputName.Issues, left.OutputName.IssueCauses, left.AdditionalDeliveries },
            new { right.OutputName.FileName, right.OutputName.CanUseAutomaticName, right.OutputName.Issues, right.OutputName.IssueCauses, right.AdditionalDeliveries }, "Preparation"));
    }
}
