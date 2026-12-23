// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers current IC Saved Rule persistence independently of retained V2 compilation.</summary>
public sealed partial class SavedRuleSourceSwitchTests
{
    /// <summary>Current IC identity survives a real save while retained V2 compilation cannot resolve or plan on IC.</summary>
    [Fact]
    public async Task CurrentIcSavedMergeReloadsUnchangedAndRefusesRetainedV2Compilation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleCliCommandTests.WithCurrentGeneralMergeParent(
            SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject(fillByte: 0), fixture.IcSource);
        (string path, SavedRuleExecutionIdentity identity) = await SaveRuleAsync(fixture.Production, workspace, rule);
        SavedRuleV2InspectionResult inspected = fixture.Production.SavedRuleAuthoring.InspectSavedRuleV2(path);

        Assert.True(inspected.IsValid, Describe(inspected.Issues));
        Assert.Equal(identity, inspected.Identity);
        Assert.Equal(Assert.IsType<IcBuiltInFirmwareSource>(fixture.IcSource)
            .ReadGeneralMergeParent("NT51950").Require().ParentBinding, identity.Parent);

        string source = workspace.Write("source.bin", [0x31]);
        GeneralMergeDraftState retainedDraft = GeneralTestDraftFactory.CreateMergeDraft("4",
            [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("source-bin", source, "0", "1", "1")], "0x00");
        GeneralAuthoringSessionPreparation preparation = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            new CanonicalTestContext(fixture.Production), "NT51950", retainedDraft, TestContext.Current.CancellationToken);
        Assert.True(preparation.Succeeded, string.Join(";", preparation.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(preparation.AcceptedSession);
        ResolvedCapability current = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        CompositionRunResult run = Assert.IsType<CompositionRunResult>(await fixture.Production.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        JsonObject expected = StoredGeneralMergeExpectations.Get(nameof(CurrentIcSavedMergeReloadsUnchangedAndRefusesRetainedV2Compilation),
            "route=NT51950-general-merge-retained-v2");
        StoredGeneralMergeExpectations.Equal(expected, "v2RunSucceeded", run.Succeeded);
        StoredGeneralMergeExpectations.Equal(expected, "v2RunStatus", run.Status.ToString());
        StoredGeneralMergeExpectations.Equal(expected, "v2OutcomeStatus", run.OutcomeStatus);
        StoredGeneralMergeExpectations.Equal(expected, "v2OutputFileName", run.OutputFileName);
        StoredGeneralMergeExpectations.Equal(expected, "v2OutputLength", run.OutputBytes.Length);
        StoredGeneralMergeExpectations.Equal(expected, "v2OutputSha256", CanonicalSha256.Compute(run.OutputBytes.Span));
        StoredGeneralMergeExpectations.Equal(expected, "v2RunIssueCodes", run.Report.Issues.Select(static issue => issue.Code).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "v2RulePlanFingerprint", CompiledComposition.FingerprintRulePlan(current.CompiledComposition.Plan));
        StoredGeneralMergeExpectations.Equal(expected, "v2Eligibility", current.CompiledComposition.Eligibility.ToString());

        ResolvedCapability retained = RetainBundleSource(current, expected["v2CapabilityFingerprint"]!.GetValue<string>());
        ResolvedCapabilityRoute route = Assert.IsType<ResolvedCapabilityRoute>(
            fixture.Production.Catalog.ResolveDynamicRoute(MergeIdentity().RouteId).Route);
        string? refusalCode = null;
        try
        {
            _ = route.BindCompilation(retained.CompiledComposition);
        }
        catch (CompilationContextRefusalException refusal)
        {
            refusalCode = refusal.Code;
        }
        StoredGeneralMergeExpectations.Equal(expected, "icBindRefusalCode", refusalCode);
        Assert.Null(fixture.Production.Catalog.ResolveCurrentCompilation(retained.CompiledComposition, retained));
        BuiltInGeneralAuthoringPlanner planner = new(fixture.IcSource, fixture.Production.Catalog,
            fixture.Production.Compiler, fixture.Production.CompositionCapabilityExperience);
        GeneralMergeAuthoringPlanResult result = planner.PlanGeneralMerge("NT51950", retainedDraft,
            retainedDraft.Mappings.Rows.ToDictionary(static row => row.MappingId, static _ => 1L, StringComparer.Ordinal), retained);
        StoredGeneralMergeExpectations.Equal(expected, "icPlannerPlanIsNull", result.Plan is null);
        StoredGeneralMergeExpectations.Equal(expected, "icPlannerRefusalIssueCodes", result.Issues.Select(static issue => issue.Code).ToArray());
    }

    private static ResolvedCapability RetainBundleSource(ResolvedCapability current, string retainedFingerprint)
    {
        const string family = "synthetic-retained-general-merge";
        string hash = new('c', 64);
        V2CompiledCompositionDetails source = current.CompiledComposition.V2Details;
        V2CompilationProvenance provenance = new(
            new ProfileBundleIdentity("synthetic-retained-bundle", "1.0.0", hash, "synthetic-retained-trust"),
            new ProfileBundleEntryIdentity("synthetic-retained-entry", hash),
            new LogicalOutputV2CompilationContext(family, "1.0.0", hash, current.Identity.IcId),
            source.Provenance.Promotion, ["synthetic-retained-source"], [], []);
        CompiledComposition retained = CompiledComposition.CreateV2(current.CompiledComposition.Plan,
            new V2CompiledCompositionDetails(source.ProfileId, source.ProfileVersion, source.ExperienceId,
                source.CompositionKind, provenance, source.InputContract, source.RegionAccessContract,
                source.OutputNamingRequirement));
        CanonicalCapabilityCompilationContract contract = new(source.ProfileId, source.ProfileVersion, hash,
            ["generic"], CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
            [$"family:{family}"], allowsLogicalOutput: true);
        return new ResolvedCapability(current.Identity, retainedFingerprint, retained,
            CanonicalCapabilityCatalogMigrationTests.Rebind(current.Authoring, retainedFingerprint),
            CanonicalCapabilityCatalogMigrationTests.Rebind(current.Publication, retainedFingerprint),
            CanonicalCapabilityCatalogMigrationTests.Rebind(current.Evidence, retainedFingerprint),
            current.MetadataPlan, current.ResolutionToken,
            contract).BindGeneralExecutionPlan(current.GeneralExecutionPlan!);
    }
}
