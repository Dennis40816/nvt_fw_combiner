// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Verifies appended footers use completed output bytes through the shared executor.</summary>
public sealed class VendorFooterExecutionTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 6, 18, 2, 3, TimeSpan.FromHours(8));

    /// <summary>Every supported flash capacity retains its complete prefix and appends exactly sixteen bytes.</summary>
    [Theory]
    [InlineData(0x20000)]
    [InlineData(0x40000)]
    [InlineData(0x60000)]
    [InlineData(0x80000)]
    [InlineData(0x100000)]
    public void AppendingPreservesCompleteOutputAtEveryCapacity(int capacity)
    {
        byte[] bytes = [.. Enumerable.Range(0, capacity).Select(static index => (byte)(index % 251))];
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["source"] = bytes }, Started);
        CompositionExecutionResult baseline = CompositionEngine.Execute(Plan(capacity, false), input);

        CompositionExecutionResult appended = CompositionEngine.Execute(Plan(capacity, true), input);

        Assert.Equal(CompositionExecutionStatus.Succeeded, baseline.Status);
        Assert.Equal(CompositionExecutionStatus.Succeeded, appended.Status);
        Assert.Equal(bytes, baseline.OutputBytes.ToArray());
        Assert.Equal(capacity + 16, appended.OutputBytes.Length);
        Assert.Equal(baseline.OutputBytes.ToArray(), appended.OutputBytes[..capacity].ToArray());
        Assert.Equal(VendorFooterBuilder.Build(bytes, 0, "checksum32", Started.DateTime).Bytes.ToArray(),
            appended.OutputBytes[capacity..].ToArray());
        Assert.Equal(new ByteRange(capacity, 16), appended.Mutations[^1].TargetRange);
        Assert.All(appended.Mutations[^1].ChangedRanges,
            range => Assert.True(new ByteRange(capacity, 16).Contains(range)));
    }

    /// <summary>A late LDC write decreases the checksum by its byte delta.</summary>
    [Fact]
    public void FooterCoversLateLdcWrite()
    {
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["source"] = new byte[32] }, Started);
        CompositionExecutionResult before = CompositionEngine.Execute(Plan(32, true), input);
        CompositionExecutionResult after = CompositionEngine.Execute(Plan(32, true, ldcValue: 7), input);

        Assert.Equal(CompositionExecutionStatus.Succeeded, after.Status);
        Assert.Equal(7U, unchecked(BinaryPrimitives.ReadUInt32LittleEndian(before.OutputBytes.Span[40..44]) -
            BinaryPrimitives.ReadUInt32LittleEndian(after.OutputBytes.Span[40..44])));
        Assert.Equal<byte>([0x20, 0x26, 0x12, 0x06, 0x18, 0x02, 0x03, 0], after.OutputBytes.Span[32..40].ToArray());
        Assert.Equal(new byte[4], after.OutputBytes.Span[44..48].ToArray());
    }

    /// <summary>Execution refuses a missing clock value or unknown method without exposing partial output.</summary>
    [Theory]
    [InlineData(false, "checksum32", CompositionIssueCodes.ExecutionVendorFooterTimestampRequired)]
    [InlineData(true, "unknown", CompositionIssueCodes.ExecutionVendorFooterFailed)]
    public void FooterFailureReturnsNoOutput(bool hasTime, string algorithm, string code)
    {
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["source"] = new byte[32] },
            hasTime ? Started : null);

        CompositionExecutionResult result = CompositionEngine.Execute(Plan(32, true, algorithm), input);

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Empty(result.Mutations);
        Assert.Equal(code, Assert.Single(result.Issues).Code);
    }

    /// <summary>No writer may run after the footer, even when it writes disjoint bytes.</summary>
    [Fact]
    public void FooterMustBeLastOperation()
    {
        CompositionPlan plan = Plan(32, true);
        CompositionOperation late = CompositionOperation.FillRange("late", 4, "output", new ByteRange(0, 1),
            0, OverlapPolicy.ReplaceExisting, "late write");

        _ = Assert.Throws<ArgumentException>(() => new CompositionPlan(plan.Initializations, plan.OutputSpaceId,
            plan.AddressSpaces, [.. plan.OrderedOperations, late]));
    }

    /// <summary>Appending sixteen bytes cannot wrap a signed output length.</summary>
    [Fact]
    public void FooterRangeOverflowIsRejected()
    {
        _ = Assert.Throws<OverflowException>(() => CompositionOperation.AppendVendorFooter(
            "footer", 1, "output", long.MaxValue, 0, "checksum32", "declared footer"));
    }

    /// <summary>The footer calculator identity participates in the existing plan fingerprint.</summary>
    [Fact]
    public void MethodChangesPlanFingerprint()
    {
        Assert.NotEqual(CompiledComposition.FingerprintRulePlan(Plan(32, true)),
            CompiledComposition.FingerprintRulePlan(Plan(32, true, "crc32")));
    }

    /// <summary>The engine preserves each profile-supplied code and the public abc checksum or digest vector.</summary>
    [Theory]
    [InlineData((byte)0, "checksum32", "6162632026120618020300DAFEFFFF00000000")]
    [InlineData((byte)1, "crc32", "6162632026120618020301C241243500000000")]
    [InlineData((byte)2, "md5", "61626320261206180203029001509800000000")]
    [InlineData((byte)3, "sha1", "6162632026120618020303A9993E3600000000")]
    [InlineData((byte)4, "sha256", "6162632026120618020304BA7816BF00000000")]
    public void EngineUsesDeclaredMethod(byte methodCode, string algorithm, string expectedHex)
    {
        ArgumentNullException.ThrowIfNull(algorithm);
        ArgumentNullException.ThrowIfNull(expectedHex);
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["source"] = [0x61, 0x62, 0x63] }, Started);

        CompositionExecutionResult result = CompositionEngine.Execute(Plan(3, true, algorithm, methodCode: methodCode), input);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(Convert.FromHexString(expectedHex), result.OutputBytes.ToArray());
    }

    /// <summary>Cancellation is observed at the shared execution boundary before any output is returned.</summary>
    [Fact]
    public async Task CancelledFooterRunReturnsNoResult()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        CompositionExecutionInput input = new(new Dictionary<string, byte[]> { ["source"] = new byte[32] }, Started);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            _ = await CompositionEngine.ExecuteAsync(Plan(32, true), input, null, cancellation.Token);
        });
    }

    private static CompositionPlan Plan(int capacity, bool footer, string algorithm = "checksum32", byte? ldcValue = null, byte methodCode = 0)
    {
        List<CompositionOperation> operations =
        [
            CompositionOperation.CopyRange("copy", 0, "source", new ByteRange(0, capacity),
                "output", new ByteRange(0, capacity), OverlapPolicy.Reject, "original output"),
        ];
        if (ldcValue is { } value)
        {
            operations.Add(CompositionOperation.PatchScalar("ldc", 1, "output", new ByteRange(capacity - 1, 1),
                [value], OverlapPolicy.ReplaceExisting, "late LDC"));
        }
        if (footer)
        {
            operations.Add(CompositionOperation.AppendVendorFooter("footer", 2, "output", capacity, methodCode, algorithm, "declared footer"));
        }
        int length = capacity + (footer ? 16 : 0);
        return new CompositionPlan(ImageInitialization.Blank("output", length, 0),
            [new AddressSpace("output", length, AddressSpaceMutability.Mutable),
                new AddressSpace("source", capacity, AddressSpaceMutability.Immutable)], operations);
    }
}
