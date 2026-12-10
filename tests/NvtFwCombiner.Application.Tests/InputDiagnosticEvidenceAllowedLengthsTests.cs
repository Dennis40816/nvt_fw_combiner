// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>The optional closed set of accepted lengths is validated, compared by sequence and serialized only when present.</summary>
public sealed class InputDiagnosticEvidenceAllowedLengthsTests
{
    private static InputDiagnosticEvidence Create(IEnumerable<long>? allowed, long? actual = 0x37001)
    {
        return new("reference-base", actual, null, null, null, allowed);
    }

    /// <summary>Input is stored ascending and null means no closed set.</summary>
    [Fact]
    public void AllowedLengthsAreStoredAscending()
    {
        Assert.Equal([0x37000L, 0x40000L], Create([0x40000, 0x37000]).AllowedLengths);
        Assert.Null(Create(null).AllowedLengths);
    }

    /// <summary>A closed set requires an observed length even when another fact is present.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(1L)]
    public void AllowedLengthsRequireActualLength(long? requiredEnd)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            new InputDiagnosticEvidence("bank", null, requiredEnd, null, null, [1L]));
        Assert.Equal("allowedLengths", exception.ParamName);
    }

    /// <summary>Mutating the caller's collection cannot change the captured accepted lengths.</summary>
    [Fact]
    public void AllowedLengthsSnapshotDoesNotFollowCallerMutation()
    {
        List<long> lengths = [0x40000, 0x37000];
        InputDiagnosticEvidence evidence = Create(lengths);

        lengths[0] = 1;
        lengths.Clear();
        lengths.Add(2);

        Assert.Equal([0x37000L, 0x40000L], evidence.AllowedLengths);
    }

    /// <summary>Zero, negative, duplicate and empty sets are rejected; null means no closed set.</summary>
    [Theory]
    [InlineData(new long[] { 0 })]
    [InlineData(new long[] { -1, 5 })]
    [InlineData(new long[] { 5, 5 })]
    [InlineData(new long[] { })]
    public void InvalidAllowedLengthsAreRejected(long[] lengths)
    {
        _ = Assert.Throws<ArgumentException>(() => Create(lengths));
    }

    /// <summary>Equality and hash compare the list by sequence, and a different list is a different value.</summary>
    [Fact]
    public void EqualityComparesAllowedLengthsBySequence()
    {
        InputDiagnosticEvidence left = Create([0x37000, 0x40000]);
        InputDiagnosticEvidence right = Create([0x40000, 0x37000]);
        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, Create([0x37000]));
        Assert.NotEqual(left, Create(null));
        Assert.Equal(Create(null), Create(null));
    }

    /// <summary>The field appears in JSON only when set, so existing reports keep their shape.</summary>
    [Fact]
    public void JsonOmitsAllowedLengthsWhenNull()
    {
        Assert.DoesNotContain("AllowedLengths", JsonSerializer.Serialize(Create(null)), StringComparison.Ordinal);
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(Create([0x40000, 0x37000])));
        JsonElement lengths = document.RootElement.GetProperty("AllowedLengths");
        Assert.Equal([0x37000L, 0x40000L], lengths.EnumerateArray().Select(static item => item.GetInt64()));
    }

    /// <summary>Bank-local lengths contradict the complete-file actual length, so translation drops them.</summary>
    [Fact]
    public void TranslateSourceDropsAllowedLengths()
    {
        InputDiagnosticEvidence local = new("bank", 0x37001, null, null, null, [0x37000, 0x40000]);
        InputDiagnosticEvidence projected = local.TranslateSource("reference-base", 0x80000, 0x100000);
        Assert.Equal(new InputDiagnosticEvidence("reference-base", 0x100000, null, null, null), projected);
        Assert.Equal([0x37000L, 0x40000L], local.AllowedLengths);
    }
}
