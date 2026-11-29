// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Concurrent;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares immutable product compilations within one comparison class fixture.</summary>
public sealed class IcRuleComparisonProducts
{
    // Lazy protects publication and ConcurrentDictionary protects product reuse.
    // The xUnit class fixture owns this snapshot; no test changes its inputs.
    private readonly Lazy<IcRuleCatalog> _catalog = new(IcRuleRouteComparisonFixture.LoadCatalog);
    private readonly Lazy<CanonicalCapabilityPolicySnapshot> _policy = new(BuiltInCanonicalCapabilityPolicy.Load);
    private readonly Lazy<CanonicalCtrlRamDefinition[]> _ctrlRamDefinitions = new(
        () => [.. CtrlRamV2RouteRegistry.All.SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)]);
    private readonly ConcurrentDictionary<CapabilityRouteIdentity, Lazy<CompiledComposition>> _canonicalProducts = new();
    private readonly Lazy<IReadOnlyDictionary<string, BankReplaceRouteBinding>> _bankDefinitions;

    /// <summary>Creates one isolated comparison snapshot for xUnit's class lifetime.</summary>
    public IcRuleComparisonProducts()
    {
        _bankDefinitions = new Lazy<IReadOnlyDictionary<string, BankReplaceRouteBinding>>(
            () => CanonicalDynamicRouteInventory.CreateBankReplaceBindings(_ctrlRamDefinitions.Value));
    }

    internal IcRuleCatalog Catalog => _catalog.Value;

    internal CanonicalCapabilityPolicySnapshot Policy => _policy.Value;

    internal CanonicalCtrlRamDefinition? FindCtrlRamDefinition(CapabilityRouteIdentity identity)
    {
        return _ctrlRamDefinitions.Value.FirstOrDefault(definition => definition.Identity.RouteId == identity.RouteId);
    }

    internal CompiledComposition LoadCanonicalProduct(CapabilityRouteIdentity identity)
    {
        return _canonicalProducts.GetOrAdd(identity, static route => new Lazy<CompiledComposition>(
            () => CanonicalCompiledRouteInventory.Resolve(route).Composition)).Value;
    }

    internal BankReplaceRouteBinding? FindBankDefinition(string routeId)
    {
        return _bankDefinitions.Value.GetValueOrDefault(routeId);
    }
}
