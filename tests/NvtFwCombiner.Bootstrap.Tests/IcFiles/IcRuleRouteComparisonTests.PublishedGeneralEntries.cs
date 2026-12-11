// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers retained General Merge sessions and CLI entries using synthetic mapping inputs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates exactly the ten V2-admitted General Merge members.</summary>
    public static TheoryData<string> PublishedGeneralRoutes()
    {
        TheoryData<string> rows = [];
        foreach (string ic in BuiltInV2RegistrationRegistry.GeneralMergeByIc.Keys.Order(StringComparer.Ordinal))
        {
            rows.Add(ic);
        }
        Assert.Equal(10, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Every General Merge member retains V2 public Preview and Build with nonzero fill and disjoint mappings.</summary>
        [Theory]
        [MemberData(nameof(PublishedGeneralRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task PublishedGeneralRouteEntriesMatchV2Async(string ic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("published-general-entries");
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            string[] options = [.. RemainingDeliveryArguments(workspace, ExperienceIds.GeneralMerge, ic, ""), "--fill", "0xA5"];
            GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft("0x8",
                [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("general-merge-map-1",
                    workspace.PathFor("first/source.bin"), "0x0", "0x1", "0x2"),
                    GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("general-merge-map-2",
                        workspace.PathFor("second/source.bin"), "0x0", "0x5", "0x2")], "0xA5");
            GeneralAuthoringSessionPreparation expected = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
                new CanonicalTestContext(v2), ic, draft, TestContext.Current.CancellationToken);
            GeneralAuthoringSessionPreparation actual = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
                new CanonicalTestContext(current), ic, draft, TestContext.Current.CancellationToken);
            Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Preparation.Issues"));
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.AcceptedSession);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.AcceptedSession);
            CapabilityRouteIdentity identity = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability).Identity;
            Assert.Equal(ic, identity.IcId);
            Assert.Equal(ExperienceIds.GeneralMerge, identity.WorkflowId);
            Assert.Equal(identity, Assert.IsType<ResolvedCapability>(actualSession.ExactCapability).Identity);
            Comparison.CapturedOutput.WriteLine($"{identity.RouteId} | synthetic inputs, not Golden | output-image [1,3), [5,7); capacity=8; fill=A5");

            await Comparison.AssertPublishedEntriesEqualAsync(v2, expectedSession, current, actualSession,
                new Dictionary<string, string>(StringComparer.Ordinal), options, workspace);
        }
    }
}
