using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Owner-approved DP-free AB compilation; not certified Dummy Golden evidence.</summary>
public sealed class AbDummyDpCompilationTests
{
    /// <summary>Only explicit Dummy mode removes DP from the public authoring contract.</summary>
    [Theory]
    [InlineData("NT51919", null)]
    [InlineData("NT51929", null)]
    [InlineData("NT51932", null)]
    [InlineData("NT51950", "single")]
    [InlineData("NT51950", "cascade")]
    [InlineData("NT51951", null)]
    public void ExplicitDummyModeExposesOnlyTpBindings(string icId, string? topology)
    {
        CompiledAuthoringSelectionSnapshot result = BootstrapTestHost.Services.AbMergeAuthoring
            .GetAuthoringSnapshot(icId, topology, [], new Dictionary<string, FileStamp>(),
                new AuthoringRevision(1), dpMode: AbMergeDpMode.Dummy);
        string[] expected = icId == "NT51951" ? ["tp-a-input", "tp-b-input", "ldc-input"] : ["tp-a-input", "tp-b-input"];
        Assert.Equal(expected, result.InputBindings.Select(static binding => binding.SlotId));
    }

    /// <summary>The runtime never invents NT51950's operator topology selection.</summary>
    [Fact]
    public void PublishedAbRuntimeRejectsMissingTopologyForNt51950()
    {
        Assert.False(BootstrapTestHost.Canonical.Compiler.TryCompileAbMergeCapability("NT51950", requestedTopology: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _, out _));
        Assert.Null(composition);
    }

    /// <summary>Input selection is dynamic within each existing IC/topology map subset.</summary>
    [Theory]
    [InlineData("NT51919", "selector-free", "nt51919-ab-merge-512k", "nt51919-ab-merge-512k", 0)]
    [InlineData("NT51929", "selector-free", "nt51929-ab-merge-512k", "nt51929-ab-merge-512k", 0)]
    [InlineData("NT51932", "selector-free", "nt51932-ab-merge-512k", "nt51932-ab-merge-512k", 0)]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", "nt51950-ab-merge-512k", 1)]
    [InlineData("NT51950", "2-plus-ic", "nt51950-ab-cascade-maps", "nt51950-ab-merge-1024k", 2)]
    [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k", "nt51951-ab-merge-1024k", 0)]
    public void DynamicAbInventoryRestrictsTopologyMapSubset(string icId, string axis, string mapSet, string map, int count)
    {
        var identity = new CapabilityRouteIdentity(icId, ExperienceIds.AbMerge, axis, mapSet);
        Assert.True(CanonicalDynamicRouteInventory.IsDynamic(identity));
        CanonicalDynamicRoute route = CanonicalDynamicRouteInventory.Resolve(identity);
        Assert.Equal(map, Assert.Single(route.CompilationContract.AllowedMapVariantIds));
        Assert.Equal("dp-ab-input", Assert.Single(route.CompilationContract.SemanticBindingIds));
        Assert.Equal<int?>(count == 0 ? null : count, route.AbMergeTopologyChoice?.Selection.ChipCount);
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"AB_DEFINITION {identity.IcId} {identity.IcCountVariant} {identity.MapVariant} {identity.RouteId} {route.CapabilityFingerprint}");
    }

    /// <summary>The registered adapter preserves explicit DP omission and active TP metadata.</summary>
    [Fact]
    public void RegisteredDynamicAdapterCompilesAbDummyWithoutDpMetadata()
    {
        var adapter = new BuiltInV2DynamicCompilationAdapter();
        adapter.Compile(new CapabilityRouteIdentity("NT51929", ExperienceIds.AbMerge,
            "selector-free", "nt51929-ab-merge-512k"), null, [],
            out CompiledComposition? composition, out MetadataPlanDefinition? metadata,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        Assert.NotNull(composition);
        Assert.NotNull(metadata);
        Assert.DoesNotContain(metadata.Entries, static entry => entry.SlotId == "dp-ab-input");
        Assert.Contains(metadata.Entries, static entry => entry.SlotId == "tp-a-input");
        Assert.Contains(metadata.Entries, static entry => entry.SlotId == "tp-b-input");
    }

    /// <summary>Optional DP changes only the seed and first-write policy, never the required TP inputs.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-ab-merge-alias", 0x80000, 0, true)]
    [InlineData("NT51929", "nt51929-ab-merge", 0x80000, 0, true)]
    [InlineData("NT51932", "nt51932-ab-merge", 0x80000, 0, true)]
    [InlineData("NT51950", "nt51950-ab-merge", 0x80000, 1, true)]
    [InlineData("NT51950", "nt51950-ab-merge-cascade", 0x100000, 2, true)]
    [InlineData("NT51951", "nt51951-ab-merge", 0x100000, 0, true)]
    [InlineData("NT51919", "nt51919-ab-merge-alias", 0x80000, 0, false)]
    [InlineData("NT51929", "nt51929-ab-merge", 0x80000, 0, false)]
    [InlineData("NT51932", "nt51932-ab-merge", 0x80000, 0, false)]
    [InlineData("NT51950", "nt51950-ab-merge", 0x80000, 1, false)]
    [InlineData("NT51950", "nt51950-ab-merge-cascade", 0x100000, 2, false)]
    [InlineData("NT51951", "nt51951-ab-merge", 0x100000, 0, false)]
    public void SelectionPreservesTpAndUsesSeedOnlyWhenSelected(
        string icId, string profileId, int capacity, int chipCount, bool dummy)
    {
        ArgumentNullException.ThrowIfNull(icId);
        bool legacyProcessorFamily = icId is "NT51950" or "NT51951";
        string bundle = legacyProcessorFamily
            ? "nt51950-ab-merge"
            : "nt51919-nt51929-nt51932-ab-merge";
        string hash = legacyProcessorFamily
            ? "ca9e992249652028db9666e1f02197d5b92a5f9a017854ab41c14a2774e108a1"
            : "f082c1b93f895aedd8b1614c860c7da4d1e93c5a2a91366b9b4348cc71b1ca39";
        using var workspace = TempWorkspace.Create("nfc-ab-dummy-compilation");
        TrustedProfileBundleCatalog catalog = AbMergeCandidateTestSupport.LoadSourceCandidateCatalog(
            workspace, bundle, hash);
        TopologySelection? topology = chipCount == 0
            ? null
            : new TopologySelection(chipCount, "test", TopologySelectionSource.Requested, "test");

        V2CompositionPlanCompileResult result = catalog.Compile(
            profileId, icId == "NT51950" ? chipCount == 1 ? "0.8.0" : "0.4.0" : legacyProcessorFamily ? "0.7.0" : "0.4.0",
            icId, ExperienceIds.AbMerge, capacity, topology, [],
            selectedInputSlotIds: dummy ? [] : ["dp-ab-input"]);

        Assert.True(result.IsCompiled, string.Join(" | ", result.Issues.Select(static issue => issue.Message)));
        CompiledComposition composition = Assert.IsType<CompiledComposition>(result.CompiledComposition);
        Assert.Equal(capacity, composition.Plan.OutputInitialization.Capacity);
        string[] expectedSlots = dummy ? ["tp-a-input", "tp-b-input"] : ["dp-ab-input", "tp-a-input", "tp-b-input"];
        Assert.Equal(
            expectedSlots,
            composition.V2Details.InputContract.Slots.Select(static slot => slot.SlotId));
        Assert.Equal(!dummy, composition.Plan.OrderedOperations.Any(
            static operation => operation.OperationId == "copy-dp-ab-image"));
        string[] firstTpWrites = legacyProcessorFamily
            ? ["overlay-tpa-into-output", "overlay-tpb-into-output"]
            : ["copy-tpa", "copy-tpb"];
        foreach (string operationId in firstTpWrites)
        {
            CompositionOperation operation = Assert.Single(composition.Plan.OrderedOperations,
                operation => operation.OperationId == operationId);
            Assert.Equal(dummy ? OverlapPolicy.Reject : OverlapPolicy.ReplaceExisting, operation.OverlapPolicy);
        }
        if (legacyProcessorFamily)
        {
            CompositionOperation[] imports = [.. composition.Plan.OrderedOperations.Where(
                static operation => operation.OperationId.StartsWith("import-postbuild-", StringComparison.Ordinal))];
            Assert.Equal(3, imports.Length);
            Assert.All(imports, static operation => Assert.Equal(OverlapPolicy.ReplaceExisting, operation.OverlapPolicy));
        }

        var adapter = new BuiltInV2DynamicCompilationAdapter();
        string mapSet = icId == "NT51950" ? chipCount == 1 ? "nt51950-ab-merge-maps" : "nt51950-ab-cascade-maps"
            : icId == "NT51951" ? "nt51951-ab-merge-1024k" : $"{icId.ToLowerInvariant()}-ab-merge-512k";
        var identity = new CapabilityRouteIdentity(icId, ExperienceIds.AbMerge,
            chipCount == 0 ? "selector-free" : chipCount == 1 ? "1-ic" : "2-plus-ic", mapSet);
        adapter.Compile(identity, capacity,
            dummy ? [] : ["dp-ab-input"],
            out CompiledComposition? routed, out MetadataPlanDefinition? metadata,
            out IReadOnlyList<CompositionIssue> issues, topology);
        Assert.Empty(issues);
        Assert.NotNull(routed);
        Assert.NotNull(metadata);
        Assert.Equal(capacity, routed.Plan.OutputInitialization.Capacity);
        Assert.Equal(composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId,
            routed.V2Details.Provenance.ResolvedMap.ImageMap.MapId);
        Assert.Equal(expectedSlots, routed.V2Details.InputContract.Slots.Select(static slot => slot.SlotId));
        // AB metadata remains TP-owned in Normal and Dummy modes: 919/929/932
        // have header bindings; 950/951 have independent primary observations.
        Assert.DoesNotContain(metadata.Entries, static entry => entry.SlotId == "dp-ab-input");
        // TP-SVN-MODEL-1113-01 adds one display-only TP SVN entry per TP input.
        Assert.Equal(["tp-a-svn", "tp-b-svn"], metadata.Entries
            .Where(static entry => entry.Purposes.SequenceEqual([MetadataReferencePurpose.Display]))
            .Select(static entry => entry.StructureDefinition.StructureId).Order(StringComparer.Ordinal));
        if (icId is "NT51919" or "NT51929" or "NT51932")
        {
            Assert.Equal(7, metadata.Entries.Count);
            Assert.Contains(metadata.Entries, static entry => entry.SlotId == "tp-a-input");
            Assert.Contains(metadata.Entries, static entry => entry.SlotId == "tp-b-input");
        }
        else if (icId is "NT51950" or "NT51951")
        {
            MetadataPlanEntry[] primaries = [.. metadata.Entries.Where(static entry =>
                entry.StructureDefinition.StructureId is "tp-a-primary-firmware-config" or "tp-b-primary-firmware-config")];
            Assert.Equal(4, metadata.Entries.Count);
            Assert.Equal(["tp-a-input", "tp-b-input"], primaries.Select(static entry => entry.SlotId));
            Assert.All(primaries, static entry =>
                Assert.Equal([MetadataReferencePurpose.Inspection], entry.Purposes));
        }
    }

    /// <summary>Explicit topology never overrides an incompatible profile or a non-AB registration.</summary>
    [Theory]
    [InlineData("NT51950", ExperienceIds.AbMerge, 0x80000, 2)]
    [InlineData("NT51950", ExperienceIds.AbMerge, 0x100000, 1)]
    [InlineData("NT51929", ExperienceIds.StandardMerge, 0x40000, 1)]
    public void RegisteredDynamicAdapterRejectsProfileTopologyConflicts(
        string icId, string workflowId, int capacity, int chipCount)
    {
        var adapter = new BuiltInV2DynamicCompilationAdapter();
        var topology = new TopologySelection(chipCount, "test", TopologySelectionSource.Requested, "test");
        var identity = new CapabilityRouteIdentity(icId, workflowId,
            workflowId == ExperienceIds.AbMerge ? chipCount == 1 ? "1-ic" : "2-plus-ic" : "selector-free",
            workflowId == ExperienceIds.AbMerge ? chipCount == 1 ? "nt51950-ab-cascade-maps" : "nt51950-ab-merge-maps"
                : "nt51929-standard-merge-256k");
        adapter.Compile(identity, capacity, [],
            out CompiledComposition? composition, out MetadataPlanDefinition? metadata,
            out IReadOnlyList<CompositionIssue> issues, topology);
        Assert.Null(composition);
        Assert.Null(metadata);
        Assert.NotEmpty(issues);
        if (workflowId != ExperienceIds.AbMerge)
        {
            Assert.Equal("profile.v2.builtin.topology-not-admitted", Assert.Single(issues).Code);
        }
    }

    /// <summary>Omitting optional selection at the AB adapter keeps the compatibility Normal default.</summary>
    [Fact]
    public void RegisteredDynamicAdapterNullSelectionKeepsDp()
    {
        var adapter = new BuiltInV2DynamicCompilationAdapter();
        adapter.Compile(new CapabilityRouteIdentity("NT51929", ExperienceIds.AbMerge,
            "selector-free", "nt51929-ab-merge-512k"), null, null,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadata,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        Assert.NotNull(composition);
        Assert.NotNull(metadata);
        Assert.Contains(composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "dp-ab-input");
        Assert.Equal(7, metadata.Entries.Count);
    }
}
