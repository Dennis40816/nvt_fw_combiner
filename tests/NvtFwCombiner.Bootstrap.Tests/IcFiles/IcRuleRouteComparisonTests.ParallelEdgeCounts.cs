// Copyright (c) 2026. All rights reserved.

using System.Reflection;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distributes the open native-count theory without changing its data or assertions.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private const int EdgeCascadePartitionCount = 6;

    /// <summary>Gets one interleaved partition of the original native-count rows.</summary>
    public static TheoryData<string, byte, int, int> EdgeCascadeCountPartition(int partition)
    {
        TheoryData<string, byte, int, int> rows = [];
        rows.AddRange(EdgeCascadeCountCases().Where((row, index) => index % EdgeCascadePartitionCount == partition));
        return rows;
    }

    /// <summary>The six executed data sets contain every original row exactly once.</summary>
    [Fact]
    public void EdgeCascadePartitionsPreserveEveryOriginalRowExactlyOnce()
    {
        (string, byte, int, int)[] original = [.. EdgeCascadeCountCases().Select(static row => row.Data)];
        TypeInfo[] groups = [.. typeof(IcRuleRouteComparisonTests).GetTypeInfo().DeclaredNestedTypes
            .Where(static type => type.Name.StartsWith("EdgeCounts", StringComparison.Ordinal))];
        Assert.Equal(EdgeCascadePartitionCount, groups.Length);
        MemberDataAttribute[] declarations = [.. groups.Select(static type =>
        {
            MethodInfo method = Assert.Single(type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                static candidate => candidate.Name == nameof(EdgeCounts01.EdgeCascadeNativeCountHostsMatchV2));
            Assert.NotNull(method.GetCustomAttribute<TheoryAttribute>());
            return Assert.Single(method.GetCustomAttributes<MemberDataAttribute>());
        })];
        Assert.All(declarations, static declaration =>
        {
            Assert.Equal(typeof(IcRuleRouteComparisonTests), declaration.MemberType);
            Assert.Equal(nameof(EdgeCascadeCountPartition), declaration.MemberName);
        });
        (string, byte, int, int)[] partitioned = [.. declarations
            .SelectMany(static declaration => EdgeCascadeCountPartition(Assert.IsType<int>(Assert.Single(declaration.Arguments))))
            .Select(static row => row.Data)];

        Assert.Equal(1506, original.Length);
        Assert.Equal(original.Length, original.Distinct().Count());
        Assert.Equal(original.Length, partitioned.Length);
        Assert.Equal(partitioned.Length, partitioned.Distinct().Count());
        Assert.True(original.ToHashSet().SetEquals(partitioned));
    }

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
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 0, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts02(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 1, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts03(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 2, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts04(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 3, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts05(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 4, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }

    /// <summary>Runs one sixth of the original native-count data in an independent xUnit collection.</summary>
    public sealed class EdgeCounts06(ITestOutputHelper output, IcRuleComparisonProducts products) : ParallelGroup(output, products)
    {
        /// <summary>Runs the unchanged complete Preview and Build comparison for this partition.</summary>
        [Theory]
        [MemberData(nameof(EdgeCascadeCountPartition), 5, MemberType = typeof(IcRuleRouteComparisonTests))]
        public Task EdgeCascadeNativeCountHostsMatchV2(string ic, byte major, int count, int capacity)
        {
            return Comparison.EdgeCascadeNativeCountHostsMatchV2(ic, major, count, capacity);
        }
    }
}
