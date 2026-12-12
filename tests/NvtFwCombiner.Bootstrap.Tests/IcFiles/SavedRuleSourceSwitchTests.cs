// Copyright (c) 2026. All rights reserved.

using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises Saved Rule compatibility across the real source switch without weakening parent matching.</summary>
public sealed partial class SavedRuleSourceSwitchTests(SavedRuleSourceSwitchFixture fixture) : IClassFixture<SavedRuleSourceSwitchFixture>
{
    /// <summary>The ADR 0091 earlier parent is admitted on IC while runtime source mixing refuses separately.</summary>
    [Fact]
    public async Task EarlierReplaceParentSurvivesSourceSwitchWithoutHashSubstitution()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleV121ParentBindingCompatibilityTests.EarlierReplaceRule();
        (string path, SavedRuleExecutionIdentity identity) = await SaveRuleAsync(fixture.V2, workspace, rule);
        string reference = workspace.Write("reference.bin", new byte[0x40000]);
        string source = workspace.Write("source.bin", [0xA5, 0x5A]);
        Dictionary<string, string> slots = new(StringComparer.Ordinal)
        {
            [fixture.Production.SavedRuleAuthoring.GetGeneralReplaceSavedRuleReferenceSlotId("NT51926")!] = reference,
            ["source-bin"] = source,
        };

        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> loaded = fixture.Production.SavedRuleAuthoring.LoadGeneralReplaceSavedRule(
            "NT51926", path, slots);
        Assert.True(loaded.IsValid, Describe(loaded.Issues));
        GeneralAuthoringSessionPreparation preparation = await GeneralWorkflowTestSupport.PrepareGeneralReplaceAsync(
            new CanonicalTestContext(fixture.Production), "NT51926", "single",
            new Dictionary<string, string>(StringComparer.Ordinal) { [CompositionSlotIds.ReplaceBase] = reference },
            loaded.Draft!, SavedRuleV121ParentBindingCompatibilityTests.TrustedPublishedPolicy(loaded),
            TestContext.Current.CancellationToken);

        Assert.Equal(identity, loaded.ExecutionIdentity);
        Assert.Equal(identity.Parent, loaded.ParentBinding);
        Assert.False(preparation.Succeeded);
        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, Assert.Single(preparation.Issues).Code);
    }

    /// <summary>An altered parent remains refused by the same exact matcher after the source switch.</summary>
    [Fact]
    public async Task IcHostStillRejectsAnUndeclaredParentHash()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = SavedRuleV121ParentBindingCompatibilityTests.EarlierReplaceRule();
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        parent["bundleContentHash"] = new string('0', 64);
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule);

        SavedRuleV2InspectionResult inspected = fixture.Ic.SavedRuleAuthoring.InspectSavedRuleV2(path);

        Assert.False(inspected.IsValid);
        Assert.Contains(inspected.Issues, static issue => issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid);
        Assert.Null(inspected.Identity);
    }

    /// <summary>A V2 source pin cannot silently authorize the newly published IC identity.</summary>
    [Fact]
    public void V2PolicyCannotAuthorizeTheIcPublication()
    {
        CapabilityCatalogLoadResult result = CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
            fixture.IcSource, () => fixture.V2Policy).Load(TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid, Assert.Single(result.Issues).Code);
    }

    /// <summary>The shared contract accepts an IC artifact and refuses it under V2 before identity comparison.</summary>
    [Fact]
    public void IcArtifactCannotBindToV2Publication()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.IcSource);
        CapabilityRouteIdentity identity = MergeIdentity();
        IcCatalogSelectionDeclaration declaration = Assert.Single(
            source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == identity.RouteId).Publication.Selections);
        V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(4, 0),
            [new V2ExplicitMappingInputBinding("source-1", "source", 1)],
            [new ExplicitMapping("source-map", 1, ExplicitMappingOperationKind.CopyRange,
                "source-1", new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage, new ByteRange(1, 1),
                OverlapPolicy.Reject, 1, "Synthetic source binding check.")]);
        BuiltInFirmwareSourceRefusal noncanonical = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            source.Compilation.CompileLogicalOutput(identity, declaration, request)).Refusal;
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
            Assert.IsType<IcPublishedPlanRefusal>(noncanonical.PlanBindingRefusal).Kind);
        V2LogicalOutputCompileRequest canonical = new(request.OutputInitializer,
            [new V2ExplicitMappingInputBinding("source-1", "source", 2)],
            [IcRuleRouteComparisonTests.GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))]);
        CompiledComposition compiled = source.Compilation.CompileLogicalOutput(identity, declaration, canonical).Require();
        CanonicalCapabilityCompilationContract ic = source.ReadDynamicRoute(identity).Require().CompilationContract;
        ic.ValidateCompilation(identity, compiled, MetadataPlanDefinition.Empty, null);
        ResolvedCapabilityRoute v2 = Assert.IsType<ResolvedCapabilityRoute>(fixture.V2.Catalog.ResolveDynamicRoute(identity.RouteId).Route);
        ResolvedCapabilityRoute current = Assert.IsType<ResolvedCapabilityRoute>(fixture.Production.Catalog.ResolveDynamicRoute(identity.RouteId).Route);
        ResolvedCapability accepted = current.BindCompilation(compiled);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() => v2.BindCompilation(accepted.CompiledComposition));

        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
        Assert.Equal(compiled.V2Details.Provenance.IcIdentity!.Tree, ic.IcSourceTree);
        Assert.Null(v2.CompilationContract.IcSourceTree);
    }

    private async Task AssertRetainedV2CompilationRefusedAsync(
        ActiveSessionSnapshot oldSession,
        GeneralMergeDraftState retainedDraft,
        CompositionHostServices icHost)
    {
        ResolvedCapability oldCapability = Assert.IsType<ResolvedCapability>(oldSession.ExactCapability);
        CompositionRunResult oldRun = await fixture.V2.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(oldSession,
                new Dictionary<string, string>(StringComparer.Ordinal), build: false),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(oldRun.Succeeded, CompositionRunReportJson.Serialize(oldRun));
        ResolvedCapabilityRoute icRoute = Assert.IsType<ResolvedCapabilityRoute>(icHost.Catalog.ResolveDynamicRoute(MergeIdentity().RouteId).Route);
        CompilationContextRefusalException boundRefusal = Assert.Throws<CompilationContextRefusalException>(
            () => icRoute.BindCompilation(oldCapability.CompiledComposition));
        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, boundRefusal.Code);
        Assert.Null(icHost.Catalog.ResolveCurrentCompilation(oldCapability.CompiledComposition, oldCapability));
        BuiltInGeneralAuthoringPlanner planner = new(fixture.IcSource, icHost.Catalog, icHost.Compiler,
            icHost.CompositionCapabilityExperience);
        GeneralMergeAuthoringPlanResult retained = planner.PlanGeneralMerge("NT51950", retainedDraft,
            retainedDraft.Mappings.Rows.ToDictionary(static row => row.MappingId, static _ => 1L, StringComparer.Ordinal), oldCapability);
        Assert.Null(retained.Plan);
        Assert.Equal("general-merge.v2-candidate.compilation-unexpected", Assert.Single(retained.Issues).Code);
    }

    private static async Task<(string Path, SavedRuleExecutionIdentity Identity)> SaveRuleAsync(
        CompositionHostServices host, TempWorkspace workspace, JsonObject rule)
    {
        string opened = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, rule, "opened.json");
        SavedRuleV2InspectionResult inspection = host.SavedRuleAuthoring.InspectSavedRuleV2(opened);
        Assert.True(inspection.IsValid, Describe(inspection.Issues));
        SavedRuleExecutionIdentity identity = Assert.IsType<SavedRuleExecutionIdentity>(inspection.Identity);
        SavedRuleLifecycleSnapshot lifecycle = new(identity, SavedRuleStorageKind.UserOwned, SavedRuleLifecycleState.Draft,
            hasApproval: false, hasEvidence: false, isTrusted: false);
        SavedRuleDocumentLifecycleUseCase useCase = new(new SavedRuleDocumentStorage([workspace.Root], []),
            new SavedRuleDocumentIdentityReader());
        string saved = workspace.PathFor("saved.json");

        SavedRuleDocumentSaveResult result = await useCase.SaveAsync(new SavedRuleDocumentSaveRequest(lifecycle, opened, saved,
            Encoding.UTF8.GetBytes(rule.ToJsonString())), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, string.Join(";", result.Decision.Issues));
        return (saved, identity);
    }

    private static CapabilityRouteIdentity MergeIdentity()
    {
        return new CapabilityRouteIdentity("NT51950", ExperienceIds.GeneralMerge, "not-applicable", "generic");
    }

    private static string Describe(IReadOnlyList<SavedRuleValidationIssue> issues)
    {
        return string.Join(";", issues.Select(static issue => issue.Code + ": " + issue.Message));
    }
}
