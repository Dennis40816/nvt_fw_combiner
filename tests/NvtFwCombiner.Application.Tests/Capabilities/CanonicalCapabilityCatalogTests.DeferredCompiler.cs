// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class CanonicalCapabilityCatalogTests
{
    /// <summary>Assembly leaves the compiler dormant and concurrent early calls share its one factory result.</summary>
    [Fact]
    public async Task DeferredCompilerFactoryRunsOnceOnFirstUse()
    {
        int factoryCalls = 0;
        UnusedDynamicCompiler adapter = new();
        CanonicalCapabilityCompilerAdapter compiler = new(new CanonicalCapabilityCatalog(new QueueCapabilitySource()), () =>
        {
            _ = Interlocked.Increment(ref factoryCalls);
            return adapter;
        });
        Assert.Equal(0, factoryCalls);

        IReadOnlyList<long>[] results = await Task.WhenAll(Enumerable.Repeat(compiler, 4).Select(current => Task.Run(
            () => current.GetDynamicMapCapacities("NT51926", ExperienceIds.GeneralMerge, out _),
            TestContext.Current.CancellationToken)));

        Assert.All(results, Assert.Empty);
        Assert.Equal(1, factoryCalls);
    }
}
