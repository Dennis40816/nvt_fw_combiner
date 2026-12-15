// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

[assembly: Xunit.AssemblyFixture(typeof(NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleComparisonProducts))]

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares immutable product compilations across parallel comparison groups in one test assembly.</summary>
public sealed class IcRuleComparisonProducts : IDisposable
{
    // Lazy protects publication and ConcurrentDictionary protects product reuse.
    // The xUnit assembly fixture owns this snapshot; no test changes its inputs.
    private readonly Lazy<CanonicalCapabilityPolicySnapshot> _policy = new(BuiltInCanonicalCapabilityPolicy.Load);
    private readonly ConcurrentDictionary<(string Family, string Inputs), Lazy<object>> _compilations = new();

    private readonly Lazy<IcBuiltInFirmwareSource> _dynamicSource = new(() => new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance));

    internal IcBuiltInFirmwareSource DynamicSource => _dynamicSource.Value;

    internal IcRuleCatalog Catalog => DynamicSource.Catalog.Require();

    internal CanonicalCapabilityPolicySnapshot Policy => _policy.Value;

    internal string LoadIcUnitHash(string icId)
    {
        return GetOrCompile("ic-unit-hash", icId, () =>
            (BuiltInIcTreeSource.Instance.Capture().Capture ?? throw new InvalidOperationException("No admitted IC capture.")).UnitHashes[icId]);
    }

    internal T GetOrCompile<T>(string family, object inputs, Func<T> compile) where T : notnull
    {
        // Keys contain the complete constructor inputs supplied by each caller.
        // Lazy also caches refusals, so negative cases do not repeat a compile.
        string key = JsonSerializer.Serialize(inputs);
        return (T)_compilations.GetOrAdd((family, key), _ => new Lazy<object>(() => compile())).Value;
    }

    internal static string HashBytes(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    internal string DescribeCompilationCounts()
    {
        return $"Product compile attempts total={_compilations.Count}; " +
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
