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
        List<IcFileError> errors = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        Dictionary<string, FirmwareMetadataStructureDefinition> definitions = new(StringComparer.Ordinal);
        foreach (IcLocatedField field in layout.Fields)
        {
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
            // The loader admits globally unique definition ids and permits
            // only placement overrides. Preserve that shared logical identity,
            // which Domain A/B policy validation requires across artifacts.
            foreach (FirmwareMetadataStructure structure in value.Structures)
            {
                string definitionId = structure.Definition.DefinitionId;
                if (definitions.TryGetValue(definitionId, out FirmwareMetadataStructureDefinition? shared))
                {
                    if (shared.LengthBytes != structure.LengthBytes)
                    {
                        errors.Add(new IcFileError(IcFileErrorCode.InvalidField, field.Resolved.Declaration.Mark,
                            "definition.length", field.Id));
                        continue;
                    }

                    structures.Add(new FirmwareMetadataStructure(structure.StructureId, structure.ArtifactBindingId, shared, structure.Locator));
                }
                else
                {
                    definitions.Add(definitionId, structure.Definition);
                    structures.Add(structure);
                }
            }

            bindings.AddRange(value.Bindings);
            selections.AddRange(value.Selections);
            requiredStructures.AddRange(value.RequiredStructureIds);
        }

        foreach (FirmwareMetadataStructure structure in structures)
        {
            if (structure.Locator is FirmwareMetadataFieldSelectedLocator selected &&
                !structures.Any(candidate => candidate.StructureId == selected.PrerequisiteStructureId &&
                    candidate.Fields.Any(field => field.FieldId == selected.PrerequisiteFieldId &&
                        field.Encoding == FirmwareMetadataEncoding.UnsignedInteger)))
            {
                errors.Add(new IcFileError(IcFileErrorCode.DanglingReference,
                    layout.Fields.First(field => field.Id == structure.StructureId).Resolved.Declaration.Mark,
                    selected.PrerequisiteStructureId, selected.PrerequisiteFieldId));
            }
        }

        // Unknown integrity is retained as a blocker, never converted to none.
        errors.AddRange(layout.Integrity.Where(static integrity => integrity.Kind == "unknown")
            .Select(integrity => new IcFileError(IcFileErrorCode.MissingFact, layout.Mark,
                $"integrity.{integrity.Id}", integrity.Reason)));
        return new IcMetadataProjection([.. structures.OrderBy(static structure => structure.StructureId, StringComparer.Ordinal)],
            [.. bindings], [.. selections], [.. errors])
        {
            RequiredStructureIds = [.. requiredStructures],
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

        foreach (YamlNode policy in source.List("format-policy"))
        {
            _ = Value(ProjectFormatPolicy(policy));
            throw Error(policy, IcFileErrorCode.MissingFact, "format-policy.structure-bindings");
        }

        source.Finish();
        return new IcMetadataProjection([], [], [], []);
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
}

internal sealed record IcMetadataBindingProjection(
    string Id, string StructureId, string Input,
    ImmutableArray<FirmwareMetadataReferenceTarget> Targets, ImmutableArray<string> Uses,
    string? RelocationGroup, ImmutableArray<string> Transforms);

internal sealed record IcMetadataSelectionProjection(
    string Id, string StructureId, string Input, ImmutableArray<string> FieldIds);
