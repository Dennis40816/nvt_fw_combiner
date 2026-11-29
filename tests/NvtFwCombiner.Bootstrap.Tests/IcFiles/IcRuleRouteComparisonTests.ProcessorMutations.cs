// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves processor declaration mutations remain independent of the compiled product.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Identity, tool binding and unused write authority cannot be copied back from the product.</summary>
    [Theory]
    [InlineData("processorId")]
    [InlineData("toolBindingId")]
    [InlineData("declaredWrites")]
    public void ChangedIcProcessorFactIsDetectedBeforeNarrowing(string field)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929",
            "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929");
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcStep integrity = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[integrity.Run!]);
        IcExternalInvocation changed = field switch
        {
            "processorId" => declaration with { InvocationId = declaration.InvocationId + ".changed" },
            "toolBindingId" => declaration with { ToolId = declaration.ToolId + "-changed" },
            "declaredWrites" => declaration with
            {
                MayWrite = [.. declaration.MayWrite.Where(endpoint =>
                    IcRuleRanges.Resolve(rule.Layout, endpoint).Range != rule.Layout.Regions["normal-ctrlram"].Range)],
            },
            _ => throw new ArgumentException("Unknown mutation.", nameof(field)),
        };
        catalog = catalog with { Invocations = catalog.Invocations.SetItem(declaration.Id, changed) };

        IcRuleRouteComparisonResult comparison = CompareCtrlRam(catalog, RouteIdentity(route.RouteId), route, rule);

        Assert.True(comparison.Compared, comparison.Detail);
        Assert.Equal("DIFF", comparison.Status);
        Assert.Contains("beforeNarrowing.", comparison.Detail, StringComparison.Ordinal);
    }
}
