// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

[assembly: Xunit.AssemblyFixture(typeof(NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleComparisonProducts))]

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares immutable product compilations across parallel comparison groups in one test assembly.</summary>
public sealed class IcRuleComparisonProducts : IDisposable
{
    // Lazy protects publication and ConcurrentDictionary protects product reuse.
    // The xUnit assembly fixture owns this snapshot; no test changes its inputs.
    private readonly Lazy<IcRuleCatalog> _catalog = new(IcRuleRouteComparisonFixture.LoadCatalog);
    private readonly Lazy<CanonicalCapabilityPolicySnapshot> _policy = new(BuiltInCanonicalCapabilityPolicy.Load);
    private readonly Lazy<CanonicalCtrlRamDefinition[]> _ctrlRamDefinitions = new(
        () => [.. CtrlRamV2RouteRegistry.All.SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)]);
    private readonly ConcurrentDictionary<CapabilityRouteIdentity, Lazy<CompiledComposition>> _canonicalProducts = new();
    private readonly ConcurrentDictionary<(string Family, string Inputs), Lazy<object>> _compilations = new();
    private readonly ConcurrentDictionary<V2RuntimeReferenceBankReplacePlan, Lazy<CompiledComposition>> _bankAssemblies = new();
    private readonly Lazy<IReadOnlyDictionary<string, BankReplaceRouteBinding>> _bankDefinitions;
    private readonly Lazy<Func<CapabilityRouteIdentity, CanonicalDynamicRoute>> _dynamicPublications;

    /// <summary>Creates one isolated comparison snapshot for xUnit's assembly lifetime.</summary>
    public IcRuleComparisonProducts()
    {
        _bankDefinitions = new Lazy<IReadOnlyDictionary<string, BankReplaceRouteBinding>>(
            () => CanonicalDynamicRouteInventory.CreateBankReplaceBindings(_ctrlRamDefinitions.Value));
        _dynamicPublications = new(() => CanonicalDynamicRouteInventory.CreateResolver(() => _ctrlRamDefinitions.Value));
    }

    private readonly Lazy<IcBuiltInFirmwareSource> _dynamicSource = new(() => new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance));

    internal IcBuiltInFirmwareSource DynamicSource => _dynamicSource.Value;

    internal IcRuleCatalog Catalog => _catalog.Value;

    internal CanonicalCapabilityPolicySnapshot Policy => _policy.Value;

    internal CanonicalDynamicRoute LoadDynamicPublication(CapabilityRouteIdentity identity)
    {
        return _dynamicPublications.Value(identity);
    }

    internal string LoadIcUnitHash(string icId)
    {
        return GetOrCompile("ic-unit-hash", icId, () =>
            (BuiltInIcTreeSource.Instance.Capture().Capture ?? throw new InvalidOperationException("No admitted IC capture.")).UnitHashes[icId]);
    }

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

    internal T GetOrCompile<T>(string family, object inputs, Func<T> compile) where T : notnull
    {
        // Keys contain the complete constructor inputs supplied by each caller.
        // Lazy also caches refusals, so negative cases do not repeat a compile.
        string key = JsonSerializer.Serialize(inputs);
        return (T)_compilations.GetOrAdd((family, key), _ => new Lazy<object>(() => compile())).Value;
    }

    internal CompiledComposition AssembleBankProduct(V2RuntimeReferenceBankReplacePlan prepared)
    {
        return _bankAssemblies.GetOrAdd(prepared, static plan => new Lazy<CompiledComposition>(
            () => V2CompositionPlanCompiler.CompileAbRuntimeReferenceReplace(plan))).Value;
    }

    internal static string HashBytes(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    internal string DescribeCompilationCounts()
    {
        return $"Product compile attempts total={_canonicalProducts.Count + _compilations.Count + _bankAssemblies.Count}; canonical={_canonicalProducts.Count}; bank-assembly={_bankAssemblies.Count}; " +
            string.Join("; ", _compilations.GroupBy(static pair => pair.Key.Family)
                .OrderBy(static group => group.Key, StringComparer.Ordinal)
                .Select(static group => $"{group.Key}={group.Count()}"));
    }

    /// <summary>Reports actual cache misses after all tests in this assembly have finished.</summary>
    public void Dispose()
    {
        Console.WriteLine(DescribeCompilationCounts());
    }
}
