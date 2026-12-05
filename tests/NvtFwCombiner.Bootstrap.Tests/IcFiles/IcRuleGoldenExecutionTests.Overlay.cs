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

    /// <summary>An extended captured TP grows the public authoring output while its participation window stays fixed.</summary>
    [Theory]
    [InlineData("51950-dp-256k", false)]
    [InlineData("51951-dp-512k", true)]
    public void PublicCapturedLongTpHonorsExtentAndClosedIntegrityGate(string caseId, bool integrityRefused)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        Dictionary<string, byte[]> inputs = goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                artifact => ReadArtifact(goldenCase, artifact.GetProperty("artifactId").GetString()!), StringComparer.Ordinal);
        byte[] tp = new byte[0x110000];
        Array.Fill(tp, (byte)0xFF);
        inputs["tp-input"].CopyTo(tp, 0);
        inputs["tp-input"] = tp;
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(tp.Length, 0xFF,
            [(inputs["dp-input"], 0, 0, inputs["dp-input"].Length), (tp, 0xA000, 0xA000, 0x2D000)]);

        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), goldenCase.GetProperty("ic").GetString()!,
            [.. inputs.Select(static pair => new CompiledAuthoringSelectedInput(pair.Key, pair.Key + ".bin", pair.Value))]);
        if (integrityRefused)
        {
            Assert.False(prepared.Succeeded);
            Assert.Contains(prepared.Issues, static issue => issue.Code == CapabilityCatalogIssueCodes.RouteUnavailable);
            CapabilityRouteIdentity identity = Assert.Single(products.Policy.Routes, static route =>
                route.Identity.IcId == "NT51951" && route.Identity.WorkflowId == ExperienceIds.StandardMerge &&
                route.Identity.MapVariant == "nt51951-standard-merge-512k").Identity;
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
                .CompileMapBoundPublication(identity, inputs["dp-input"].Length,
                    [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))],
                    [.. inputs.Keys], null, null);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result).Refusal;
            Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
            Assert.Equal("integrity.header-crc", refusal.IcError?.Subject);
            output.WriteLine("FINDING: longer TP requires a runtime extent; the existing unknown header-crc integrity gate stays closed.");
            return;
        }
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Code + ": " + issue.Message)));
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(prepared.Snapshot?.ExactCapability);
        CompositionExecutionResult actual = CompositionEngine.Execute(capability.CompiledComposition.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(CompositionExecutionStatus.Succeeded, actual.Status);
        Assert.Equal(tp.Length, capability.CompiledComposition.Plan.OutputInitialization.Capacity);
        Assert.Equal(expected, actual.OutputBytes.ToArray());
    }

}
