using System.Runtime.InteropServices;
using NvtFwCombiner.Application.ExternalTools;

namespace NvtFwCombiner.Application.Tests;

/// <summary>External-processor result ownership and full-buffer allocation tests.</summary>
public sealed class ExternalProcessorResultTests
{
    /// <summary>A successful adapter result isolates caller bytes with exactly one full-size allocation.</summary>
    [Fact]
    public void SuccessCopiesCallerBytesExactlyOnce()
    {
        const int byteCount = 1024 * 1024;
        byte[] callerBytes = new byte[byteCount];
        callerBytes[0] = 0x10;
        _ = ExternalProcessorResult.Success(new byte[] { 0x01 }, [], []);

        // The runtime can charge unrelated work to this thread, so the smallest of a few measurements is judged.
        // A second full copy would add one MiB to every measurement.
        long allocated = long.MaxValue;
        ExternalProcessorResult? result = null;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            result = ExternalProcessorResult.Success(callerBytes, [], []);
            allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore);
        }

        Assert.True(MemoryMarshal.TryGetArray(result!.OutputBytes, out ArraySegment<byte> resultBytes));
        Assert.NotSame(callerBytes, resultBytes.Array);
        Assert.InRange(allocated, byteCount, byteCount + 32_768);
        callerBytes[0] = 0xFF;
        Assert.Equal(0x10, result.OutputBytes.Span[0]);
    }
}
