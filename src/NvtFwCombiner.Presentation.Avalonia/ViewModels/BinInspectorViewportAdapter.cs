using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Projects one exact resolved metadata structure into the shared read-only viewport.</summary>
internal static class BinInspectorViewportAdapter
{
    internal static HexViewportSnapshot Create(
        FirmwareBinInspectionStructure source,
        int firstStructureRow,
        long? selectedAddress)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Metadata.AddressedRange is { } addressedRange
            ? HexViewportSnapshot.CreateRange(
                HexViewportCapabilityProfile.BinInspector,
                addressedRange.AddressSpaceId,
                addressedRange.Range,
                addressedRange.Range,
                source.Bytes,
                firstStructureRow,
                selectedAddress)
            : throw new InvalidOperationException("BIN inspection source lost its resolved geometry.");
    }
}
