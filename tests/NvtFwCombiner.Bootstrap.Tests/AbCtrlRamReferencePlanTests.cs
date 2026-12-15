using System.Buffers.Binary;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Bank composition contracts, separate from final firmware/golden certification.</summary>
public sealed class AbCtrlRamReferencePlanTests
{

    internal static byte[] CascadeReference()
    {
        byte[] localReference = File.ReadAllBytes(Path.Combine(CanonicalGoldenTestData.Root,
            "NT51932", "ctrlram-replace", "fw2.0.0", "cascade-3",
            "nt51932-fw200-cascade3-auto-prj-525-20260718", "expected",
            "NT51932_FlashCode_D02T88_20260718.bin"));
        byte[] abReference = [.. localReference, .. localReference];
        foreach (int address in new[] { 0x7164, 0x7168, 0x716C })
        {
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(localReference.AsSpan(address));
            BinaryPrimitives.WriteUInt32LittleEndian(abReference.AsSpan(0x40000 + address), value + 0x40000);
        }
        return abReference;
    }

}
