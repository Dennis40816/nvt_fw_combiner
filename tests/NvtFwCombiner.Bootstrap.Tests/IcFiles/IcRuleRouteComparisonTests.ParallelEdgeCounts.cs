// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distributes the open native-count theory without changing its data or assertions.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Concurrent groups publish exactly one product for identical effective inputs.</summary>
    [Fact]
    public void ParallelComparisonGroupsReuseOneProductCompilation()
    {
        int attempts = 0;
        object[] observed = new object[32];

        _ = Parallel.For(0, observed.Length, index =>
        {
            observed[index] = products.GetOrCompile("parallel-publication-proof", "identical-inputs", () =>
            {
                _ = Interlocked.Increment(ref attempts);
                return new object();
            });
        });

        Assert.Equal(1, attempts);
        Assert.All(observed, product => Assert.Same(observed[0], product));
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts01(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts02(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts03(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts04(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts05(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts06(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {

    }
}
