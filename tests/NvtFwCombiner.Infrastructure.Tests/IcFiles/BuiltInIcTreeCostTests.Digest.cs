// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Counts H3 bytes and calls across concurrent and cached captures.</summary>
public sealed partial class BuiltInIcTreeCostTests
{
    /// <summary>Concurrent first capture callers and cached callers perform exactly one H3 hash.</summary>
    [Fact]
    [Trait("Category", "Performance")]
    public async Task ConcurrentAndCachedCapturesHashTreeExactlyOnce()
    {
        IcTreeResourceFixture fixture = new();
        int calls = 0;
        int bytes = 0;
        BuiltInIcResourceAccess access = new(() => [.. fixture.Resources.Keys],
            name => new MemoryStream(fixture.Resources[name], writable: false))
        {
            HashTree = payload =>
            {
                _ = Interlocked.Increment(ref calls);
                _ = Interlocked.Add(ref bytes, payload.Length);
                return SHA256.HashData(payload);
            },
        };
        BuiltInIcTreeSource source = new(access);
        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<BuiltInIcTreeCaptureResult>[] callers = [.. Enumerable.Range(0, 16).Select(_ => Task.Run(async () =>
        {
            await start.Task;
            return source.Capture();
        }))];
        Assert.Equal(0, calls);

        start.SetResult();
        BuiltInIcTreeCaptureResult[] results = await Task.WhenAll(callers);
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(results[0]);

        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Same(results[0], source.Capture());
        Assert.Equal(1, calls);
        Assert.Equal(CanonicalTreePayloadByteCount(capture), bytes);
    }

    /// <summary>A tree digest refusal is cached and never hashes again after the receipt changes.</summary>
    [Fact]
    [Trait("Category", "Performance")]
    public void DigestRefusalIsCachedWithoutRehashing()
    {
        IcTreeResourceFixture fixture = new();
        byte[] original = fixture.Resources[BuiltInIcTreeSource.ReceiptName];
        fixture.EditReceipt(static receipt => receipt["TreeDigest"] = new string('0', 64));
        int calls = 0;
        BuiltInIcResourceAccess access = new(() => [.. fixture.Resources.Keys],
            name => new MemoryStream(fixture.Resources[name], writable: false))
        {
            HashTree = payload =>
            {
                calls++;
                return SHA256.HashData(payload);
            },
        };
        BuiltInIcTreeSource source = new(access);

        BuiltInIcTreeCaptureResult result = source.Capture();
        fixture.Resources[BuiltInIcTreeSource.ReceiptName] = original;

        Assert.Null(result.Capture);
        Assert.Equal(BuiltInIcTreeRefusalCode.TreeDigestMismatch,
            Assert.IsType<BuiltInIcTreeRefusal>(result.Refusal).Code);
        Assert.Same(result, source.Capture());
        Assert.Equal(1, calls);
    }

    private static int CanonicalTreePayloadByteCount(BuiltInIcTreeCapture capture)
    {
        return capture.LockedFileHashes.Keys.Sum(static path => Encoding.UTF8.GetByteCount(path) + 66) +
            Encoding.UTF8.GetByteCount(BuiltInIcTreeSource.LoaderSemanticVersion) + 1;
    }
}
