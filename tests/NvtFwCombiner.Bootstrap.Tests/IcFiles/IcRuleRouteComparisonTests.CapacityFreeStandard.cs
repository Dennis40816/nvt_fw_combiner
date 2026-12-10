// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the capacity-free Standard routes against the independent byte owner.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Exercises current public routes without treating resized samples as Golden evidence.</summary>
    public sealed partial class Group05
    {
        /// <summary>Golden one-byte boundaries and shorter, intermediate and longer inputs retain independent output.</summary>
        [Theory]
        [InlineData("NT51950", "51950", 1)]
        [InlineData("NT51950", "51950", 0x3FFFF)]
        [InlineData("NT51950", "51950", 0x40001)]
        [InlineData("NT51951", "51951", 1)]
        [InlineData("NT51951", "51951", 0x7FFFF)]
        [InlineData("NT51951", "51951", 0x80001)]
        public async Task CapacityFreeStandardPublicGoldenBoundariesMatchIndependentOracle(string ic, string referenceIc, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            await Comparison.AssertCapacityFreeStandardHostAsync(ic, referenceIc, length);
        }

        /// <summary>Length-only routing carries the requested DP extent without substituting metadata capacity.</summary>
        [Theory]
        [InlineData("NT51950", 1)]
        [InlineData("NT51950", 0x60000)]
        [InlineData("NT51950", 0x100001)]
        [InlineData("NT51951", 1)]
        [InlineData("NT51951", 0x60000)]
        [InlineData("NT51951", 0x100001)]
        public void CapacityFreeStandardLengthOnlyCompilationPreservesRequestedSource(string ic, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            string layout = ic == "NT51950" ? "nt51950-standard-merge-256k" : "nt51951-standard-merge-512k";
            CapabilityRouteIdentity identity = new(ic, ExperienceIds.StandardMerge, "selector-free", layout);
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            CanonicalCompiledRoute publication = compiler.CompileMapBoundPublication(identity, length, [],
                ["dp-input", "tp-input"], layout, null, declarationOnly: true).Require();

            Assert.Equal(length, Assert.Single(publication.Composition.Plan.AddressSpaces,
                static space => space.AddressSpaceId == "dp-input").Length);
            Assert.Equal(Math.Max(length, 0x37000), publication.Composition.Plan.OutputInitialization.Capacity);
        }

        /// <summary>Classification keeps one template candidate per declared container length, as V2 kept one per map.</summary>
        [Theory]
        [InlineData("NT51950", "51950", "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k")]
        [InlineData("NT51951", "51951", "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k")]
        public async Task CapacityFreeStandardClassificationKeepsDeclaredContainerLengthsAsync(
            string ic, string referenceIc, string routeId)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(referenceIc);
            ArgumentNullException.ThrowIfNull(routeId);
            await Comparison.AssertCapacityFreeStandardClassificationAsync(ic, referenceIc, routeId);
        }
    }

    private async Task AssertCapacityFreeStandardClassificationAsync(string ic, string referenceIc, string routeId)
    {
        CompositionHostServices host = await CtrlRamHostAsync(true);
        Assert.True(host.Compiler.TryGetPublishedStandardSourceEnvelopeClassificationRoutes(
            host.Catalog.GetCurrentSnapshot(), ic,
            out IReadOnlyList<(ResolvedCapabilityRoute Route, long Capacity)> declared));
        Assert.Equal<long>([0x40000, 0x80000, 0x100000], [.. declared.Select(static item => item.Capacity)]);
        Assert.All(declared, item => Assert.Equal(routeId, item.Route.Identity.RouteId));
        FirmwareArtifactClassificationResolver resolver = new(host.Catalog, host.Compiler);
        foreach ((ResolvedCapabilityRoute route, long capacity) in declared)
        {
            Assert.True(host.Compiler.TryCompilePublishedClassificationCandidate(
                route, capacity, [], out ResolvedCapability? candidate));
            Assert.Equal(capacity, candidate!.CompiledComposition.Plan.OutputInitialization.Capacity);
            CompiledFirmwareArtifactSignal exact = ContainerSignal(resolver.Resolve(ic, null, new byte[capacity]));
            Assert.Equal((CompiledFirmwareArtifactSignalStatus.Satisfied, capacity), (exact.Status, exact.RequiredEndExclusive));
        }

        // A delivered TP image fills no declared container, so the candidates disagree on capacity.
        byte[] tp = V2StandardMergeGoldenTestSupport.ReadInputs(
            V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc).GetProperty("inputs"))["tp-input"];
        CompiledFirmwareArtifactClassification? tpClassification = resolver.Resolve(ic, null, tp);
        Assert.Equal(CompiledFirmwareArtifactKind.TpFirmware, tpClassification?.Kind);
        CompiledFirmwareArtifactSignal container = ContainerSignal(tpClassification);
        Assert.Equal((CompiledFirmwareArtifactSignalStatus.NotDeclared, 0L), (container.Status, container.RequiredEndExclusive));

        static CompiledFirmwareArtifactSignal ContainerSignal(CompiledFirmwareArtifactClassification? classification)
        {
            return Assert.Single(Assert.IsType<CompiledFirmwareArtifactClassification>(classification).Signals,
                static signal => signal.Kind == CompiledFirmwareArtifactSignalKind.DeclaredContainerCapacity);
        }
    }

    private async Task AssertCapacityFreeStandardHostAsync(string ic, string referenceIc, int length)
    {
        using TempWorkspace workspace = TempWorkspace.Create("capacity-free-standard-public");
        JsonElement golden = V2StandardMergeGoldenTestSupport.ReadGoldenCase(referenceIc);
        Dictionary<string, byte[]> inputs = V2StandardMergeGoldenTestSupport.ReadInputs(golden.GetProperty("inputs"));
        byte[] original = inputs["dp-input"];
        byte[] dp = new byte[length];
        Array.Fill(dp, (byte)0xFF);
        original.AsSpan(0, Math.Min(original.Length, length)).CopyTo(dp);
        inputs["dp-input"] = dp;
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices host = await CtrlRamHostAsync(true);

        CompiledAuthoringSessionPreparation preparation = host.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), ic,
            [.. paths.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value, inputs[pair.Key]))]);

        Assert.True(preparation.Succeeded, CompositionExecutionTestSupport.FormatIssues(preparation.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(preparation.Snapshot);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, paths, false), new CompositionRunProgressFeed(),
            TestContext.Current.CancellationToken);
        byte[] expected = CapacityFreeStandardExpectedBytes(inputs);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        if (length == original.Length)
        {
            Assert.Equal(V2StandardMergeGoldenTestSupport.ReadManifestFile(golden.GetProperty("expectedOutput")),
                result.OutputBytes.ToArray());
        }
        CapabilityEvidenceStatus evidence = length == original.Length
            ? CapabilityEvidenceStatus.DirectGolden : CapabilityEvidenceStatus.SyntheticOracle;
        Assert.Equal(evidence, CapabilityRunSummary.FromResolvedCapability(capability)!.Evidence);
        Assert.Equal(evidence, CapabilityAdmissionSnapshot.FromResolvedCapability(capability, new AuthoringRevision(1)).EvidenceStatus);
        Assert.Equal(length is not (0x40000 or 0x80000 or 0x100000), result.Report.Issues.Any(
            static issue => issue.Code == "DP_NONSTANDARD_SIZE_WARNING"));
        MemoryLayoutSnapshot memory = MemoryLayoutProjector.Project(capability, session, capability.CompiledComposition);
        Assert.Equal(expected.Length, memory.Capacity);
        Assert.Equal(expected.Length, capability.CompiledComposition.Plan.OutputInitialization.Capacity);
        Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        CapturedOutput.WriteLine($"{ic}: DP 0x{length:X}, output 0x{expected.Length:X}, {evidence}; " +
            "complete independent oracle comparison; resized samples are synthetic, not Golden.");
    }

    private static byte[] CapacityFreeStandardExpectedBytes(Dictionary<string, byte[]> inputs)
    {
        byte[] dp = inputs["dp-input"];
        byte[] tp = inputs["tp-input"];
        return ExclusiveMergeByteOracle.Evaluate(inputs.Values.Max(static bytes => bytes.Length), 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000)]);
    }

    private static void AssertCapacityFreeStandardOutput(CompositionPlan plan, Dictionary<string, byte[]> inputs)
    {
        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(CapacityFreeStandardExpectedBytes(inputs), result.OutputBytes.ToArray());
    }
}
