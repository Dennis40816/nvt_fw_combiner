// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static List<IcMetadataBindingProjection> ReadBindings(Reader source, string structureId,
        FirmwareMetadataStructureDefinition definition)
    {
        List<IcMetadataBindingProjection> bindings = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (YamlNode node in source.List("bindings"))
        {
            Reader binding = new(node);
            string id = binding.String("id");
            if (!ids.Add(id))
            {
                throw Error(node, IcFileErrorCode.DuplicateId, id);
            }

            string input = binding.String("input");
            FirmwareMetadataReferenceTarget[] targets = [.. binding.List("targets").Select(Target)];
            string[] uses = [.. binding.List("uses").Select(Text)];
            string[] knownUses = ["map-resolution", "validation", "output-naming", "display", "version", "inspection",
                "formatting", "copy", "relocation", "integrity", "processor", "memory-projection", "report-classification"];
            if (uses.Any(use => !knownUses.Contains(use, StringComparer.Ordinal)) ||
                uses.Distinct(StringComparer.Ordinal).Count() != uses.Length || targets.Distinct().Count() != targets.Length)
            {
                throw Error(node, IcFileErrorCode.InvalidField, "bindings.uses/targets");
            }

            string? group = null;
            ImmutableArray<string> transforms = [];
            if (binding.Maybe("relocation") is { } relocation)
            {
                Reader reader = new(relocation);
                group = reader.String("group");
                transforms = [.. reader.List("transforms").Select(Text)];
                reader.Finish();
                if (!definition.ContainsReferenceTarget(new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Group, group)))
                {
                    throw Error(relocation, IcFileErrorCode.DanglingReference, group);
                }
            }

            if ((targets.Length == 0 || uses.Length == 0) && group is null)
            {
                throw Error(node, IcFileErrorCode.MissingField, "bindings.targets/uses");
            }

            FirmwareMetadataReferenceTarget? dangling = targets.FirstOrDefault(target => !definition.ContainsReferenceTarget(target));
            if (dangling is not null)
            {
                throw Error(node, IcFileErrorCode.DanglingReference, dangling.TargetId);
            }

            binding.Finish();
            bindings.Add(new IcMetadataBindingProjection(id, structureId, input, [.. targets], [.. uses], group, transforms));
        }

        return bindings;
    }

    private static FirmwareMetadataReferenceTarget Target(YamlNode node)
    {
        Reader source = new(node);
        List<FirmwareMetadataReferenceTarget> targets = [];
        (string Key, FirmwareMetadataReferenceTargetKind Kind)[] kinds =
        [
            ("field", FirmwareMetadataReferenceTargetKind.Field),
            ("span", FirmwareMetadataReferenceTargetKind.Span),
            ("series-ref", FirmwareMetadataReferenceTargetKind.Series),
            ("group", FirmwareMetadataReferenceTargetKind.Group),
        ];
        foreach ((string key, FirmwareMetadataReferenceTargetKind kind) in kinds)
        {
            if (source.OptionalString(key) is { } id)
            {
                targets.Add(new FirmwareMetadataReferenceTarget(kind, id));
            }
        }

        source.Finish();
        return targets.Count == 1 ? targets[0] : throw Error(node, IcFileErrorCode.InvalidField, "target");
    }

    private static List<IcMetadataSelectionProjection> ReadSelections(Reader source, string structureId,
        FirmwareMetadataStructureDefinition definition)
    {
        List<IcMetadataSelectionProjection> selections = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (YamlNode node in source.List("map-selection"))
        {
            Reader selection = new(node);
            string id = selection.String("id");
            if (!ids.Add(id))
            {
                throw Error(node, IcFileErrorCode.DuplicateId, id);
            }

            string input = selection.String("input");
            string[] fields = [.. selection.List("from-fields").Select(Text)];
            if (fields.Length == 0 || fields.Distinct(StringComparer.Ordinal).Count() != fields.Length)
            {
                throw Error(node, IcFileErrorCode.InvalidField, "map-selection.from-fields");
            }

            string? missing = fields.FirstOrDefault(id => !definition.Fields.Any(field => field.FieldId == id));
            if (missing is not null)
            {
                throw Error(node, IcFileErrorCode.DanglingReference, missing);
            }

            selection.Finish();
            // These are declared read prerequisites, not applicability predicates.
            // The IC files contain no expected values from which a predicate could be built.
            selections.Add(new IcMetadataSelectionProjection(id, structureId, input, [.. fields]));
        }

        return selections;
    }
}
