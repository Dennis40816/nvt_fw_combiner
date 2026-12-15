// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates diagnostic bank mappings from product admission and preserves published processor reasons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {

        /// <summary>Bank-local runtime facts retain the trace of the exact selected CtrlRAM parent.</summary>
        [Fact]
        public void CtrlRamProcessorTraceRetainsRuntimeBankFacts()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route =>
                route.Publication.Axes.IcId == "NT51928" &&
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(Assert.Single(row.Profiles).StaticTrace);

            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, "NT51928", declaration.BindingId,
                declaration.Facts.SetItem("setting.banks", IcFactValue.String("b")))).Value;

            Assert.Equal(Assert.Single(trace.Operations).Reason, Assert.Single(selection.Plan.Steps).Reason);
        }

        /// <summary>Extra runtime facts cannot bypass the trace owner's exact operation membership check.</summary>
        [Fact]
        public void CtrlRamProcessorTraceRejectsMissingOperationWithRuntimeBankFacts()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route =>
                route.Publication.Axes.IcId == "NT51928" &&
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcPublishedProfile profile = Assert.Single(row.Profiles);
            IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
            IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = trace with { Operations = [] } }] };
            IcRuleCatalog catalog = Comparison.Products.Catalog with
            {
                PublishedRoutes = Comparison.Products.Catalog.PublishedRoutes.SetItem(Comparison.Products.Catalog.PublishedRoutes.IndexOf(row), changed),
            };

            IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(catalog, "NT51928", declaration.BindingId,
                declaration.Facts.SetItem("setting.banks", IcFactValue.String("b")));

            IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(result).Error;
            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("StaticTrace.Operations", error.Subject);
        }

    }

}
