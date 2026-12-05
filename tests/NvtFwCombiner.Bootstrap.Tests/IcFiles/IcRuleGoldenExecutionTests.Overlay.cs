// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures the overlay candidate against the unchanged two complete Golden contracts.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>Any changed byte or newly refused Golden is a finding; no expected byte is rebound.</summary>
    [Theory]
    [InlineData("51950-dp-256k")]
    [InlineData("51951-dp-512k")]
    public async Task OverlayCandidateComparesCompleteUnchangedGoldenAsync(string caseId)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        using TempWorkspace workspace = TempWorkspace.Create("nfc-overlay-golden");
        List<PreparedGoldenRoute> routes = await PrepareRoutesAsync(goldenCase, workspace);
        foreach (PreparedGoldenRoute route in routes)
        {
            CompositionExecutionResult baseline = await ExecutePlanAsync(route.Capability.CompiledComposition.Plan,
                route.Inputs, goldenCase, Path.GetFileName(workspace.Root));
            Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
            AssertGoldenContract(goldenCase, route.ExpectedView, baseline.OutputBytes.Span);
            foreach (IcRuleSelection selection in SelectRules(catalog, route, goldenCase))
            {
                IcRuleCompileRequest request = CompileRequest(catalog, selection, route, goldenCase);
                IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                    IcRuleCompiler.Compile(catalog, IcOverlayCandidate.Adopt(selection), request)).Value;
                CompositionExecutionResult actual = await ExecutePlanAsync(compiled.Plan, route.Inputs, goldenCase,
                    Path.GetFileName(workspace.Root));
                output.WriteLine($"{caseId} | overlay candidate | {actual.Status} | length={actual.OutputBytes.Length} | sha256={Hash(actual.OutputBytes.Span)}");
                Assert.All(actual.Issues, issue => output.WriteLine($"{issue.Code} | {issue.Message}"));
                Assert.Equal(CompositionExecutionStatus.Succeeded, actual.Status);
                AssertSameBytes(baseline.OutputBytes.Span, actual.OutputBytes.Span);
                AssertGoldenContract(goldenCase, route.ExpectedView, actual.OutputBytes.Span);
            }
        }
    }
}
