// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the approved nonbank cascade count interval against V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {

        /// <summary>Count nine remains outside the declared binding and retains its complete typed refusal.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void CtrlRamCascadeCountNineRetainsDeclaredRangeRefusal(string ic)
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(row.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(9));
            IcFileError expected = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
                IcRuleSelector.Select(catalog, ic, declaration.BindingId, facts)).Error;

            BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<IcRuleSelection>.Refused>(
                source.Compilation.SelectDynamicDeclaration(identity, declaration, facts, out _)).Refusal;

            Assert.Equal(IcFileErrorCode.NoVariant, expected.Code);
            Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
                expected.Subject ?? "Dynamic.Compilation", expected), actual);
        }

        /// <summary>Count preservation cannot authorize an additional runtime fact, even one repeating its published value.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void CtrlRamCascadeCountRefusesNonCountRuntimeChange(string ic)
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute row = CtrlRamCascadePublication(catalog, ic);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ImmutableDictionary<string, IcFactValue> changes = ImmutableDictionary<string, IcFactValue>.Empty
                .Add("ic-count", IcFactValue.Integer(3))
                .Add("fields.common-fw-version", declaration.Facts["fields.common-fw-version"]);

            IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
                IcRuleSelector.SelectPublished(catalog, row, declaration, changes)).Error;

            Assert.Equal(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), "profile.v2.selection.stale"), error);
        }
    }

    internal static IcPublishedRoute CtrlRamCascadePublication(IcRuleCatalog catalog, string ic)
    {
        return Assert.Single(catalog.PublishedRoutes, row => row.Publication.Axes.IcId == ic &&
            row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && row.Publication.Axes.IcCountVariant == "2-8-ic" &&
            row.Profiles.Length == 1);
    }
}
