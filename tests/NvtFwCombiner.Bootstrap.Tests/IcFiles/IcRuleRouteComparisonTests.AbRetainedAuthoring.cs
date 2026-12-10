// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares retained IC AB authoring with the existing V2 route and format owners.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Current IC sessions retain the same picker state, plan and format choice as V2.</summary>
        [Theory]
        [InlineData("NT51950", "single", 1, 0x84, AbMergeDpMode.Dummy, 0x80000)]
        [InlineData("NT51950", "single", 1, 0x97, AbMergeDpMode.Normal, 0x80000)]
        [InlineData("NT51950", "cascade", 3, 0x84, AbMergeDpMode.Normal, 0x100000)]
        [InlineData("NT51950", "cascade", 3, 0x97, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51951", null, 2, 0x84, AbMergeDpMode.Dummy, 0x100000)]
        [InlineData("NT51951", null, 2, 0x97, AbMergeDpMode.Normal, 0x100000)]
        public async Task RetainedAbAuthoringMatchesV2Async(string ic, string? topology, byte count, byte format,
            AbMergeDpMode mode, int dpLength)
        {
            ArgumentNullException.ThrowIfNull(ic);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(format, count);
            CompiledAuthoringSelectedInput[] tpInputs =
                [new("tp-a-input", "a.bin", tp), new("tp-b-input", "b.bin", tp)];
            CompiledAuthoringSelectedInput[] inputs = mode == AbMergeDpMode.Dummy
                ? tpInputs : [new("dp-ab-input", "dp.bin", new byte[dpLength]), .. tpInputs];
            CompiledAuthoringSessionPreparation expected = await v2.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology, inputs, mode,
                TestContext.Current.CancellationToken);
            CompiledAuthoringSessionPreparation actual = await current.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology, inputs, mode,
                TestContext.Current.CancellationToken);
            Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Issues));
            Assert.True(actual.Succeeded, CompositionExecutionTestSupport.FormatIssues(actual.Issues));
            ActiveSessionSnapshot expectedSession = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
            ActiveSessionSnapshot actualSession = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
            ResolvedCapability expectedCapability = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
            ResolvedCapability actualCapability = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
            Assert.Null(expectedCapability.CompiledComposition.V2Details.Provenance.IcIdentity);
            Assert.NotNull(actualCapability.CompiledComposition.V2Details.Provenance.IcIdentity);
            Dictionary<string, FileStamp> stamps = inputs.ToDictionary(static input => input.SlotId,
                static input => FileStamp.FromBytes(input.Bytes!.Value.Span), StringComparer.Ordinal);
            string[] selected = [.. inputs.Select(static input => input.SlotId)];

            CompiledAuthoringSelectionSnapshot expectedSelection = v2.AbMergeAuthoring.GetAuthoringSnapshot(
                ic, topology, selected, stamps, expectedSession.AuthoringRevision, expectedSession, mode);
            CompiledAuthoringSelectionSnapshot actualSelection = current.AbMergeAuthoring.GetAuthoringSnapshot(
                ic, topology, selected, stamps, actualSession.AuthoringRevision, actualSession, mode);

            Assert.Equal(expectedSelection.Issues, actualSelection.Issues);
            Assert.Equal(expectedSelection.Slots, actualSelection.Slots);
            IReadOnlyList<CompiledAuthoringInputBinding> expectedBindings = format == 0x84
                ? [.. expectedSelection.InputBindings.Select(static binding => binding.SlotId == "dp-ab-input"
                    ? binding with { ExpectedOuterLengths = [] } : binding)] : expectedSelection.InputBindings;
            Assert.Null(IcContractStructuralComparer.FirstDifference(expectedBindings,
                actualSelection.InputBindings, "InputBindings"));
            Assert.Equal(expectedCapability.Identity, actualCapability.Identity);
            Assert.Same(expectedCapability, Assert.Single(expectedSelection.Catalog.Routes).ExactCapability);
            Assert.Same(actualCapability, Assert.Single(actualSelection.Catalog.Routes).ExactCapability);
            if (format == 0x84)
            {
                Comparison.AssertCapturedNativeAbPlan(expectedCapability.CompiledComposition, actualCapability.CompiledComposition);
            }
            else
            {
                Assert.Empty(NeutralPlanComparison.Compare(expectedCapability.CompiledComposition.Plan,
                    actualCapability.CompiledComposition.Plan));
            }
            (AbMergeFormatSelection? expectedFormat, IReadOnlyList<CompositionIssue> expectedIssues) =
                await ((AbMergeAuthoringExperience)v2.AbMergeAuthoring).AssessAcceptedFormatAsync(
                    expectedSession, TestContext.Current.CancellationToken);
            (AbMergeFormatSelection? actualFormat, IReadOnlyList<CompositionIssue> actualIssues) =
                await ((AbMergeAuthoringExperience)current.AbMergeAuthoring).AssessAcceptedFormatAsync(
                    actualSession, TestContext.Current.CancellationToken);
            Assert.Empty(expectedIssues);
            Assert.Equal(expectedIssues, actualIssues);
            AbMergeFormatSelection expectedSelectionFormat = Assert.IsType<AbMergeFormatSelection>(expectedFormat);
            AbMergeFormatSelection actualSelectionFormat = Assert.IsType<AbMergeFormatSelection>(actualFormat);
            Assert.Equal(expectedSelectionFormat.MapId, actualSelectionFormat.MapId);
            Assert.Equal(expectedSelectionFormat.FormatId, actualSelectionFormat.FormatId);
            Assert.Equal(expectedSelectionFormat.DisplayName, actualSelectionFormat.DisplayName);
            Assert.Equal(expectedSelectionFormat.TpAFormatByte, actualSelectionFormat.TpAFormatByte);
            Assert.Equal(expectedSelectionFormat.TpBFormatByte, actualSelectionFormat.TpBFormatByte);
        }

        /// <summary>Existing format and topology owners refuse the same invalid immutable inputs as V2.</summary>
        [Theory]
        [InlineData(0x84, 1, 1, 0xCE)]
        [InlineData(0x97, 1, 2, 0xCE)]
        [InlineData(0x97, 2, 2, 0xCE)]
        [InlineData(0x97, 1, 1, 0)]
        public async Task AbFormatAndTopologyRefusalsMatchV2Async(byte formatB, byte countA, byte countB, byte complement)
        {
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            byte[] tpA = AbMergeFormatRuntimeTests.CreateTp(0x97, countA);
            byte[] tpB = AbMergeFormatRuntimeTests.CreateTp(formatB, countB);
            tpA[0x22201] = complement;
            CompiledAuthoringSelectedInput[] inputs =
                [new("tp-a-input", "a.bin", tpA), new("tp-b-input", "b.bin", tpB)];

            CompiledAuthoringSessionPreparation expected = await v2.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), "NT51950", "single", inputs,
                AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
            CompiledAuthoringSessionPreparation actual = await current.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), "NT51950", "single", inputs,
                AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);

            Assert.False(expected.Succeeded);
            Assert.False(actual.Succeeded);
            Assert.NotEmpty(expected.Issues);
            Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Issues, actual.Issues, "issues"));
            Assert.Null(expected.Snapshot?.ExactCapability);
            Assert.Null(actual.Snapshot?.ExactCapability);
        }
    }
}
