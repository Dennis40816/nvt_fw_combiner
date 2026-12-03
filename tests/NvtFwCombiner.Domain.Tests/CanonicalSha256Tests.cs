// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Tests;

/// <summary>Protects the exact lowercase ASCII digest predicate.</summary>
public sealed class CanonicalSha256Tests
{
    /// <summary>Only complete lowercase hexadecimal digests pass; null text converts to an empty candidate.</summary>
    [Fact]
    public void AcceptsOnlyCompleteLowercaseAsciiDigests()
    {
        string? missing = null;

        Assert.False(CanonicalSha256.IsValid(missing));
        Assert.False(CanonicalSha256.IsValid(string.Empty));
        Assert.False(CanonicalSha256.IsValid(new string('a', 63)));
        Assert.True(CanonicalSha256.IsValid(new string('a', 64)));
        Assert.True(CanonicalSha256.IsValid(string.Concat(Enumerable.Repeat("0123456789abcdef", 4))));
        Assert.False(CanonicalSha256.IsValid(new string('a', 65)));
        Assert.False(CanonicalSha256.IsValid(new string('A', 64)));
        Assert.False(CanonicalSha256.IsValid(new string('a', 63) + "g"));
        Assert.False(CanonicalSha256.IsValid(new string('a', 63) + "\u0661"));
        Assert.False(CanonicalSha256.IsValid(new string('a', 63) + "\uff11"));
        Assert.False(CanonicalSha256.IsValid(" " + new string('a', 63)));
        Assert.False(CanonicalSha256.IsValid(new string('a', 63) + " "));
    }
}
