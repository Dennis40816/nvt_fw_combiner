// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Immutable publication results are shared locally without weakening admission.</summary>
public sealed class IcPublicationSharingTests
{
    /// <summary>Concurrent IC reads share one available or refused result within their publication.</summary>
    [Theory]
    [InlineData("NT51923", false)]
    [InlineData("NT51929", false)]
    [InlineData("NT00000", false)]
    [InlineData("NT51923", true)]
    public async Task CtrlRamEndFlagResultsAreSharedPerPublication(string icId, bool refuse)
    {
        IcBuiltInFirmwareSource baseline = new(BuiltInIcTreeSource.Instance);
        CanonicalCapabilityPolicySnapshot policy = refuse ? baseline.Policy with { Routes = [] } : baseline.Policy;
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: policy);
        IcBuiltInFirmwareSource independent = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: policy);

        BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>[] results = await Task.WhenAll(
            Enumerable.Range(0, 16).Select(_ => Task.Run(() => source.ReadCtrlRamBaseNvtEndFlag(icId),
                TestContext.Current.CancellationToken)));

        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equal(refuse, results[0] is BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused);
        Assert.NotSame(results[0], source.ReadCtrlRamBaseNvtEndFlag("NT51925"));
        BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> fresh = independent.ReadCtrlRamBaseNvtEndFlag(icId);
        Assert.NotSame(results[0], fresh);
        Assert.Equivalent(fresh, results[0], strict: true);
    }

    /// <summary>Concurrent readers share one result equal to an independently parsed complete envelope.</summary>
    [Fact]
    public async Task SharedPostbuildProfilesEqualFreshProjection()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcRuleCatalog catalog = source.Catalog.Require();
        IcDisclosurePostbuildEnvelope envelope = Assert.Single(catalog.Ics.Values
            .Select(static ic => ic.DisclosurePostbuild).OfType<IcDisclosurePostbuildEnvelope>());
        IReadOnlyList<LegacyCombinerPostbuildProfile> expected = BuiltInPostbuildProfileCatalog.Load(
            Encoding.UTF8.GetBytes(envelope.DocumentJson), envelope.SourceContentHash);

        BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>[] results =
            await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(
                source.Publication.ReadPostbuildProfiles, TestContext.Current.CancellationToken)));

        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equivalent(expected, results[0].Require(), strict: true);
    }

    /// <summary>Missing and malformed envelopes retain their exact typed refusal on every read.</summary>
    [Theory]
    [InlineData(false, "Dynamic.Publication.PostbuildDeclaration")]
    [InlineData(true, "Dynamic.Publication.PostbuildEnvelope")]
    public void InvalidPostbuildEnvelopeIsAlwaysRefused(bool malformed, string fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcRuleCatalog catalog = source.Catalog.Require();
        KeyValuePair<string, IcFacts> owner = Assert.Single(catalog.Ics,
            static pair => pair.Value.DisclosurePostbuild is not null);
        IcFacts changed = owner.Value with
        {
            DisclosurePostbuild = malformed
                ? owner.Value.DisclosurePostbuild! with { SourceContentHash = new string('0', 64) }
                : null,
        };
        IcRuleCatalog invalid = catalog with { Ics = catalog.Ics.SetItem(owner.Key, changed) };
        IcBuiltInFirmwarePublication publication = CreatePublication(source, invalid, source.Policy);
        IcPublishedRoute row = catalog.PublishedRoutes.First(static row =>
            row.Publication.Axes.IcId == "NT51917" && row.Publication.Axes.WorkflowId == "ctrlram-replace" && row.Profiles.Length == 1);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, row.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;

        BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> first = publication.ReadPostbuildProfiles();
        BuiltInFirmwareSourceRefusal expected = Assert.IsType<
            BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>.Refused>(first).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, expected.Kind);
        Assert.Equal(fact, expected.Fact);
        Assert.All(Enumerable.Range(0, 7), _ =>
        {
            Assert.Same(first, publication.ReadPostbuildProfiles());
            BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> result =
                publication.ReadDynamicPostbuild(selection, row.Publication.Axes.IcId);
            Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused>(result).Refusal);
            Assert.Equivalent(first.GetIssues(), result.GetIssues(), strict: true);
        });
    }

    /// <summary>Missing routes and changed axes are refused repeatedly with the original reason.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MalformedAssociationIsAlwaysRefused(bool changeAxes)
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        CanonicalCapabilityPolicySnapshot policy = source.Policy;
        CanonicalCapabilityPolicyRoute first = policy.Routes[0];
        CanonicalCapabilityPolicySnapshot invalid = policy with
        {
            Routes = changeAxes
                ? [first with { Identity = new CapabilityRouteIdentity(first.Identity.IcId, first.Identity.WorkflowId, first.Identity.IcCountVariant, "unpublished-map") }, .. policy.Routes.Skip(1)]
                : [],
        };
        IcBuiltInFirmwarePublication publication = CreatePublication(source, source.Catalog.Require(), invalid);
        BuiltInFirmwareSourceRefusal?[] results = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(
            publication.ValidateDeclaredAssociation, TestContext.Current.CancellationToken)));
        BuiltInFirmwareSourceRefusal expected = Assert.IsType<BuiltInFirmwareSourceRefusal>(results[0]);
        Assert.All(results, result => Assert.Same(expected, result));
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, expected.Kind);
        Assert.Equal("Routes.CanonicalAssociation", expected.Fact);
        Assert.All(Enumerable.Range(0, 7), _ => Assert.Same(expected, publication.ValidateDeclaredAssociation()));
        Assert.Equivalent(expected, CreatePublication(source, source.Catalog.Require(), invalid).ValidateDeclaredAssociation(), strict: true);
        Assert.Null(source.Publication.ValidateDeclaredAssociation());
    }

    /// <summary>Independent captures and policies never adopt another source's results.</summary>
    [Fact]
    public void IndependentSourcesRetainSeparateResultsAndPolicies()
    {
        IcBuiltInFirmwareSource first = new(new BuiltInIcTreeSource(BuiltInIcTreeSource.AssemblyAccess()));
        IcBuiltInFirmwareSource second = new(new BuiltInIcTreeSource(BuiltInIcTreeSource.AssemblyAccess()),
            diagnosticPolicy: first.Policy with { Routes = [] });

        Assert.Null(first.Publication.ValidateDeclaredAssociation());
        Assert.NotNull(second.Publication.ValidateDeclaredAssociation());
        Assert.Null(first.Publication.ValidateDeclaredAssociation());
        Assert.NotSame(first.Capture.Capture, second.Capture.Capture);
        BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> firstProfiles = first.Publication.ReadPostbuildProfiles();
        BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> secondProfiles = second.Publication.ReadPostbuildProfiles();
        Assert.NotSame(firstProfiles, secondProfiles);
        Assert.NotSame(firstProfiles.Require(), secondProfiles.Require());
        Assert.Equivalent(firstProfiles.Require(), secondProfiles.Require(), strict: true);
        LegacyCombinerPostbuildProfile profile = firstProfiles.Require()[0];
        Assert.Same(profile, first.ReadPostbuildProfile(profile.ProcessorId).Require());
        Assert.Same(secondProfiles.Require()[0], second.ReadPostbuildProfile(profile.ProcessorId).Require());
    }

    /// <summary>Explicit diagnostic publications retain their policy-independent association behavior.</summary>
    [Fact]
    public void DiagnosticPublicationDoesNotReadCanonicalPolicy()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcBuiltInFirmwarePublication publication = new(source.Catalog.Require(), source.Capture.Capture!,
            new Lazy<CanonicalCapabilityPolicySnapshot>(() => throw new InvalidOperationException("No canonical policy for a diagnostic publication.")),
            []);

        Assert.Null(publication.ValidateDeclaredAssociation());
        Assert.Null(publication.ValidateDeclaredAssociation());
    }

    private static IcBuiltInFirmwarePublication CreatePublication(
        IcBuiltInFirmwareSource source, IcRuleCatalog catalog, CanonicalCapabilityPolicySnapshot policy)
    {
        return new IcBuiltInFirmwarePublication(catalog, source.Capture.Capture!, new(() => policy), default);
    }
}
