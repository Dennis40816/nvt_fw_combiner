// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static IcMetadataProjection LocatedGroup(IcLayout layout, Reader source)
    {
        Reader at = new(source.Get("at"));
        if (at.String("kind") != "group")
        {
            throw Error(at.Node, IcFileErrorCode.InvalidField, "at.kind");
        }

        // Binding resolves the definition and applies these locations to the
        // children. Validate each resulting component once, below.
        foreach (YamlNode location in at.List("locations"))
        {
            Reader member = new(location);
            _ = member.String("id");
            _ = member.Get("at");
            member.Finish();
        }
        at.Finish();

        foreach (YamlNode child in source.List("fields"))
        {
            ValidateGroupComponent(layout, child);
        }

        FirmwareAbFormatPolicy[] policies = [.. source.List("format-policy").Select(node => Value(ProjectFormatPolicy(node)))];
        source.Finish();
        // A group declares independently located data, not a Domain metadata
        // structure. Its children do not add structures or consumer bindings.
        return new IcMetadataProjection([], [], [], []) { FormatPolicies = [.. policies] };
    }

    private static void ValidateGroupComponent(IcLayout layout, YamlNode node)
    {
        Reader source = new(node);
        string id = source.String("id");
        if (source.String("kind") != "scalar")
        {
            throw Error(node, IcFileErrorCode.MissingFact, "group.component-kind");
        }
        _ = source.Flag("required", false);
        long length = ComponentLength(layout, source.Get("at"));
        if (source.String("decoder") == "dpcmi-version")
        {
            // This existing formatted value is a declaration, not a scalar
            // Domain decoder. No version value is calculated here.
            source.Finish();
        }
        else
        {
            _ = ScalarField(source, id, new ByteRange(0, length));
        }
    }

    private static long ComponentLength(IcLayout layout, YamlNode node)
    {
        if (OptionalText(node, "kind") is not null)
        {
            throw Error(node, IcFileErrorCode.MissingFact, "group.component-location");
        }

        (IcEndpoint endpoint, string? within, IcAddressedRange resolved) = FixedLocation(layout, new Reader(node));
        if (endpoint is IcEndpoint.Absolute absolute)
        {
            if (within is not null || layout.RegionContainment != "loose")
            {
                _ = Absolute(layout, absolute, within, node);
            }
        }
        else if (endpoint is IcEndpoint.Region relative)
        {
            _ = Relative(layout, relative, within, node);
        }

        return CheckInputRange(layout.Inputs, resolved, node,
            IcSourceContracts.MetadataSourceTemplateLength(layout.Id, layout.SourceEnvelope, resolved.Space, layout.Size.Length));
    }

    internal static long CheckInputRange(IReadOnlyDictionary<string, IcInput> inputs, IcAddressedRange resolved, YamlNode node,
        long? metadataTemplateLength = null)
    {
        if (!inputs.TryGetValue(resolved.Space, out IcInput? input))
        {
            throw Error(node, IcFileErrorCode.DanglingReference, "at.space");
        }
        AddressSpace space;
        try
        {
            space = metadataTemplateLength is { } length
                ? new AddressSpace(resolved.Space, length, AddressSpaceMutability.Immutable)
                : IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, node.Mark);
        }
        catch (IcBindingException)
        {
            throw Error(node, IcFileErrorCode.RegionOutsideParent, "at.input-length");
        }
        return space.Contains(resolved.Range)
            ? resolved.Range.Length
            : throw Error(node, IcFileErrorCode.RegionOutsideParent, "at.input-length");
    }
}
