// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Diagnostics;
using System.Text.Json;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Prints full-tree parse/load cost without an absolute wall-clock assertion.</summary>
public sealed class BuiltInIcTreeCostTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Receives the runner's measurement output sink.</summary>
    public BuiltInIcTreeCostTests(ITestOutputHelper output)
    {
        ArgumentNullException.ThrowIfNull(output);
        _output = output;
    }

    /// <summary>Warms once, then reports seven samples and their median time and allocation.</summary>
    [Fact]
    [Trait("Category", "Performance")]
    public void FullTreeParseAndLoadReportTimeAndAllocation()
    {
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(new IcTreeResourceFixture().Source().Capture());
        _ = Measure(capture);
        Cost[] costs = [.. Enumerable.Range(0, 7).Select(_ => Measure(capture))];
        _output.WriteLine("files={0}; normalized source bytes={1}; Stopwatch.Frequency={2}",
            capture.Identity.FileCount, capture.Sources.Sum(static source => System.Text.Encoding.UTF8.GetByteCount(source.Text)),
            Stopwatch.Frequency);
        Array.ForEach(costs, cost => _output.WriteLine(
            "parse ticks={0}, allocated={1}; load ticks={2}, allocated={3}",
            cost.ParseTicks, cost.ParseBytes, cost.LoadTicks, cost.LoadBytes));
        _output.WriteLine("medians: parse ticks={0}, allocated={1}; load ticks={2}, allocated={3}",
            costs.Select(static cost => cost.ParseTicks).Order().ElementAt(3),
            costs.Select(static cost => cost.ParseBytes).Order().ElementAt(3),
            costs.Select(static cost => cost.LoadTicks).Order().ElementAt(3),
            costs.Select(static cost => cost.LoadBytes).Order().ElementAt(3));
        Assert.All(costs, static cost => Assert.True(cost.ParseBytes > 0 && cost.LoadBytes > 0));
    }

    private static Cost Measure(BuiltInIcTreeCapture capture)
    {
        IcFileSource[] yaml = [.. capture.Sources.Where(source => capture.LockedFileHashes.ContainsKey(source.Path))];
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch timer = Stopwatch.StartNew();
        IcFileResult<YamlNode>[] parsed = [.. yaml.Select(static source => RestrictedYamlReader.Read(source.Text))];
        foreach (IcFileSource schema in capture.Sources.Where(static source => source.Path.StartsWith("schema/", StringComparison.Ordinal)))
        {
            using JsonDocument document = JsonDocument.Parse(schema.Text);
            _ = document.RootElement.ValueKind;
        }

        timer.Stop();
        long parseTicks = timer.ElapsedTicks;
        long parseBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.All(parsed, static result => _ = Assert.IsType<IcFileResult<YamlNode>.Success>(result));
        allocated = GC.GetAllocatedBytesForCurrentThread();
        timer.Restart();
        IcFileResult<IcRuleCatalog> loaded = IcFileTreeLoader.Load(capture.Sources);
        timer.Stop();
        long loadBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        _ = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(loaded);
        return new Cost(parseTicks, parseBytes, timer.ElapsedTicks, loadBytes);
    }

    private sealed record Cost(long ParseTicks, long ParseBytes, long LoadTicks, long LoadBytes);
}
