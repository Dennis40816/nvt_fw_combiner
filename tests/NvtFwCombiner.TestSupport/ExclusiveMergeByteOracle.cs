// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.TestSupport;

/// <summary>Independent source-first byte oracle with no planner, range-union or executor dependency.</summary>
public static class ExclusiveMergeByteOracle
{
    /// <summary>Returns the complete image, or no bytes when any placed non-FF values differ.</summary>
    public static byte[] Evaluate(int capacity, byte fill,
        IReadOnlyList<(byte[] Bytes, int SourceStart, int DestinationStart, int Length)> windows)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentNullException.ThrowIfNull(windows);
        byte[] output = new byte[capacity];
        Array.Fill(output, fill);
        bool[] occupied = new bool[capacity];
        foreach ((byte[] bytes, int sourceStart, int destinationStart, int length) in windows)
        {
            for (int offset = 0; offset < length; offset++)
            {
                byte value = bytes[sourceStart + offset];
                if (value == 0xFF)
                {
                    continue;
                }
                int destination = destinationStart + offset;
                if (occupied[destination] && output[destination] != value)
                {
                    return [];
                }
                occupied[destination] = true;
                output[destination] = value;
            }
        }
        return output;
    }
}
