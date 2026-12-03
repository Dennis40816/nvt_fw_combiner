// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Locks the host refusal shape and the request-owned logical output prerequisite.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>A changed non-request fact retains the host's stale selection diagnostic.</summary>
    [Fact]
    public void HostRuntimeStaleFactRetainsItsPublishedSelectionRefusal()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcPublishedRoute route = source.Catalog.Require().PublishedRoutes.First(static row =>
            row.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        CapabilityRouteIdentity identity = new(route.Publication.Axes.IcId, route.Publication.Axes.WorkflowId,
            route.Publication.Axes.IcCountVariant, route.Publication.Axes.MapVariant);
        Assert.False(route.RequestFacts.Contains("ic-count", StringComparer.Ordinal));
        ImmutableDictionary<string, IcFactValue> runtimeFacts = declaration.Facts.SetItem("ic-count",
            IcFactValue.Integer(IcRuleSelector.ParseInteger(declaration.Facts["ic-count"]) + 1));

        BuiltInFirmwareSourceResult<CompiledComposition> result = source.CompileDynamicRequest(
            identity, declaration, RuntimeRequest(1, 0), runtimeFacts: runtimeFacts);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Dynamic.ExactPublishedSelection", refusal.Fact);
        CompositionIssue expected = new("profile.v2.selection.stale", "The declaration does not belong to the current IC selection.");
        Assert.Equivalent(expected, Assert.Single(refusal.CompilationIssues), strict: true);
        Assert.Equivalent(expected, Assert.Single(result.GetIssues()), strict: true);
    }

    /// <summary>Neither omitted nor empty request facts may reuse the published sample length.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RuntimeLogicalOutputRequiresAnExplicitRequestedLength(bool emptyFacts)
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcRuntimePlanAuthority authority = new(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId);
        ImmutableDictionary<string, IcFactValue>? facts = emptyFacts ? [] : null;

        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source, authority, RuntimeRequest(1, 0), facts)).Error;

        Assert.Equal(new IcFileError(IcFileErrorCode.MissingFact, new SourceMark(1, 1, declaration.SourcePath),
            "setting.requested-output-length"), error);
    }

    private static ImmutableDictionary<string, IcFactValue> RuntimeOutputFacts(IcCatalogSelectionDeclaration declaration)
    {
        return ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length",
            declaration.Facts["setting.requested-output-length"]);
    }
}
