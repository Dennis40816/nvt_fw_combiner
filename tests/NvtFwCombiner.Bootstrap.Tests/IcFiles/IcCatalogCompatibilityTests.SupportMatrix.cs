// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins the shipped IC, workflow, count declarations and support states independently.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Adding, removing or changing a published support combination requires updating the fixed table.</summary>
    [Fact]
    public void SupportMatrixPinsEveryPublishedIcModeCountAndSupportState()
    {
        // Count tokens preserve exact, bounded, unbounded and selector-free declarations.
        // Topology bounds also pin the single-chip limit of selector-free NT51928BT.
        (string Ic, string Mode, string Count, long Minimum, long? Maximum, string Support)[] expected =
        [
            ("NT51917", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51917", "ctrlram-replace", "2-ic", 1, null, "supported"),
            ("NT51917", "ctrlram-replace", "3-ic", 1, null, "supported"),
            ("NT51917", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51917", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51919", "ab-merge", "selector-free", 1, null, "supported"),
            ("NT51919", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51919", "ctrlram-replace", "2-8-ic", 1, null, "supported"),
            ("NT51919", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51919", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51923", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51923", "ctrlram-replace", "2-plus-ic", 1, null, "supported"),
            ("NT51923", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51923", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51925", "ctrlram-replace", "1-ic", 1, null, "executable-candidate"),
            ("NT51925", "ctrlram-replace", "2-plus-ic", 1, null, "executable-candidate"),
            ("NT51925", "standard-merge", "selector-free", 1, null, "executable-candidate"),
            ("NT51926", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51926", "ctrlram-replace", "2-plus-ic", 1, null, "supported"),
            ("NT51926", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51926", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51927", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51927", "ctrlram-replace", "2-ic", 1, null, "supported"),
            ("NT51927", "ctrlram-replace", "3-ic", 1, null, "supported"),
            ("NT51927", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51927", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51928", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51928", "ctrlram-replace", "2-ic", 1, null, "supported"),
            ("NT51928", "ctrlram-replace", "3-ic", 1, null, "supported"),
            ("NT51928", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51928", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51928BT", "standard-merge", "selector-free", 1, 1, "executable-candidate"),
            ("NT51929", "ab-merge", "selector-free", 1, null, "supported"),
            ("NT51929", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51929", "ctrlram-replace", "2-8-ic", 1, null, "supported"),
            ("NT51929", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51929", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51932", "ab-merge", "selector-free", 1, null, "supported"),
            ("NT51932", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51932", "ctrlram-replace", "2-8-ic", 1, null, "supported"),
            ("NT51932", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51932", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51950", "ab-merge", "1-ic", 1, null, "executable-candidate"),
            ("NT51950", "ab-merge", "2-plus-ic", 1, null, "executable-candidate"),
            ("NT51950", "ctrlram-replace", "1-ic", 1, null, "executable-candidate"),
            ("NT51950", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51950", "ctrlram-replace", "2-ic", 1, null, "executable-candidate"),
            ("NT51950", "ctrlram-replace", "2-ic", 1, null, "supported"),
            ("NT51950", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51950", "standard-merge", "selector-free", 1, null, "supported"),
            ("NT51951", "ab-merge", "selector-free", 1, null, "executable-candidate"),
            ("NT51951", "ctrlram-replace", "1-ic", 1, null, "executable-candidate"),
            ("NT51951", "ctrlram-replace", "1-ic", 1, null, "supported"),
            ("NT51951", "ctrlram-replace", "2-ic", 1, null, "executable-candidate"),
            ("NT51951", "ctrlram-replace", "2-ic", 1, null, "supported"),
            ("NT51951", "customized-merge", "not-applicable", 1, null, "executable-candidate"),
            ("NT51951", "standard-merge", "selector-free", 1, null, "supported"),
        ];
        IEnumerable<(string Ic, string Mode, string Count, long Minimum, long? Maximum, string Support)> actual =
            fixture.Catalog.PublishedRoutes.SelectMany(route => route.Profiles.Select(profile =>
            {
                IcCatalogRouteAxes axes = route.Publication.Axes;
                IcTopology topology = Assert.IsType<IcTopology>(fixture.Catalog.Ics.Values.First(ic =>
                    ic.IcIds.Contains(axes.IcId, StringComparer.Ordinal)).Topology);
                return (axes.IcId, axes.WorkflowId, axes.IcCountVariant,
                    topology.MinimumCount, topology.MaximumCount, profile.Promotion.Stage);
            })).Distinct();

        Assert.Equal(expected.Order(), actual.Order());
    }
}
