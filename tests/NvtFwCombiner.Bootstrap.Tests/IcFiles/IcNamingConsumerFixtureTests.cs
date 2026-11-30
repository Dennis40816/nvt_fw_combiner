// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record IcNamingConsumerCase(
    CompiledComposition Product, IcRuleSelection Selection, IcCompiledRulePlan Compiled);

/// <summary>Retains both real compiler results without repeating route selection or firmware policy.</summary>
public sealed class IcNamingConsumerFixture
{
    /// <summary>Captures every current inventory selection through the existing comparison fixture.</summary>
    public IcNamingConsumerFixture()
    {
        using IcRuleComparisonProducts products = new();
        using IcRuleRouteComparisonTests comparison = new(new SilentOutput(), products);
        IcRuleCatalog catalog = products.Catalog;
        Cases = IcRuleRouteComparisonFixture.LoadRoutes().SelectMany(route => route.Selections.Select(selection =>
            (Key: Key(route, selection), Case: comparison.CaptureNamingConsumer(catalog, route, selection))))
            .ToDictionary(static item => item.Key, static item => item.Case, StringComparer.Ordinal);
    }

    internal Dictionary<string, IcNamingConsumerCase> Cases { get; }

    internal static string Key(IcRuleInventoryRoute route, IcRuleInventorySelection selection)
    {
        return string.Join("|", route.RouteId, selection.Binding, selection.Layout, selection.Plan);
    }

    /// <summary>The class fixture has no test of its own, so it keeps no captured output.</summary>
    private sealed class SilentOutput : ITestOutputHelper
    {
        public string Output => string.Empty;

        public void Write(string message)
        {
        }

        public void Write(string format, params object[] args)
        {
        }

        public void WriteLine(string message)
        {
        }

        public void WriteLine(string format, params object[] args)
        {
        }
    }
}

public sealed partial class IcRuleRouteComparisonTests
{
    internal IcNamingConsumerCase CaptureNamingConsumer(
        IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleInventorySelection selection)
    {
        CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
            candidate => candidate.Identity.RouteId == route.RouteId).Identity;
        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, identity, route, selection);
        Assert.True(comparison.Compared, IcNamingConsumerFixture.Key(route, selection) + ": " + comparison.Detail);
        IcContractProjectionComparisonResult projection = Assert.IsType<IcContractProjectionComparisonResult>(comparison.Projection);
        return Assert.IsType<IcNamingConsumerCase>(projection.NamingConsumer);
    }
}
