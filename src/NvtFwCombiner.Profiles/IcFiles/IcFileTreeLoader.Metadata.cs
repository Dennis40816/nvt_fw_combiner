// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static ImmutableArray<string>? ReadMetadataMembership(YamlNode layout)
    {
        if (Optional(layout, "metadata-membership") is null)
        {
            return null;
        }

        ImmutableArray<string> members = Strings(layout, "metadata-membership");
        ImmutableDictionary<string, YamlNode> available = Index(Items(layout, "fields"));
        Require(members.All(available.ContainsKey), layout, "metadata-membership");
        return members;
    }

    private static ImmutableArray<IcMetadataViewDeclaration> ReadMetadataViews(YamlNode document)
    {
        ImmutableArray<string> declaredMembers = Strings(document, "ic");
        return [.. Items(document, "metadata-views").Select(node =>
        {
            YamlNode source = Required(node, "source");
            IcMetadataViewSource identity = new(Text(source, "family"), Text(source, "version"), Text(source, "content-hash"));
            ImmutableArray<string> members = Strings(node, "members");
            Require(members.All(declaredMembers.Contains), node, "metadata-views.members");
            long capacity = Hex(Required(node, "capacity"));
            if (capacity <= 0)
            {
                throw Error(node, IcFileErrorCode.InvalidField, "metadata-views.capacity");
            }

            IcMetadataViewBinding[] bindings = [.. Items(node, "bindings").Select(binding =>
                new IcMetadataViewBinding(Text(binding, "id"), Text(binding, "structure"),
                    [.. Items(binding, "targets").Select(ViewTarget)], Strings(binding, "evidence-refs")))];
            Require(bindings.Select(static binding => binding.StructureId).Distinct(StringComparer.Ordinal).Count() == bindings.Length,
                node, "metadata-views.structures");
            return new IcMetadataViewDeclaration(Text(node, "id"), identity, Text(node, "map"), members,
                capacity, [.. bindings], Strings(node, "evidence-refs"), node.Mark);
        })];
    }

    private static FirmwareMetadataReferenceTarget ViewTarget(YamlNode node)
    {
        // Schema admission requires exactly one closed typed target key.
        YamlEntry entry = Map(node).Entries[0];
        FirmwareMetadataReferenceTargetKind kind = entry.Key.Text switch
        {
            "field" => FirmwareMetadataReferenceTargetKind.Field,
            "span" => FirmwareMetadataReferenceTargetKind.Span,
            "series-ref" => FirmwareMetadataReferenceTargetKind.Series,
            "group" => FirmwareMetadataReferenceTargetKind.Group,
            _ => throw Error(node, IcFileErrorCode.UnknownField, entry.Key.Text),
        };
        try
        {
            return new FirmwareMetadataReferenceTarget(kind, Text(entry.Value));
        }
        catch (ArgumentException)
        {
            throw Error(entry.Value, IcFileErrorCode.InvalidField, "metadata-views.targets");
        }
    }
}
