using System.Runtime.InteropServices;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class FirmwareInspectionSnapshotTests
{
    /// <summary>The diagnostic capture references the existing owned inspection buffer without copying the file.</summary>
    [Fact]
    public void DiagnosticCaptureReusesTheExistingReadBuffer()
    {
        byte[] bytes = [0x12, 0x34, 0x56];
        FirmwareInspectionSnapshot snapshot = FirmwareInspectionTestSupport.InspectFirmware(
            "NT51929", "synthetic.bin", null, null, _ => bytes);
        Assert.True(MemoryMarshal.TryGetArray(snapshot.Capture!.Bytes, out ArraySegment<byte> segment));
        Assert.True(ReferenceEquals(bytes, segment.Array));
        Assert.Equal(FileStamp.FromBytes(bytes), snapshot.Capture.FileStamp);
    }

    /// <summary>A short input retains same-read diagnostics without granting accepted Build bytes.</summary>
    [Fact]
    public async Task ShortInputRetainsItsStampedDiagnosticCapture()
    {
        IsolatedBootstrapTestHost host = CreateLoadedHost();
        ResolvedCapability capability = StandardMergeCapability(host, extendedCapacity: false);
        byte[] bytes = [0x12, 0x34, 0x56];
        BuiltInFirmwareInspection inspection = CreateInspection(host, new DelegatingContentInspector((_, _, _) =>
            ValueTask.FromResult(new SelectedFileContentInspection(FileStamp.FromBytes(bytes), acceptedBytes: bytes))));
        FirmwareInspectionBatchResult batch = await inspection.InspectFirmwareBatchAsync("NT51950", FirmwareInspectionWorkflow.StandardMerge,
            [new("tp", "tp.bin", AddressSpaceId: CompositionAddressSpaceIds.TpInput,
                ExactCapability: capability)], TestContext.Current.CancellationToken);
        FirmwareInspectionSnapshot snapshot = batch.InspectionsById["tp"];
        Assert.NotNull(snapshot.Capture);
        Assert.Equal(snapshot.FileStamp, snapshot.Capture.FileStamp);
        Assert.Equal(batch.FileStamps["tp.bin"], snapshot.Capture.FileStamp);
        GoldenAssert.AssertEqualsGolden(bytes, snapshot.Capture.Bytes.ToArray());
        // Compilation may be unavailable before metadata; the capture never becomes accepted execution bytes.
        Assert.True(snapshot.InputSlotStatus?.AcceptedBytes is null);
        if (snapshot.InputSlotStatus is { } status) { Assert.True(status.BlocksBuild); }
    }
}
