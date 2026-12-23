// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcFileSource(string Path, string Text);

// Binding failures never leave Profiles; an outward entry runs its binding through IcDocument.Bind.
internal sealed class IcBindingException(IcFileError error) : Exception(error.Code.ToString())
{
    internal IcFileError Error { get; } = error;
}

internal static class IcDocument
{
    internal static YamlMapping Map(YamlNode node)
    {
        return node as YamlMapping ?? throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static YamlNode WithSource(YamlNode node, string path)
    {
        SourceMark mark = node.Mark with { SourcePath = path };
        return node switch
        {
            YamlScalar scalar => scalar with { Mark = mark },
            YamlSequence sequence => sequence with { Mark = mark, Items = [.. sequence.Items.Select(item => WithSource(item, path))] },
            YamlMapping mapping => mapping with
            {
                Mark = mark,
                Entries = [.. mapping.Entries.Select(entry => new YamlEntry(
                    (YamlScalar)WithSource(entry.Key, path), WithSource(entry.Value, path)))],
            },
            _ => throw Error(node, IcFileErrorCode.InvalidDocument),
        };
    }

    internal static YamlNode Required(YamlNode node, string key)
    {
        return Optional(node, key) ?? throw Error(node, IcFileErrorCode.MissingField, key);
    }

    internal static YamlNode? Optional(YamlNode node, string key)
    {
        return Map(node).Entries.FirstOrDefault(entry => StringComparer.Ordinal.Equals(entry.Key.Text, key))?.Value;
    }

    internal static string Text(YamlNode node)
    {
        return node is YamlScalar { Kind: YamlScalarKind.String } scalar
            ? scalar.Text : throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static string Text(YamlNode node, string key)
    {
        return Text(Required(node, key));
    }

    internal static string? OptionalText(YamlNode node, string key)
    {
        return Optional(node, key) is { } value ? Text(value) : null;
    }

    internal static ImmutableArray<YamlNode> Items(YamlNode node)
    {
        return node is YamlSequence sequence ? sequence.Items : throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static ImmutableArray<YamlNode> Items(YamlNode node, string key)
    {
        return Optional(node, key) is { } value ? Items(value) : [];
    }

    internal static ImmutableArray<string> Strings(YamlNode node, string key)
    {
        return [.. Items(node, key).Select(Text)];
    }

    internal static bool Boolean(YamlNode node)
    {
        return node is YamlScalar { Kind: YamlScalarKind.Boolean } scalar
            ? bool.Parse(scalar.Text) : throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static long Integer(YamlNode node)
    {
        return node is YamlScalar { Kind: YamlScalarKind.Integer } scalar &&
            long.TryParse(scalar.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value)
            ? value : throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static long Hex(YamlNode node)
    {
        ulong value = Value(HexRangeParser.ParseUnsigned(Text(node), node.Mark));
        return value <= long.MaxValue ? (long)value : throw Error(node, IcFileErrorCode.UnsignedOverflow);
    }

    internal static T Value<T>(IcFileResult<T> result)
    {
        return result switch
        {
            IcFileResult<T>.Success success => success.Value,
            IcFileResult<T>.Failure failure => throw new IcBindingException(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC file result."),
        };
    }

    /// <summary>Runs one outward entry and maps its first binding failure to the caller's refusal.</summary>
    internal static T Bind<T>(Func<T> bind, Func<IcFileError, T> refuse)
    {
        try
        {
            return bind();
        }
        catch (IcBindingException error)
        {
            return refuse(error.Error);
        }
    }

    /// <summary>Raises a located refusal for the surrounding entry to return.</summary>
    internal static T Refuse<T>(IcFileError error)
    {
        return Value<T>(new IcFileResult<T>.Failure(error));
    }

    internal static ImmutableDictionary<string, YamlNode> Index(IEnumerable<YamlNode> nodes)
    {
        YamlNode[] snapshot = [.. nodes];
        _ = Value(IcFileIdIndex.RequireUnique(snapshot.Select(node => new IdDeclaration("local", Text(node, "id"), node.Mark))));
        return snapshot.ToImmutableDictionary(node => Text(node, "id"), StringComparer.Ordinal);
    }

    internal static IEnumerable<YamlNode> Walk(YamlNode node)
    {
        yield return node;
        IEnumerable<YamlNode> children = node switch
        {
            YamlMapping mapping => mapping.Entries.Select(static entry => entry.Value),
            YamlSequence sequence => sequence.Items,
            YamlScalar => [],
            _ => throw new InvalidOperationException("Unknown YAML node."),
        };
        foreach (YamlNode child in children.SelectMany(Walk))
        {
            yield return child;
        }
    }

    internal static IcBindingException Error(YamlNode node, IcFileErrorCode code, string? subject = null)
    {
        return new IcBindingException(new IcFileError(code, node.Mark, subject));
    }
}
