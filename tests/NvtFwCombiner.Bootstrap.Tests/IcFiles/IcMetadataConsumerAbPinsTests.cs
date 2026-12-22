// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Diagnoses the twenty DP group blockers without changing IC facts or product metadata.</summary>
public sealed class IcMetadataConsumerAbPinsTests
{
    /// <summary>All six AB Merge and fourteen AB Replace rows stay visible and unskipped.</summary>
    public static TheoryData<string, string, string, string> AbCases()
    {
        TheoryData<string, string, string, string> rows = [];
        foreach ((string file, string layout, string family, string map, _) in IcMetadataComparisonInventory.Rows()
                     .Where(static row => row.Pins is 7 or 10 or 13 or 14 or 16))
        {
            rows.Add(file, layout, family, map);
        }

        return rows;
    }

    /// <summary>Counts all affected row groups without the stale 168-row estimate.</summary>
    [Fact]
    public void AbGroupInventoryHasExactly20Rows()
    {
        Assert.Equal(20, AbCases().Count);
        Assert.Equal(6, IcMetadataComparisonInventory.Rows().Count(static row => row.Pins is 7 or 10));
        Assert.Equal(14, IcMetadataComparisonInventory.Rows().Count(static row => row.Pins is 13 or 14 or 16));
    }

}
