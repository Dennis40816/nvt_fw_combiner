// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

public sealed partial class IcFileSchemaReuseTests
{
    private static IcFileSource[] ReadEmbedded()
    {
        return [.. IcTreeResourceFixture.EmbeddedResources()
            .Where(static pair => pair.Key.StartsWith(BuiltInIcTreeSource.ResourcePrefix, StringComparison.Ordinal) &&
                !pair.Key.EndsWith("/ic-files.lock.yaml", StringComparison.Ordinal))
            .Select(static pair => new IcFileSource(pair.Key[BuiltInIcTreeSource.ResourcePrefix.Length..], Encoding.UTF8.GetString(pair.Value)))];
    }

    // Frozen pre-cache document admission: independently re-read and validate each
    // embedded file, then reuse the existing semantic binder, never the cached reader.
    private static IcFileResult<IcRuleCatalog> ReadLegacy(IcFileSource[] sources)
    {
        try
        {
            Dictionary<string, string> text = IcFileTreeLoader.SnapshotSources(sources);
            ImmutableDictionary<string, YamlMapping>.Builder documents = ImmutableDictionary.CreateBuilder<string, YamlMapping>(StringComparer.Ordinal);
            foreach ((string path, string content) in text.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (path.StartsWith("schema/", StringComparison.Ordinal))
                {
                    continue;
                }
                IcFileResult<YamlNode> parsed = RestrictedYamlReader.Read(content);
                if (parsed is IcFileResult<YamlNode>.Failure failure)
                {
                    throw new IcBindingException(failure.Error with { Mark = failure.Error.Mark with { SourcePath = path } });
                }
                YamlMapping document = Map(WithSource(Value(parsed), path));
                using JsonDocument schema = IcFileTreeLoader.ReadSourceSchema(text[$"schema/{SchemaKind(path)}.schema.json"], text);
                IcSchemaValidator.Validate(document, schema.RootElement);
                documents.Add(path, document);
            }
            ImmutableDictionary<string, YamlMapping> snapshot = documents.ToImmutable();
            return new IcFileResult<IcRuleCatalog>.Success(IcFileTreeLoader.BindSnapshotChanges(snapshot, null,
                snapshot.Keys.ToImmutableHashSet(StringComparer.Ordinal),
                snapshot.Keys.Where(static path => path.StartsWith("ic/", StringComparison.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal)));
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<IcRuleCatalog>.Failure(error.Error);
        }
        catch (JsonException)
        {
            return new IcFileResult<IcRuleCatalog>.Failure(new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), "schema"));
        }
    }

    private static string SchemaKind(string path)
    {
        return path.Split('/')[0] switch
        {
            "ic" => "ic",
            "rules" => "rule",
            "parts" => "part",
            "definitions" => "definition",
            "tools" => "tool",
            "catalog" => "routes",
            _ => throw new InvalidOperationException("Unexpected embedded source kind."),
        };
    }

    // Assert.Equivalent omits internal properties such as PublishedRoutes. Walk
    // the entire typed value graph, preserving sequence order and dictionary keys.
    private static void AssertCompleteValue(object? expected, object? actual)
    {
        if (expected is null || expected is string || expected.GetType().IsPrimitive || expected.GetType().IsEnum)
        {
            Assert.Equal(expected, actual);
            return;
        }
        Assert.NotNull(actual);
        Assert.Equal(expected.GetType(), actual.GetType());
        if (expected.GetType().IsGenericType && expected.GetType().GetGenericTypeDefinition() == typeof(ImmutableArray<>) &&
            expected.GetType().GetProperty(nameof(ImmutableArray<>.IsDefault))?.GetValue(expected) is true)
        {
            Assert.True(expected.Equals(actual));
            return;
        }
        if (expected is IDictionary dictionary)
        {
            IDictionary other = Assert.IsType<IDictionary>(actual, exactMatch: false);
            Assert.Equal(dictionary.Count, other.Count);
            foreach (DictionaryEntry entry in dictionary)
            {
                Assert.True(other.Contains(entry.Key));
                AssertCompleteValue(entry.Value, other[entry.Key]);
            }
            return;
        }
        if (expected is IEnumerable sequence)
        {
            object?[] items = [.. sequence.Cast<object?>()];
            object?[] other = [.. Assert.IsType<IEnumerable>(actual, exactMatch: false).Cast<object?>()];
            Assert.Equal(items.Length, other.Length);
            foreach ((object? first, object? second) in items.Zip(other))
            {
                AssertCompleteValue(first, second);
            }
            return;
        }
        PropertyInfo[] properties = [.. expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(static property => property.Name != "EqualityContract" && property.GetIndexParameters().Length == 0)];
        // Propertyless records such as CompiledNoInputNormalization are leaves.
        if (properties.Length == 0)
        {
            Assert.Equal(expected, actual);
            return;
        }
        foreach (PropertyInfo property in properties)
        {
            AssertCompleteValue(property.GetValue(expected), property.GetValue(actual));
        }
    }
}
