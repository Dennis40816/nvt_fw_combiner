// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Keeps route blockers when only an obsolete selection has been removed.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Each affected route retains exactly its runtime selection and its complete integrity refusal.</summary>
    [Theory]
    [InlineData(
        "nt51926-ctrlram-fw141-full-flash-256k",
        "nt51926-ctrlram-replace-fw141-runtime-cascade@nt51926-ctrlram-fw141-full-flash-256k",
        "nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade")]
    [InlineData(
        "nt51926-ctrlram-fw141-tp-work-240k",
        "nt51926-ctrlram-replace-fw141-runtime-cascade@nt51926-ctrlram-fw141-tp-work-240k",
        "nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade")]
    public void RemovedCascadeSelectionDoesNotRemoveRuntimeRouteOrIntegrityPin(
        string mapVariant, string bindingId, string layoutId)
    {
        IcCatalogProjection projection = Project();
        IcCatalogRouteAxes axes = new("NT51926", ExperienceIds.CtrlRamReplace, "2-plus-ic", mapVariant);
        IcCatalogRouteFacts route = Assert.Single(projection.Routes, candidate => candidate.Axes == axes);
        IcCatalogSelectedFacts selection = Assert.Single(route.Selections);
        CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
        CanonicalCapabilityPolicyRoute policy = Assert.Single(fixture.Policy.Routes, row => row.Identity == identity);

        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(
            projection with { Routes = [route] }, fixture.Policy with { Routes = [policy] });

        Assert.Equal(bindingId, selection.Identity.BindingId);
        Assert.Equal(layoutId, selection.Identity.LayoutId);
        Assert.Equal(
            "ctrlram-replace-for-nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade",
            selection.Identity.PlanId);
        Assert.False(result.Succeeded);
        Assert.Empty(result.Routes);
        IcCatalogIssue expected = new(IcCatalogIssueCode.UnknownIntegrity, axes);
        Assert.Equal(expected, Assert.Single(result.Issues));
        Assert.Contains(expected, IcCatalogCompatibilityComparison.BaselineIssues);
    }
}
