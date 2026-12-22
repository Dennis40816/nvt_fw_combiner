// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Reports fresh full-tree capture, parse and load allocations without reading a clock.</summary>
public sealed partial class BuiltInIcTreeCostTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Receives the runner's measurement output sink.</summary>
    public BuiltInIcTreeCostTests(ITestOutputHelper output)
    {
        ArgumentNullException.ThrowIfNull(output);
        _output = output;
    }

    /// <summary>Warms once, then reports seven independent complete lazy captures and allocation medians.</summary>
    [Fact]
    [Trait("Category", "Performance")]
    public void FreshFullLazyCaptureParseAndLoadReportAllocationsWithoutTestOrderDependence()
    {
        _ = Measure();
        Cost[] costs = [.. Enumerable.Range(0, 7).Select(static _ => Measure())];
        Array.ForEach(costs, cost => _output.WriteLine(
            "files={0}; raw bytes={1}; capture allocated={2}; parse allocated={3}; load allocated={4}; H1 bytes={5}; H3 bytes={6}; H3 calls={7}",
            cost.FileCount, cost.RawBytes, cost.CaptureBytes, cost.ParseBytes, cost.LoadBytes,
            cost.H1Bytes, cost.H3Bytes, cost.H3Calls));
        _output.WriteLine("median allocations: complete capture={0}; parse={1}; load={2}",
            costs.Select(static cost => cost.CaptureBytes).Order().ElementAt(3),
            costs.Select(static cost => cost.ParseBytes).Order().ElementAt(3),
            costs.Select(static cost => cost.LoadBytes).Order().ElementAt(3));
        Assert.All(costs, static cost => Assert.True(cost.CaptureBytes > 0 && cost.ParseBytes > 0 && cost.LoadBytes > 0));
    }

    private static Cost Measure()
    {
        BuiltInIcResourceAccess assembly = BuiltInIcTreeSource.AssemblyAccess();
        int enumerations = 0;
        int treeHashCalls = 0;
        int treeHashedBytes = 0;
        Dictionary<string, int> reads = new(StringComparer.Ordinal);
        BuiltInIcTreeSource treeSource = new(new BuiltInIcResourceAccess(
            () =>
            {
                enumerations++;
                return assembly.Names();
            },
            name =>
            {
                reads[name] = reads.GetValueOrDefault(name) + 1;
                return assembly.Open(name);
            })
        {
            HashTree = payload =>
            {
                treeHashCalls++;
                treeHashedBytes += payload.Length;
                return SHA256.HashData(payload);
            },
        });
        Assert.Equal(0, enumerations);
        Assert.Empty(reads);
        // Only delegate setup is excluded; capture opens real assembly streams and admits receipt, inventory, hashes and lock.
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        BuiltInIcTreeCaptureResult captureResult = treeSource.Capture();
        long captureBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(captureResult);
        Assert.Equal(1, enumerations);
        Assert.Equal(capture.Identity.FileCount + 1, reads.Count);
        Assert.All(reads.Values, static count => Assert.Equal(1, count));
        Assert.Equal(1, treeHashCalls);
        Assert.Equal(CanonicalTreePayloadByteCount(capture), treeHashedBytes);
        Assert.Same(captureResult, treeSource.Capture());
        Assert.Equal(1, enumerations);
        Assert.Equal(capture.Identity.FileCount + 1, reads.Count);
        Assert.All(reads.Values, static count => Assert.Equal(1, count));
        Assert.Equal(1, treeHashCalls);
        Assert.Equal(CanonicalTreePayloadByteCount(capture), treeHashedBytes);

        IcFileSource[] yaml = [.. capture.Sources.Where(source => capture.LockedFileHashes.ContainsKey(source.Path))];
        allocated = GC.GetAllocatedBytesForCurrentThread();
        IcFileResult<YamlNode>[] parsed = [.. yaml.Select(static source => RestrictedYamlReader.Read(source.Text))];
        foreach (IcFileSource schema in capture.Sources.Where(static source => source.Path.StartsWith("schema/", StringComparison.Ordinal)))
        {
            using JsonDocument document = JsonDocument.Parse(schema.Text);
            _ = document.RootElement.ValueKind;
        }

        long parseBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.All(parsed, static result => _ = Assert.IsType<IcFileResult<YamlNode>.Success>(result));
        allocated = GC.GetAllocatedBytesForCurrentThread();
        IcFileResult<IcRuleCatalog> loaded = IcFileTreeLoader.Load(capture.Sources);
        long loadBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        _ = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(loaded);
        return new Cost(captureBytes, parseBytes, loadBytes, capture.RawByteCount, capture.Identity.FileCount,
            capture.Files.Sum(static source => (long)Encoding.UTF8.GetByteCount(source.Text)), treeHashedBytes, treeHashCalls);
    }

    private sealed record Cost(
        long CaptureBytes, long ParseBytes, long LoadBytes, long RawBytes, int FileCount,
        long H1Bytes, int H3Bytes, int H3Calls);
}
