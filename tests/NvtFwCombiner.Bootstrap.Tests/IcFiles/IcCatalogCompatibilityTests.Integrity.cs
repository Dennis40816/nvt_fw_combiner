// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks rule-scoped preservation without relaxing unknown-integrity policy.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>A proved Standard binding can join its original support decision.</summary>
    [Fact]
    public void PreservedHeaderJoinsOnlyItsSelectedRulePlan()
    {
        IcCatalogProjection projection = Project();
        IcCatalogRouteFacts route = Assert.Single(projection.Routes, static row =>
            row.Axes.IcId == "NT51926" && row.Axes.WorkflowId == "standard-merge" &&
            row.Axes.MapVariant == "nt51926-standard-merge-256k");
        CanonicalCapabilityPolicyRoute policy = Assert.Single(fixture.Policy.Routes, row =>
            row.Identity.IcId == route.Axes.IcId && row.Identity.WorkflowId == route.Axes.WorkflowId &&
            row.Identity.MapVariant == route.Axes.MapVariant && row.Identity.IcCountVariant == route.Axes.IcCountVariant);
        IcCatalogSelectedFacts selection = Assert.Single(route.Selections);

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(
            projection with { Routes = [route] }, fixture.Policy with { Routes = [policy] });

        Assert.Equal("preserve", Assert.Single(selection.Layout.Integrity, static item => item.Id == "header-crc").Kind);
        Assert.Equal("unknown", Assert.Single(fixture.Catalog.Ics[selection.Identity.Document.SourcePath].Layouts[selection.Layout.Id].Integrity,
            static item => item.Id == "header-crc").Kind);
        Assert.True(result.Succeeded);
        Assert.Empty(result.Issues);
        Assert.Equal(policy, Assert.Single(result.Routes).Policy);
    }
}
