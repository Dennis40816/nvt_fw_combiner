// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runtime cascade layouts retain their binding's mechanically mirrored V2 trace.</summary>
public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>A declared runtime count reuses the exact V2 operation identity, sequence and reason.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void RuntimeCascadeLayoutRetainsDeclaredTrace(string ic)
    {
        ArgumentNullException.ThrowIfNull(ic);
        IcPublishedRoute row = IcRuleRouteComparisonTests.CtrlRamCascadePublication(fixture.Catalog, ic);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        IcPublishedOperationTrace expected = Assert.Single(
            Assert.IsType<IcPublishedStaticTrace>(Assert.Single(row.Profiles).StaticTrace).Operations);

        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            fixture.Catalog, ic, declaration.BindingId, declaration.Facts.SetItem("ic-count", IcFactValue.Integer(6)))).Value;

        Assert.NotEqual(declaration.LayoutId, selection.Layout.Id);
        IcStep operation = Assert.Single(selection.Plan.Steps);
        Assert.Equal(expected.OperationId, operation.Id);
        Assert.Equal<int?>(expected.Sequence, operation.Sequence);
        Assert.Equal(expected.Reason, operation.Reason);
    }

    /// <summary>Runtime layouts still reject missing, wrong and extra mirrored operation identities.</summary>
    [Theory]
    [InlineData("NT51919", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51929", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51932", "missing", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51919", "wrong", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51929", "wrong", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51932", "wrong", (int)IcFileErrorCode.MissingFact, "StaticTrace.Operations")]
    [InlineData("NT51919", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData("NT51929", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    [InlineData("NT51932", "extra", (int)IcFileErrorCode.InvalidField, "StaticTrace.Extra")]
    public void RuntimeCascadeTraceRequiresExactMembership(string ic, string mutation, int code, string subject)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(subject);
        IcPublishedRoute row = IcRuleRouteComparisonTests.CtrlRamCascadePublication(fixture.Catalog, ic);
        IcPublishedProfile profile = Assert.Single(row.Profiles);
        IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
        IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = MutateTrace(trace, "operations", mutation) }] };
        IcRuleCatalog catalog = fixture.Catalog with
        {
            PublishedRoutes = fixture.Catalog.PublishedRoutes.SetItem(fixture.Catalog.PublishedRoutes.IndexOf(row), changed),
        };
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);

        IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(catalog, ic, declaration.BindingId,
            declaration.Facts.SetItem("ic-count", IcFactValue.Integer(6)));

        IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(result).Error;
        Assert.Equal((IcFileErrorCode)code, error.Code);
        Assert.Equal(subject, error.Subject);
    }
}
