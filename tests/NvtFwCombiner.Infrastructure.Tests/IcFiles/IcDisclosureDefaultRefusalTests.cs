// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Summary defaults require an applicable declared input selection.</summary>
public sealed class IcDisclosureDefaultRefusalTests
{
    /// <summary>Two published selections cannot invent a default when the declared DP group is inapplicable.</summary>
    [Fact]
    public void TwoSelectionsWithoutDeclaredDefaultAreRefused()
    {
        IcTreeResourceFixture resources = new();
        const string path = "rules/ab-merge.nt51929.yaml";
        string original = Encoding.UTF8.GetString(resources.Resources[BuiltInIcTreeSource.ResourcePrefix + path]);
        string changed = original.Replace("applicable: [\"dp-ab-input\"]", "applicable: []", StringComparison.Ordinal);
        Assert.NotEqual(original, changed);
        resources.ReplaceAndResealTree(path, changed);
        IcBuiltInFirmwareSource source = new(resources.Source());
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, static route =>
            route.Publication.Axes.IcId == "NT51919" && route.Publication.Axes.WorkflowId == "ab-merge");
        Assert.Equal(2, row.Publication.Selections.Length);
        IcDisclosureSummaryReference reference = Assert.Single(catalog.Ics.Values.SelectMany(static ic => ic.Disclosure)
            .Where(static declaration => declaration.IcId == "NT51919")
            .SelectMany(static declaration => declaration.Summaries ?? []), static summary => summary.WorkflowId == "ab-merge");

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Refused>(
            source.ReadDeclaredSummary("NT51919", reference, [], [])).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.ProfileSummaryDeclarations", refusal.Fact);
    }
}
