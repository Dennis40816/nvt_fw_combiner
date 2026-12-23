// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares every dynamic publication independently of executable-plan comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Each form has complete declared publication facts without changing the static-route census.</summary>
        [Fact]
        public void DynamicPublicationCensusCoversAllThreeForms()
        {
            // Counterparts and number-input modes cover the 52 ordinary CtrlRAM forms.
            Assert.Equal(52, Comparison.Products.Catalog.PublishedRoutes.Count(static route =>
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && route.Profiles.Length == 1));
            // Each AB form additionally declares its composite profile and version.
            Assert.Equal(10, Comparison.Products.Catalog.PublishedRoutes.Count(static route =>
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && route.Profiles.Length == 2));
            // Logical family and fixed number-input-mode facts close the General publication gates.
            Assert.Equal(10, Comparison.Products.Catalog.PublishedRoutes.Count(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge));
            // Each workflow gets its own publication shape.
            Assert.All(Comparison.Products.Catalog.PublishedRoutes, static route => Assert.True(
                route.DynamicPublication is null ||
                (route.DynamicPublication is IcReferencePublication && route.Traits.IsCtrlRam) ||
                (route.DynamicPublication is IcLogicalPublication && route.Traits.IsLogical)));
        }
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {

        /// <summary>Repeated projections retain one source-owned map instance required by metadata admission.</summary>
        [Fact]
        public void DynamicMetadataRetainsOneSourceSnapshot()
        {
            NvtFwCombiner.Domain.Firmware.FirmwareImageMap first = Comparison.Products.DynamicSource.CreateFullImageMetadataPlans().Require()
                .SelectMany(static plan => plan.Entries).First().ImageMap;
            NvtFwCombiner.Domain.Firmware.FirmwareImageMap second = Comparison.Products.DynamicSource.CreateFullImageMetadataPlans().Require()
                .SelectMany(static plan => plan.Entries).First().ImageMap;

            Assert.Same(first, second);
        }
    }

}
