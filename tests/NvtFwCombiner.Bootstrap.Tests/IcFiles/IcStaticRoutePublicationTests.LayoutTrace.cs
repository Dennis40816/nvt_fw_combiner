// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Layout-scoped traces retain exact operation and validation membership.</summary>
public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>Neither layout may omit its active trace or consume the other layout's LDC trace.</summary>
    [Theory]
    [InlineData(0, "operations", "unscoped", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(1, "operations", "wrong-layout", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData(0, "operations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData(1, "operations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData(0, "operations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(1, "operations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(0, "validations", "unscoped", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(1, "validations", "wrong-layout", (int)IcFileErrorCode.MissingFact, "StaticTrace.Validations")]
    [InlineData(0, "validations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Validations")]
    [InlineData(1, "validations", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Validations")]
    [InlineData(0, "validations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(1, "validations", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData(0, "operations", "unknown-layout", (int)IcFileErrorCode.InvalidField, "StaticTrace.Layouts")]
    [InlineData(1, "validations", "unknown-layout", (int)IcFileErrorCode.InvalidField, "StaticTrace.Layouts")]
    public void LayoutTraceRequiresExactMembership(int selectionIndex, string field, string mutation, int code, string subject)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(subject);
        IcPublishedRoute row = fixture.Catalog.PublishedRoutes.First(static route =>
            route.Publication.Axes.IcId == "NT51928" && route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge);
        IcPublishedProfile profile = Assert.Single(row.Profiles);
        IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
        string layoutId = mutation == "unknown-layout" ? "undeclared-layout" : row.Publication.Selections[0].LayoutId;
        IcPublishedStaticTrace changedTrace = mutation is "missing" or "extra"
            ? MutateTrace(trace, field, mutation)
            : field == "operations"
                ? trace with
                {
                    Operations = trace.Operations.SetItem(2, trace.Operations[2] with
                    {
                        Layouts = mutation == "unscoped" ? [] : [layoutId],
                    }),
                }
                : trace with
                {
                    Validations = trace.Validations.SetItem(2, trace.Validations[2] with
                    {
                        Layouts = mutation == "unscoped" ? [] : [layoutId],
                    }),
                };
        IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = changedTrace }] };
        IcRuleCatalog catalog = fixture.Catalog with
        {
            PublishedRoutes = fixture.Catalog.PublishedRoutes.SetItem(fixture.Catalog.PublishedRoutes.IndexOf(row), changed),
        };
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[selectionIndex];

        IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.Select(
            catalog, "NT51928", declaration.BindingId, declaration.Facts)).Error;

        Assert.Equal((IcFileErrorCode)code, error.Code);
        Assert.Equal(subject, error.Subject);
    }
}
