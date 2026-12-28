using System.Text;
using System.Text.Json;
using Nvt.Core.Persistence;

namespace NvtFwCombiner.Infrastructure.Tests.Bundles;

/// <summary>Tests the strict JSON contract used by NFC document decoders.</summary>
public sealed class StrictJsonDocumentReaderTests
{
    /// <summary>Verifies one valid nested JSON value is preserved.</summary>
    [Fact]
    public void ParseReturnsValidDocument()
    {
        using JsonDocument document = Parse(/*lang=json,strict*/ """
            { "name": "bundle", "entries": [{ "id": "one" }, { "id": "two" }] }
            """);

        Assert.Equal("bundle", document.RootElement.GetProperty("name").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("entries").GetArrayLength());
    }

    /// <summary>Verifies duplicate keys fail in root and nested objects.</summary>
    [Theory]
    [InlineData(/*lang=json,strict*/ "{\"id\":1,\"id\":2}")]
    [InlineData(/*lang=json,strict*/ "{\"entry\":{\"id\":1,\"id\":2}}")]
    [InlineData(/*lang=json,strict*/ "[{\"id\":1,\"id\":2}]")]
    public void ParseRejectsDuplicateKeys(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Exception exception = AssertStrictJsonFailure(Encoding.UTF8.GetBytes(json), 1024, 16);
        Assert.Contains("id", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Verifies escaped and literal spellings of one property remain duplicates.</summary>
    [Fact]
    public void ParseRejectsEscapedEquivalentKeys()
    {
        _ = AssertStrictJsonFailure("{\"id\":1,\"\\u0069d\":2}"u8.ToArray(), 1024, 16);
    }

    /// <summary>Verifies equal keys in separate objects remain valid.</summary>
    [Fact]
    public void ParseAllowsKeysRepeatedAcrossObjects()
    {
        using JsonDocument document = Parse(/*lang=json,strict*/ "[{\"id\":1},{\"id\":2}]");
        Assert.Equal(2, document.RootElement.GetArrayLength());
    }

    /// <summary>Verifies returned documents cannot observe later caller-buffer mutation.</summary>
    [Fact]
    public void ParseSnapshotsCallerMemory()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(/*lang=json,strict*/ "{\"value\":1}");
        using JsonDocument document = LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 8);

        bytes[^2] = (byte)'2';

        Assert.Equal(1, document.RootElement.GetProperty("value").GetInt32());
        Assert.Equal(/*lang=json,strict*/ "{\"value\":1}", document.RootElement.GetRawText());
    }

    /// <summary>Verifies a private immutable snapshot avoids the defensive complete-buffer copy.</summary>
    [Fact]
    public void ParseOwnedSnapshotAvoidsSecondCompleteBufferAllocation()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            /*lang=json,strict*/ $"{{\"payload\":\"{new string('a', 1024 * 1024)}\"}}");
        using (LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 8, useOwnedSnapshot: true))
        {
        }

        using (LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 8))
        {
        }

        long ownedAllocation = MeasureMinimumAllocation(
            () => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 8, useOwnedSnapshot: true));
        long defensiveAllocation = MeasureMinimumAllocation(
            () => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length, 8));

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"STRICT_JSON_OWNERSHIP bytes={bytes.Length} " +
            $"ownedAllocated={ownedAllocation} defensiveAllocated={defensiveAllocation}");

        Assert.True(
            ownedAllocation < bytes.Length / 4,
            $"Owned parsing allocated enough for a second complete snapshot; " +
            $"payload={bytes.Length}, owned={ownedAllocation}.");
        Assert.True(
            defensiveAllocation >= bytes.Length,
            $"Defensive parsing did not allocate the required complete snapshot; " +
            $"payload={bytes.Length}, defensive={defensiveAllocation}.");
    }

    /// <summary>Verifies byte and depth bounds fail closed.</summary>
    [Fact]
    public void ParseRejectsInputsOutsideCallerBounds()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(/*lang=json,strict*/ "{\"id\":1}");
        byte[] nested = Encoding.UTF8.GetBytes(/*lang=json,strict*/ "{\"entry\":{}}");
        _ = Assert.Throws<JsonException>(() => LocalJsonDocument.DeserializeStrict(bytes, bytes.Length - 1, 8));
        _ = Assert.ThrowsAny<JsonException>(() => LocalJsonDocument.DeserializeStrict(nested, nested.Length, 1));
    }

    /// <summary>Verifies BOM, comments, trailing commas, and multiple roots are rejected.</summary>
    [Fact]
    public void ParseRejectsNoncanonicalJsonFraming()
    {
        byte[] withBom = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("{}")];

        _ = AssertStrictJsonFailure(withBom, 16, 8);
        _ = Assert.ThrowsAny<JsonException>(() => Parse(/*lang=json*/ "{/* comment */\"id\":1}"));
        _ = Assert.ThrowsAny<JsonException>(() => Parse(/*lang=json*/ "{\"id\":1,}"));
        _ = Assert.ThrowsAny<JsonException>(() => Parse("{}{}"));
    }

    /// <summary>Verifies parser limits themselves must be positive.</summary>
    [Fact]
    public void ParseRejectsInvalidLimits()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("{}");
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => LocalJsonDocument.DeserializeStrict(bytes, 0, 8));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => LocalJsonDocument.DeserializeStrict(bytes, 8, 0));
    }

    private static Exception AssertStrictJsonFailure(byte[] bytes, int maximumBytes, int maximumDepth)
    {
        // System.Text.Json supplies the exact exception type and localized diagnostic.
        JsonException expected = Assert.ThrowsAny<JsonException>(() =>
        {
            using JsonDocument document = JsonDocument.Parse(bytes, new JsonDocumentOptions
            {
                AllowDuplicateProperties = false,
                MaxDepth = maximumDepth,
            });
        });
        Exception actual = Assert.Throws(expected.GetType(), () =>
        {
            using JsonDocument document = LocalJsonDocument.DeserializeStrict(bytes, maximumBytes, maximumDepth);
        });
        Assert.Equal(expected.Message, actual.Message);
        return actual;
    }

    private static JsonDocument Parse(string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        return LocalJsonDocument.DeserializeStrict(bytes, 1024, 16);
    }

    private static long MeasureAllocation(Func<JsonDocument> parse)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        using JsonDocument document = parse();
        _ = document.RootElement.ValueKind;
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static long MeasureMinimumAllocation(Func<JsonDocument> parse)
    {
        long minimum = long.MaxValue;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            minimum = Math.Min(minimum, MeasureAllocation(parse));
        }

        return minimum;
    }
}
