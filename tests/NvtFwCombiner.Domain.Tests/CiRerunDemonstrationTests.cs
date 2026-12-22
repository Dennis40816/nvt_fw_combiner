// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Tests;

/// <summary>Temporary: fails on purpose to record a first run and a re-run. Removed before merge.</summary>
public sealed class CiRerunDemonstrationTests
{
    /// <summary>The synthetic message must be hidden on the first run and printed, without the hex run, on a re-run.</summary>
    [Fact]
    public void FailsOnPurpose()
    {
        Assert.Fail("synthetic failure for the re-run record; value 0123456789abcdef0123456789abcdef");
    }
}
