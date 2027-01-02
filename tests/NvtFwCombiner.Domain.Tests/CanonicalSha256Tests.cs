// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Tests;

/// <summary>Protects canonical hashes and the two ASCII digest admission policies.</summary>
public sealed class CanonicalSha256Tests
{
    /// <summary>Standard SHA-256 vectors retain their exact lowercase digests.</summary>
    [Theory]
    [InlineData("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
    [InlineData("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    public void ComputesStandardByteVectors(string text, string expected)
    {
        ArgumentNullException.ThrowIfNull(text);
        Assert.Equal(expected, CanonicalSha256.Compute(System.Text.Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>A stream is hashed from its position in bounded reads, so a large file is not buffered whole.</summary>
    [Fact]
    public void HashesAStreamFromItsPositionInBoundedReads()
    {
        byte[] content = [.. Enumerable.Range(0, 1024 * 1024).Select(static index => (byte)index)];
        using ReadRecordingStream source = new(content) { Position = 3 };

        Assert.Equal(CanonicalSha256.Compute(content.AsSpan(3)), CanonicalSha256.Compute(source));
        Assert.InRange(source.LargestRead, 1, 64 * 1024);
        Assert.Equal(content.Length, source.Position);
    }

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

    /// <summary>Script and runtime pins allow mixed case without relaxing length or hexadecimal syntax.</summary>
    [Fact]
    public void MixedCasePinsStillRequireOneCompleteAsciiDigest()
    {
        string digest = string.Concat(Enumerable.Repeat("0123456789AbCdEf", 4));

        Assert.False(CanonicalSha256.IsValid(digest));
        Assert.True(CanonicalSha256.IsValidIgnoringCase(digest));
        Assert.False(CanonicalSha256.IsValidIgnoringCase(null));
        Assert.False(CanonicalSha256.IsValidIgnoringCase(digest[..63]));
        Assert.False(CanonicalSha256.IsValidIgnoringCase(digest + "0"));
        Assert.False(CanonicalSha256.IsValidIgnoringCase(digest[..63] + "G"));
        Assert.False(CanonicalSha256.IsValidIgnoringCase(digest[..63] + " "));
    }

    private sealed class ReadRecordingStream(byte[] content) : MemoryStream(content, writable: false)
    {
        public int LargestRead { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            LargestRead = Math.Max(LargestRead, buffer.Length);
            return base.Read(buffer);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            LargestRead = Math.Max(LargestRead, count);
            return base.Read(buffer, offset, count);
        }
    }
}
