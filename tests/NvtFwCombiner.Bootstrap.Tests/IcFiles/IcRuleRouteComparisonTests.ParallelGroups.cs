// Copyright (c) 2026. All rights reserved.

// Production permits eight active external invocations. Four test workers leave room for cleanup
// and avoid oversubscribing the four-vCPU CI runner; the production capacity guard stays unchanged.
[assembly: CollectionBehavior(MaxParallelThreads = 4)]

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Runs measured comparison groups concurrently with one helper and product owner.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Shares the comparison lifecycle without inheriting tests from the enclosing class.</summary>
    public abstract class ParallelGroup(ITestOutputHelper output, IcRuleComparisonProducts products) : IDisposable
    {
        /// <summary>Gets the original owner of all instance comparison helpers.</summary>
        private protected IcRuleRouteComparisonTests Comparison { get; } = new(output, products);

        /// <summary>Reports cumulative compilation counts through the original comparison owner.</summary>
        public void Dispose()
        {
            Comparison.Dispose();
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group01(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group02(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group03(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group04(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group05(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group06(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group07(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

    /// <summary>Runs a group balanced by the recorded serial test durations.</summary>
    public sealed partial class Group08(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
    }

}
