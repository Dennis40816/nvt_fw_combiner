// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Refresh uses current declarations without retaining stale AB execution authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>An available route still refuses an undeclared topology token as an invalid argument.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AbRefreshRejectsUndeclaredTopologyTokenAsync(bool useIc)
        {
            CompositionHostServices host = await Comparison.CreateCtrlRamHostAsync(useIc);

            ArgumentException error = Assert.Throws<ArgumentException>(() => host.AbMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", "undeclared", [], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1), dpMode: AbMergeDpMode.Dummy));

            Assert.Equal("token", error.ParamName);
        }

        /// <summary>A fresh catalog token requires new inspection and reaches the same declarations as V2.</summary>
        [Theory]
        [InlineData("NT51950", "single", 1, 0x84)]
        [InlineData("NT51950", "cascade", 3, 0x97)]
        [InlineData("NT51951", null, 2, 0x97)]
        public async Task AbRefreshReinspectsInsteadOfRetainingStaleExecutionAsync(string ic, string? topology, byte count, byte format)
        {
            ArgumentNullException.ThrowIfNull(ic);
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(format, count);
            CompiledAuthoringSelectedInput[] inputs = [new("tp-a-input", "a.bin", tp), new("tp-b-input", "b.bin", tp)];
            AuthoringSessionState expectedState = new(ExperienceIds.AbMerge);
            AuthoringSessionState actualState = new(ExperienceIds.AbMerge);
            CompiledAuthoringSessionPreparation expected = await v2.AbMergeAuthoring.PrepareSessionAsync(expectedState,
                ic, topology, inputs, AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
            CompiledAuthoringSessionPreparation actual = await current.AbMergeAuthoring.PrepareSessionAsync(actualState,
                ic, topology, inputs, AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
            Assert.True(expected.Succeeded);
            Assert.True(actual.Succeeded);
            ActiveSessionSnapshot expectedOld = Assert.IsType<ActiveSessionSnapshot>(expected.Snapshot);
            ActiveSessionSnapshot actualOld = Assert.IsType<ActiveSessionSnapshot>(actual.Snapshot);
            Assert.True(v2.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
            Assert.True(current.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
            Dictionary<string, FileStamp> stamps = inputs.ToDictionary(static input => input.SlotId,
                static input => FileStamp.FromBytes(input.Bytes!.Value.Span), StringComparer.Ordinal);
            string[] selected = [.. inputs.Select(static input => input.SlotId)];

            CompiledAuthoringSelectionSnapshot expectedDiscovery = v2.AbMergeAuthoring.GetAuthoringSnapshot(
                ic, topology, selected, stamps, expectedOld.AuthoringRevision, expectedOld, AbMergeDpMode.Dummy);
            CompiledAuthoringSelectionSnapshot actualDiscovery = current.AbMergeAuthoring.GetAuthoringSnapshot(
                ic, topology, selected, stamps, actualOld.AuthoringRevision, actualOld, AbMergeDpMode.Dummy);

            Assert.Null(Assert.Single(expectedDiscovery.Catalog.Routes).ExactCapability);
            Assert.Null(Assert.Single(actualDiscovery.Catalog.Routes).ExactCapability);
            Assert.NotEqual(expectedOld.ResolutionToken, expectedDiscovery.Catalog.ResolutionToken);
            Assert.NotEqual(actualOld.ResolutionToken, actualDiscovery.Catalog.ResolutionToken);
            InputSelectionMemberReadiness[] expectedSlots = ic == "NT51951"
                ? [.. expectedDiscovery.Slots, new("ldc-input", false, ResolvedChildReadiness.PendingInput, true, null, null)]
                : [.. expectedDiscovery.Slots];
            Assert.Equal(expectedSlots, actualDiscovery.Slots);
            Assert.Equal(expectedDiscovery.Issues, actualDiscovery.Issues);
            CompiledAuthoringInputBinding[] expectedBindings = ic == "NT51951"
                ? [.. expectedDiscovery.InputBindings, new("ldc-input", "ldc-input", "ldc")]
                : [.. expectedDiscovery.InputBindings];
            Assert.Null(IcContractStructuralComparer.FirstDifference(expectedBindings, actualDiscovery.InputBindings, "Inputs"));
            Assert.Null(v2.Catalog.ResolveCurrentCompilation(expectedOld.ExactCapability!.CompiledComposition, expectedOld.ExactCapability));
            Assert.Null(current.Catalog.ResolveCurrentCompilation(actualOld.ExactCapability!.CompiledComposition, actualOld.ExactCapability));
            Assert.NotEmpty((await ((AbMergeAuthoringExperience)v2.AbMergeAuthoring)
                .AssessAcceptedFormatAsync(expectedOld, TestContext.Current.CancellationToken)).Issues);
            Assert.NotEmpty((await ((AbMergeAuthoringExperience)current.AbMergeAuthoring)
                .AssessAcceptedFormatAsync(actualOld, TestContext.Current.CancellationToken)).Issues);

            CompiledAuthoringSessionPreparation expectedNew = await v2.AbMergeAuthoring.PrepareSessionAsync(expectedState,
                ic, topology, inputs, AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
            CompiledAuthoringSessionPreparation actualNew = await current.AbMergeAuthoring.PrepareSessionAsync(actualState,
                ic, topology, inputs, AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
            Assert.True(expectedNew.Succeeded);
            Assert.True(actualNew.Succeeded);
            Assert.NotEqual(expectedOld.ResolutionToken, expectedNew.Snapshot!.ResolutionToken);
            Assert.NotEqual(actualOld.ResolutionToken, actualNew.Snapshot!.ResolutionToken);
            Assert.True(expectedNew.Snapshot.HasCurrentInputInspection);
            Assert.True(actualNew.Snapshot.HasCurrentInputInspection);
            Assert.Empty(NeutralPlanComparison.Compare(expectedNew.Snapshot.ExactCapability!.CompiledComposition.Plan,
                actualNew.Snapshot.ExactCapability!.CompiledComposition.Plan));
        }

        /// <summary>Another source's exact session is never adopted as current execution authority.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AbForeignRetainedSessionFallsBackToCurrentDeclarationAsync(bool useIcSource)
        {
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            CompositionHostServices source = useIcSource ? current : v2;
            CompositionHostServices target = useIcSource ? v2 : current;
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(0x97, 1);
            CompiledAuthoringSessionPreparation prepared = await source.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), "NT51950", "single",
                [new("tp-a-input", "a.bin", tp), new("tp-b-input", "b.bin", tp)], AbMergeDpMode.Dummy,
                TestContext.Current.CancellationToken);
            Assert.True(prepared.Succeeded);
            ActiveSessionSnapshot foreign = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);

            CompiledAuthoringSelectionSnapshot declaration = target.AbMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", "single", [], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                foreign.AuthoringRevision, foreign, AbMergeDpMode.Dummy);

            Assert.Null(Assert.Single(declaration.Catalog.Routes).ExactCapability);
            Assert.Empty(declaration.Issues);
            Assert.All(declaration.Slots, static slot => Assert.True(slot.CanSelect));
            Assert.Null(target.Catalog.ResolveCurrentCompilation(foreign.ExactCapability!.CompiledComposition, foreign.ExactCapability));
        }

        /// <summary>Refreshing a withdrawn AB route cannot recover authority from its retained exact session.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AbRefreshRefusesWithdrawnRouteAsync(bool useIc)
        {
            V2BuiltInFirmwareSource v2Source = new();
            IBuiltInFirmwareSource source = useIc ? Comparison.Products.DynamicSource : v2Source;
            CanonicalCapabilityPolicySnapshot original = useIc ? Comparison.Products.Policy : RebindV2Policy(Comparison.Products.Policy, v2Source);
            CanonicalCapabilityPolicySnapshot policy = original;
            CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
                () => policy, IsolatedLocalState.CreateDirectory("ab-withdrawal"), builtInFirmwareSource: source);
            Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
            byte[] tp = AbMergeFormatRuntimeTests.CreateTp(0x97, 1);
            CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge), "NT51950", "single",
                [new("tp-a-input", "a.bin", tp), new("tp-b-input", "b.bin", tp)], AbMergeDpMode.Dummy,
                TestContext.Current.CancellationToken);
            Assert.True(prepared.Succeeded);
            ActiveSessionSnapshot retained = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
            policy = original with
            {
                Routes = [.. original.Routes.Select(static route =>
                    route.Identity.IcId == "NT51950" && route.Identity.WorkflowId == ExperienceIds.AbMerge
                        ? route with
                        {
                            Authoring = new PinnedCapabilityDecision<CapabilityAuthoringAvailability>(route.Authoring.DecisionId,
                                route.Identity.RouteId, route.CapabilityFingerprint, CapabilityAuthoringAvailability.Unavailable,
                                "test-only:withdrawn-ab"),
                        }
                        : route)],
            };

            Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

            Assert.False(host.AbMergeAuthoring.IsAvailable("NT51950"));
            // A withdrawn route publishes no topology choice, so V2 refuses the retained token itself.
            ArgumentException refusal = Assert.Throws<ArgumentException>(() => host.AbMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", "single", [], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                retained.AuthoringRevision, retained, AbMergeDpMode.Dummy));
            Assert.Equal("token", refusal.ParamName);
            Assert.Null(host.Catalog.ResolveCurrentCompilation(retained.ExactCapability!.CompiledComposition, retained.ExactCapability));
            Assert.NotEmpty((await ((AbMergeAuthoringExperience)host.AbMergeAuthoring)
                .AssessAcceptedFormatAsync(retained, TestContext.Current.CancellationToken)).Issues);
        }
    }
}
