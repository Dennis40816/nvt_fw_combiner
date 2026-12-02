// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

// This preparation seam has no production caller. It translates declarations;
// Domain alone validates and decodes the resulting metadata definitions.
internal static partial class IcMetadataProjector
{
    internal static IcMetadataProjection Project(IcLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        List<FirmwareMetadataStructure> structures = [];
        List<IcMetadataBindingProjection> bindings = [];
        List<IcMetadataSelectionProjection> selections = [];
        List<string> requiredStructures = [];
        List<IcCommonFirmwareVersionProjection> formatted = [];
        List<FirmwareAbFormatPolicy> policies = [];
        List<IcFileError> errors = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        Dictionary<string, (string SourceId, FirmwareMetadataStructureDefinition Definition)> definitions = new(StringComparer.Ordinal);
        foreach (IcLocatedField field in layout.Fields)
        {
            bool selected = layout.MetadataMembership is not { } membership || membership.Contains(field.Id, StringComparer.Ordinal);
            if (!selected && (field.Resolved.Kind != "projection" || !field.Required))
            {
                continue;
            }

            if (!ids.Add(field.Id))
            {
                errors.Add(new IcFileError(IcFileErrorCode.DuplicateId, field.Resolved.Declaration.Mark, field.Id));
                continue;
            }

            IcFileResult<IcMetadataProjection> result = ProjectField(layout, field);
            if (result is IcFileResult<IcMetadataProjection>.Failure failure)
            {
                errors.Add(failure.Error with { RelatedSubject = field.Id });
                continue;
            }

            IcMetadataProjection value = ((IcFileResult<IcMetadataProjection>.Success)result).Value;
            // Map membership selects structures. Required formatting still owns
            // resolution prerequisites when all of its structures are selected.
            if (!selected && !value.RequiredStructureIds.All(id =>
                layout.MetadataMembership.GetValueOrDefault().Contains(id, StringComparer.Ordinal)))
            {
                continue;
            }
            AddStructures(field, value.Structures, structures, definitions, errors);

            bindings.AddRange(value.Bindings);
            selections.AddRange(value.Selections);
            requiredStructures.AddRange(value.RequiredStructureIds);
            formatted.AddRange(value.FormattedProjections);
            policies.AddRange(value.FormatPolicies);
        }

        ValidateSelectedPrerequisites(layout, structures, errors);

        // Unknown integrity remains a blocker. A rule-scoped preserve declaration
        // contributes no CRC value, decoder or verification result.
        ValidateFormattedTargets(layout, structures, formatted, errors);
        errors.AddRange(layout.Integrity.Where(static integrity => integrity.Kind == "unknown")
            .Select(integrity => new IcFileError(IcFileErrorCode.MissingFact, layout.Mark,
                $"integrity.{integrity.Id}", integrity.Reason)));
        return new IcMetadataProjection([.. structures.OrderBy(static structure => structure.StructureId, StringComparer.Ordinal)],
            [.. bindings], [.. selections], [.. errors])
        {
            RequiredStructureIds = [.. requiredStructures],
            FormattedProjections = [.. formatted],
            FormatPolicies = [.. policies],
        };
    }

    internal static IcFileResult<IcMetadataProjection> ProjectField(IcLayout layout, IcLocatedField field)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(field);
        return Attempt(field.Resolved.Declaration, () =>
        {
            Reader source = new(field.Resolved.Declaration);
            string id = source.String("id");
            string kind = source.String("kind");
            bool required = source.Flag("required", false);
            if (id != field.Id || required != field.Required)
            {
                throw Error(source.Node, IcFileErrorCode.InvalidField, "located-field");
            }

            if (kind == "group")
            {
                return LocatedGroup(layout, source);
            }

            if (kind == "projection")
            {
                return ProjectFormatted(source, id, required);
            }

            if (kind != "structure")
            {
                // Groups and formatted projections are not scalar Domain decoders.
                // Rejecting them retains the missing contract instead of fabricating a structure.
                throw Error(source.Node, IcFileErrorCode.MissingFact, $"{kind}.domain-structure");
            }

            YamlNode at = source.Get("at");
            (string artifact, long length, FirmwareMetadataLocator locator) = Locate(layout, at);
            FirmwareMetadataStructureDefinition definition = Definition(source, field.DefinitionId, id, length);
            List<IcMetadataBindingProjection> bindings = ReadBindings(source, id, definition);
            List<IcMetadataSelectionProjection> selections = ReadSelections(source, id, definition);
            source.Finish();
            FirmwareMetadataStructure structure = new(id, artifact, definition, locator);
            return new IcMetadataProjection([structure], [.. bindings], [.. selections], [])
            {
                RequiredStructureIds = required ? [id] : [],
            };
        });
    }

    private static IcMetadataProjection LocatedGroup(IcLayout layout, Reader source)
    {
        Reader at = new(source.Get("at"));
        if (at.String("kind") != "group")
        {
            throw Error(at.Node, IcFileErrorCode.InvalidField, "at.kind");
        }

        // The binder has applied each explicit location to its child declaration.
        foreach (YamlNode location in at.List("locations"))
        {
            Reader member = new(location);
            _ = member.String("id");
            _ = Locate(layout, member.Get("at"));
            member.Finish();
        }

        at.Finish();
        YamlNode[] children = [.. source.List("fields")];
        if (children.Length != 0)
        {
            throw Error(children[0], IcFileErrorCode.MissingFact, "group.domain-structure");
        }

        FirmwareAbFormatPolicy[] policies = [.. source.List("format-policy").Select(node => Value(ProjectFormatPolicy(node)))];

        source.Finish();
        return new IcMetadataProjection([], [], [], []) { FormatPolicies = [.. policies] };
    }

    private static IcFileResult<T> Attempt<T>(YamlNode source, Func<T> project)
    {
        try
        {
            return new IcFileResult<T>.Success(project());
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<T>.Failure(error.Error);
        }
        catch (ArgumentException)
        {
            return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.InvalidField, source.Mark, "metadata-invariant"));
        }
        catch (OverflowException)
        {
            return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.RangeOverflow, source.Mark, "metadata"));
        }
        catch (FormatException)
        {
            return new IcFileResult<T>.Failure(new IcFileError(IcFileErrorCode.InvalidField, source.Mark, "metadata-hex"));
        }
    }

    // Each reader owns one mapping. Finish is mandatory at every successful
    // boundary, including nested maps, so new keys cannot be silently ignored.
    private sealed class Reader
    {
        private readonly HashSet<string> _read = new(StringComparer.Ordinal);

        internal Reader(YamlNode node)
        {
            Node = Map(node);
            HashSet<string> keys = new(StringComparer.Ordinal);
            foreach (YamlEntry entry in Node.Entries)
            {
                if (!keys.Add(entry.Key.Text))
                {
                    throw Error(entry.Key, IcFileErrorCode.DuplicateKey, entry.Key.Text);
                }
            }
        }

        internal YamlMapping Node { get; }

        internal YamlNode? Maybe(string key)
        {
            _ = _read.Add(key);
            return Optional(Node, key);
        }

        internal YamlNode Get(string key)
        {
            return Maybe(key) ?? throw Error(Node, IcFileErrorCode.MissingField, key);
        }

        internal string String(string key)
        {
            return Text(Get(key));
        }

        internal string? OptionalString(string key)
        {
            return Maybe(key) is { } value ? Text(value) : null;
        }

        internal ImmutableArray<YamlNode> List(string key)
        {
            return Maybe(key) is { } value ? Items(value) : [];
        }

        internal bool Flag(string key, bool fallback)
        {
            return Maybe(key) is { } value ? Boolean(value) : fallback;
        }

        internal void Finish()
        {
            YamlEntry? unread = Node.Entries.FirstOrDefault(entry => !_read.Contains(entry.Key.Text));
            if (unread is not null)
            {
                throw Error(unread.Key, IcFileErrorCode.UnknownField, unread.Key.Text);
            }
        }
    }
}

// Incomplete projections are diagnostic evidence only, never admitted metadata.
internal sealed record IcMetadataProjection(
    ImmutableArray<FirmwareMetadataStructure> Structures,
    ImmutableArray<IcMetadataBindingProjection> Bindings,
    ImmutableArray<IcMetadataSelectionProjection> Selections,
    ImmutableArray<IcFileError> Errors)
{
    internal bool IsComplete => Errors.IsEmpty;

    internal ImmutableArray<string> RequiredStructureIds { get; init; } = [];

    internal ImmutableArray<IcCommonFirmwareVersionProjection> FormattedProjections { get; init; } = [];

    internal ImmutableArray<FirmwareAbFormatPolicy> FormatPolicies { get; init; } = [];
}

internal sealed record IcMetadataBindingProjection(
    string Id, string StructureId, string Input,
    ImmutableArray<FirmwareMetadataReferenceTarget> Targets, ImmutableArray<string> Uses,
    string? RelocationGroup, ImmutableArray<string> Transforms);

internal sealed record IcMetadataSelectionProjection(
    string Id, string StructureId, string Input, ImmutableArray<string> FieldIds);
