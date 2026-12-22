// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>What one slot shows about its selected file: exactly one state with its localized detail.</summary>
internal abstract record SlotInspection(string Detail)
{
    internal sealed record Empty() : SlotInspection(string.Empty);

    internal sealed record Checking(string Detail) : SlotInspection(Detail);

    /// <summary>Non-terminal CtrlRAM Base discovery. It carries no severity, so it never reads as a passed inspection.</summary>
    internal sealed record BaseDiscovered(string Detail) : SlotInspection(Detail);

    internal sealed record Completed(
        FirmwareInputInspectionSeverity Severity,
        string Detail,
        AuthoringInputSlotStatus? Status,
        MemoryInputAvailabilityIssue AvailabilityIssue,
        IReadOnlyList<CompositionIssue> Issues) : SlotInspection(Detail);
}
