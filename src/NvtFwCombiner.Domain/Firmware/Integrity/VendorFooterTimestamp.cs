// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware.Integrity;

/// <summary>
/// Caller-supplied local Gregorian calendar fields, admitted by the footer builder.
/// Year 0000 is representable here although it cannot be represented by DateTime.
/// </summary>
/// <param name="Year">Gregorian year, including year zero.</param>
/// <param name="Month">Calendar month.</param>
/// <param name="Day">Day of the month.</param>
/// <param name="Hour">Local hour.</param>
/// <param name="Minute">Local minute.</param>
/// <param name="Second">Local second.</param>
public readonly record struct VendorFooterTimestamp(int Year, int Month, int Day, int Hour, int Minute, int Second);
