// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Naming and footer retain one captured local instant even when execution crosses the minute and date edge.</summary>
    [Theory]
    [InlineData(0, "20261206", "20261206235959043266FAE200000000")]
    [InlineData(2, "20261207", "20261207000001043266FAE200000000")]
    public async Task NameAndIndependentFooterShareCapturedInstant(int advanceSeconds, string date, string expectedHex)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(expectedHex);
        using TempWorkspace workspace = TempWorkspace.Create();
        (FooterFixture fixture, byte[] expectedPrefix) = GoldenFooterFixture(workspace, "51951-dp-512k", 0x80000, declaredNaming: true);
        fixture = fixture with { Request = fixture.Request with { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "sha256") } };
        fixture.Clock.Advance(TimeSpan.FromSeconds(advanceSeconds));
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace,
            onRuntime: () => fixture.Clock.Advance(TimeSpan.FromSeconds(2)));
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.EndsWith("_" + date + ".bin", result.Report.OutputName, StringComparison.Ordinal);
        OutputNamingSummary naming = Assert.IsType<OutputNamingSummary>(result.Report.Naming);
        Assert.Equal(result.Report.StartedAtUtc, naming.ResolvedAtUtc);
        Assert.Equal(date, Assert.Single(naming.Tokens, static token => token.TokenId == "date").Value);
        Assert.Equal(2, fixture.Clock.UtcNowReads); // One capture and one completion timestamp for the report.
        Assert.Equal(0x80010, result.Receipt.OutputSize);
        AssertCompleteFooterBytes([.. expectedPrefix, .. Convert.FromHexString(expectedHex)],
            File.ReadAllBytes(workspace.PathFor("output/" + result.Report.OutputName)));
    }

    /// <summary>Disabling the footer preserves the complete Golden through the publishing service.</summary>
    [Fact]
    public async Task FooterOffPublishesUnchangedCompleteGolden()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (FooterFixture fixture, byte[] expected) = GoldenFooterFixture(workspace, "51950-dp-256k", 0x40000);
        fixture = fixture with { Request = fixture.Request with { FooterIntent = null } };
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal(expected.Length, result.Receipt.OutputSize);
        Assert.DoesNotContain(result.Report.Mutations, static mutation => mutation.OperationKind == CompositionOperationKind.AppendVendorFooter);
        AssertCompleteFooterBytes(expected, File.ReadAllBytes(workspace.PathFor("output/" + result.Report.OutputName)));
    }

    /// <summary>A route without the capability refuses the enabled intent before any output is published.</summary>
    [Fact]
    public async Task UndeclaredFooterRouteReturnsTypedRefusalAndPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false);
        fixture = fixture with { Catalog = fixture.Catalog with { VendorCapabilities = [] } };
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("profile.ic.vendor-footer.route-not-declared", result.Subject);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    /// <summary>Host route identities that name different routes refuse the footer before any output is published.</summary>
    [Fact]
    public async Task SplitFooterRouteIdentityReturnsTypedRefusalAndPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false, declaredNaming: true);
        string namedRoute = Assert.IsType<string>(fixture.Runtime.Request.OutputNamingAdmission?.RouteId);
        string otherRoute = fixture.Catalog.PublishedRoutes.First(route => route.RouteId != namedRoute &&
            route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge).RouteId;
        fixture = fixture with
        {
            Runtime = fixture.Runtime with { Compilation = fixture.Runtime.Compilation with { RouteId = otherRoute } },
        };
        (RuleRunApplicationStages stages, _) = FooterStages(fixture, workspace);
        using RuleRunService service = new(stages, fixture.Clock);

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(
            await service.RunAsync(fixture.Request, TestContext.Current.CancellationToken));

        Assert.Equal("rule.vendor-footer.route-identity-mismatch", result.Code);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    /// <summary>An actual AB selection refuses the footer with its stable compilation error.</summary>
    [Fact]
    public void AbFooterRouteReturnsTypedRefusalBeforeExecution()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false);
        IcPublishedRoute route = fixture.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.AbMerge);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = Require(IcRuleSelector.Select(fixture.Catalog, route.Publication.Axes.IcId,
            declaration.BindingId, declaration.Facts));

        IcFileResult<IcCompiledRulePlan>.Failure failure = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(fixture.Catalog, selection, new IcRuleCompileRequest([], [], [])
            {
                RouteId = route.RouteId,
                FooterIntent = fixture.Request.FooterIntent,
            }));

        Assert.Equal(IcFileErrorCode.InvalidCompilation, failure.Error.Code);
        Assert.Equal("profile.ic.vendor-footer.route-not-declared", failure.Error.Subject);
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }

    private static CompositionRunRequest WithDeclaredFooterNaming(CompositionRunRequest original,
        CompiledOutputNamingRequirement naming, string routeId)
    {
        V2CompiledCompositionDetails details = original.CompiledComposition.V2Details;
        CompiledComposition composition = CompiledComposition.CreateV2RuntimeExecutable(original.CompiledComposition.Plan,
            new V2CompiledCompositionDetails(details.ProfileId, details.ProfileVersion, details.ExperienceId,
                details.CompositionKind, details.Provenance, details.InputContract, details.RegionAccessContract,
                naming, details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab));
        // This clock contract has an explicitly empty metadata publication. Version tokens use
        // their declared missing-value placeholders; the production renderer still owns the date.
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([]).Resolve(new ResolutionToken("footer-clock-publication"));
        MetadataInspectionSnapshot snapshot = new(plan.ResolutionToken, []);
        AcceptedOutputNamingInspection inspection = new(routeId, composition.CompilationFingerprint, plan, snapshot);
        OutputNamingAdmissionIdentity admission = new(routeId, composition.CompilationFingerprint, plan.ResolutionToken, snapshot.AuthoringRevision);
        return new CompositionRunRequest(original.RunId, composition, original.ArtifactBindings.Values,
            naming.FileNameTemplate, outputNamingInspection: inspection, outputNamingAdmission: admission);
    }
}
