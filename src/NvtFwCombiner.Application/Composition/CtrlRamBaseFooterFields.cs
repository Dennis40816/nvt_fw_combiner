// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Application.Composition;

/// <summary>The declared INX footer fields a CtrlRAM Base carries, in the stored order, for display only.</summary>
public sealed record CtrlRamBaseFooterFields(
    byte MethodCode,
    string Algorithm,
    (int Year, int Month, int Day) Date,
    (int Hour, int Minute, int Second) Time,
    ReadOnlyMemory<byte> Value);
