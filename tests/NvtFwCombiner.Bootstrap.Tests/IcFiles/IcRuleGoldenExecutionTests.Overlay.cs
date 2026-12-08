// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures the overlay candidate against the unchanged two complete Golden contracts.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>Any changed byte or newly refused Golden is a finding; no expected byte is rebound.</summary>
    [Theory]
    [InlineData("51950-dp-256k", false)]
    [InlineData("51950-dp-256k", true)]
    [InlineData("51951-dp-512k", false)]
    [InlineData("51951-dp-512k", true)]
    public async Task OverlayCandidateComparesCompleteUnchangedGoldenAsync(string caseId, bool includeDifferenceReport)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        using TempWorkspace workspace = TempWorkspace.Create("nfc-overlay-golden");
        List<PreparedGoldenRoute> routes = await PrepareRoutesAsync(goldenCase, workspace);
        foreach (PreparedGoldenRoute route in routes)
        {
            CompiledComposition legacy = CanonicalCompiledRouteInventory.Resolve(route.Capability.Identity).Composition;
            CompositionExecutionResult baseline = await ExecutePlanAsync(legacy.Plan,
                route.Inputs, goldenCase, Path.GetFileName(workspace.Root));
            Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
            AssertGoldenContract(goldenCase, route.ExpectedView, baseline.OutputBytes.Span);
            foreach (IcRuleSelection selection in SelectRules(catalog, route, goldenCase))
            {
                IcRuleCompileRequest request = CompileRequest(catalog, selection, route, goldenCase);
                IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                    IcRuleCompiler.Compile(catalog, selection, request)).Value;
                CompositionExecutionResult actual = await ExecutePlanAsync(compiled.Plan, route.Inputs, goldenCase,
                    Path.GetFileName(workspace.Root));
                output.WriteLine($"{caseId} | overlay candidate | {actual.Status} | length={actual.OutputBytes.Length} | sha256={Hash(actual.OutputBytes.Span)}");
                Assert.All(actual.Issues, issue => output.WriteLine($"{issue.Code} | {issue.Message}"));
                Assert.Equal(CompositionExecutionStatus.Succeeded, actual.Status);
                if (includeDifferenceReport)
                {
                    IReadOnlyList<ByteRange> differences = ByteDiff.FindChangedRanges(baseline.OutputBytes.Span, actual.OutputBytes.Span);
                    output.WriteLine($"difference report | {caseId} | ranges={differences.Count} | " + JsonSerializer.Serialize(differences));
                    Assert.Empty(differences);
                }
                AssertSameBytes(baseline.OutputBytes.Span, actual.OutputBytes.Span);
                AssertGoldenContract(goldenCase, route.ExpectedView, actual.OutputBytes.Span);
            }
        }
    }

    /// <summary>Every public Standard route confines TP to its window and preserves atomic conflict refusal.</summary>
    [Theory]
    [InlineData("51950-dp-256k", 0x40000, false)]
    [InlineData("51950-dp-256k", 0x80000, false)]
    [InlineData("51950-dp-256k", 0x100000, false)]
    [InlineData("51951-dp-512k", 0x40000, false)]
    [InlineData("51951-dp-512k", 0x80000, false)]
    [InlineData("51951-dp-512k", 0x100000, false)]
    [InlineData("51950-dp-256k", 0x40000, true)]
    [InlineData("51950-dp-256k", 0x80000, true)]
    [InlineData("51950-dp-256k", 0x100000, true)]
    [InlineData("51951-dp-512k", 0x40000, true)]
    [InlineData("51951-dp-512k", 0x80000, true)]
    [InlineData("51951-dp-512k", 0x100000, true)]
    public async Task PublicCapturedLongTpOverlayMatchesCompleteOracleAsync(string caseId, int dpLength, bool conflict)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        Dictionary<string, byte[]> inputs = goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                artifact => ReadArtifact(goldenCase, artifact.GetProperty("artifactId").GetString()!), StringComparer.Ordinal);
        byte[] dp = new byte[dpLength];
        Array.Fill(dp, (byte)0xFF);
        inputs["dp-input"].AsSpan(0, Math.Min(dp.Length, inputs["dp-input"].Length)).CopyTo(dp);
        byte[] tp = new byte[0x110000];
        Array.Fill(tp, (byte)0xFF);
        inputs["tp-input"].CopyTo(tp, 0);
        inputs["dp-input"] = dp;
        inputs["tp-input"] = tp;
        if (conflict)
        {
            dp[0xA005] = 1;
            tp[0xA005] = 2;
        }
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(dpLength, 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000)]);
        using TempWorkspace workspace = TempWorkspace.Create("nfc-public-long-tp-overlay");
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), goldenCase.GetProperty("ic").GetString()!,
            [.. paths.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Value, inputs[pair.Key]))]);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Code + ": " + issue.Message)));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        CompositionPlan plan = capability.CompiledComposition.Plan;
        CompositionOperation overlay = Assert.Single(plan.OrderedOperations);
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, overlay.Kind);
        Assert.Equal("output-image", overlay.TargetSpaceId);
        Assert.Equal([new ByteRange(0, dpLength)], overlay.DeclaredWriteRanges);
        Assert.Equal(
            [("dp-input", "dp-input", new ByteRange(0, dpLength), new ByteRange(0, dpLength)),
             ("tp-input", "tp-input", new ByteRange(0xA000, 0x2D000), new ByteRange(0xA000, 0x2D000))],
            overlay.ExclusiveMergeSlots.Select(static slot => (slot.SlotId, slot.SourceSpaceId, slot.SourceWindow, slot.DestinationRange)));
        Assert.Equal(dpLength, plan.OutputInitialization.Capacity);
        Assert.Equal(0xFF, plan.OutputInitialization.FillByte);
        CompositionRunResult actual = await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, paths, false), new CompositionRunProgressFeed(),
            TestContext.Current.CancellationToken);

        Assert.Equal(conflict ? CompositionExecutionStatus.Failed : CompositionExecutionStatus.Succeeded, actual.Status);
        Assert.Equal(expected, actual.OutputBytes.ToArray());
        Assert.Null(actual.CommittedOutputId);
        if (conflict)
        {
            Assert.Contains(actual.Report.Issues, static issue => issue.Code == CompositionIssueCodes.ExecutionExclusiveMergeOverlap);
        }
        output.WriteLine($"public-long-tp | {capability.Identity.RouteId} | conflict={conflict} | {actual.Status} | length={actual.OutputBytes.Length} | sha256={actual.OutputSha256}");
    }

    /// <summary>An unselected optional capture cannot change the public plan, extent or complete output.</summary>
    [Theory]
    [InlineData("nt51951-standard-merge-512k", 0x80000)]
    [InlineData("nt51951-standard-merge-1024k", 0x100000)]
    public void PublicLongTpOverlayIgnoresUnselectedOptionalCapture(string layout, int dpLength)
    {
        ArgumentNullException.ThrowIfNull(layout);
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", layout);
        byte[] dp = new byte[dpLength];
        Array.Fill(dp, (byte)0xFF);
        dp[0] = 3;
        byte[] tp = new byte[0x110000];
        Array.Fill(tp, (byte)0xFF);
        tp[0xA000] = 5;
        byte[] ldc = new byte[0x120000];
        FirmwareArtifactPayload[] captures = [new("dp-input", dp), new("tp-input", tp), new("ldc-input", ldc)];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CanonicalCompiledRoute baseline = compiler.CompileMapBoundPublication(identity, dpLength, captures[..2],
            ["dp-input", "tp-input"], null, null).Require();
        CanonicalCompiledRoute actual = compiler.CompileMapBoundPublication(identity, dpLength, captures,
            ["dp-input", "tp-input"], null, null).Require();

        Assert.Empty(NeutralPlanComparison.Compare(baseline.Composition.Plan, actual.Composition.Plan));
        Assert.Equal(dpLength, actual.Composition.Plan.OutputInitialization.Capacity);
        Assert.DoesNotContain(Assert.Single(actual.Composition.Plan.OrderedOperations).ExclusiveMergeSlots,
            static slot => slot.SlotId == "ldc-input");
        Assert.DoesNotContain(actual.Composition.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input");
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(dpLength, 0xFF,
            [(dp, 0, 0, dp.Length), (tp, 0xA000, 0xA000, 0x2D000)]);
        CompositionExecutionResult result = CompositionEngine.Execute(actual.Composition.Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp }));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }
}
