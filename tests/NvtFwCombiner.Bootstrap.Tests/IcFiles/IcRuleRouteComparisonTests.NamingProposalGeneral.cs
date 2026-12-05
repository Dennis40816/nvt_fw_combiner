// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares General Merge public naming against V2 for the existing route and fill matrix.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>All ten General Merge ICs retain complete naming, confirmation, validation and Build for each existing fill row.</summary>
        [Theory]
        [MemberData(nameof(GeneralMergeFillCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task NamingProposalGeneralPublicHostsMatchV2Async(string routeId, byte fillByte)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            using TempWorkspace workspace = TempWorkspace.Create("naming-proposal-general");
            string ic = Comparison.RouteIdentity(routeId).IcId;
            string source = workspace.Write("source.bin", [0xA5, 0x5A]);
            GeneralMergeDraftState draft = new(new GeneralMergeOutputInitializer(16, fillByte), new GeneralMappingDraftState(
                [new GeneralMappingDraftRow("copy-source", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File(source),
                    new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, new ByteRange(4, 2), OverlapPolicy.Reject, 1,
                    "Synthetic naming and confirmation witness")]));
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            GeneralAuthoringSessionPreparation expected = await v2.GeneralAuthoring.PrepareMergeSessionAsync(
                new AuthoringSessionState(ExperienceIds.GeneralMerge), ic, draft, TestContext.Current.CancellationToken);
            GeneralAuthoringSessionPreparation actual = await current.GeneralAuthoring.PrepareMergeSessionAsync(
                new AuthoringSessionState(ExperienceIds.GeneralMerge), ic, draft, TestContext.Current.CancellationToken);
            Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);
            Assert.Equal(routeId, expectedSession.SelectedRouteId);
            Assert.Equal(routeId, actualSession.SelectedRouteId);
            Comparison.CapturedOutput.WriteLine($"synthetic, not Golden | {routeId} | fill={fillByte}");

            await Comparison.CompareNamingProposalAndBuildAsync(v2, expectedSession, current, actualSession,
                new Dictionary<string, string>(StringComparer.Ordinal), workspace,
                Assert.IsType<CapabilityActionReadinessSnapshot>(expected.Readiness),
                Assert.IsType<CapabilityActionReadinessSnapshot>(actual.Readiness));
        }
    }
}
