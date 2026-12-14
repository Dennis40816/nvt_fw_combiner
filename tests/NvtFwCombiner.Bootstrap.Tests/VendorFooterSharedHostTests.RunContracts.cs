// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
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
        fixture = fixture with { Intent = new VendorFooterIntent("inx", "inx-footer", "sha256") };
        fixture = fixture with { Started = fixture.Started.AddSeconds(advanceSeconds) };
        CompositionRunResult result = await BuildAsync(fixture, workspace, Bind(fixture));

        Assert.EndsWith("_" + date + ".bin", result.Report.Output.FileName, StringComparison.Ordinal);
        OutputNamingSummary naming = Assert.IsType<OutputNamingSummary>(result.Report.OutputNaming);
        Assert.Equal(result.Report.StartedAtUtc, naming.ResolvedAtUtc);
        Assert.Equal(date, Assert.Single(naming.Tokens, static token => token.TokenId == "date").Value);
        Assert.Equal(result.Report.StartedAtUtc.AddSeconds(2), result.Report.CompletedAtUtc);
        Assert.Equal(0x80010, result.Report.Output.Size);
        AssertCompleteFooterBytes([.. expectedPrefix, .. Convert.FromHexString(expectedHex)],
            File.ReadAllBytes(workspace.PathFor("output/" + result.Report.Output.FileName)));
    }

    /// <summary>Disabling the footer preserves the complete Golden through the publishing service.</summary>
    [Fact]
    public async Task FooterOffPublishesUnchangedCompleteGolden()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (FooterFixture fixture, byte[] expected) = GoldenFooterFixture(workspace, "51950-dp-256k", 0x40000);
        CompositionRunResult result = await BuildAsync(fixture, workspace, fixture.Host);

        Assert.Equal(expected.Length, result.Report.Output.Size);
        Assert.DoesNotContain(result.Report.Mutations, static mutation => mutation.Kind == CompositionOperationKind.AppendVendorFooter);
        AssertCompleteFooterBytes(expected, File.ReadAllBytes(workspace.PathFor("output/" + result.Report.Output.FileName)));
    }

    /// <summary>A route without the capability refuses the enabled intent before any output is published.</summary>
    [Fact]
    public void UndeclaredFooterRouteReturnsTypedRefusalAndPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false);
        AssertBlocked(fixture with { Intent = new("inx", "undeclared", "checksum32") },
            "profile.ic.vendor-footer.route-not-declared", workspace);
    }

    /// <summary>Host route identities that name different routes refuse the footer before any output is published.</summary>
    [Fact]
    public void SplitFooterRouteIdentityReturnsTypedRefusalAndPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false, declaredNaming: true);
        string namedRoute = Assert.IsType<string>(fixture.Host.OutputNamingAdmission?.RouteId);
        string otherRoute = Source.Catalog.Require().PublishedRoutes.First(route => route.RouteId != namedRoute &&
            route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge).RouteId;
        AssertBlocked(fixture with { RouteId = otherRoute }, "rule.vendor-footer.route-identity-mismatch", workspace);
    }

    /// <summary>An actual AB selection refuses the footer with its stable compilation error.</summary>
    [Fact]
    public void AbFooterRouteReturnsTypedRefusalBeforeExecution()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        FooterFixture fixture = CreateFooterFixture(workspace, 0x80000, "nt51951-standard-merge-512k", false);
        IcPublishedRoute route = Source.Catalog.Require().PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.AbMerge);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = Require(IcRuleSelector.Select(Source.Catalog.Require(), route.Publication.Axes.IcId,
            declaration.BindingId, declaration.Facts));

        IcFileResult<IcCompiledRulePlan>.Failure failure = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(Source.Catalog.Require(), selection, new IcRuleCompileRequest([], [], [])
            {
                RouteId = route.RouteId,
                FooterIntent = fixture.Intent,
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
