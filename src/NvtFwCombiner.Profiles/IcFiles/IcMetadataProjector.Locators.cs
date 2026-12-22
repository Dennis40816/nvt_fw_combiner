// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static (string Artifact, long Length, FirmwareMetadataLocator Locator) Locate(IcLayout layout, YamlNode node)
    {
        Reader source = new(node);
        string? kind = source.OptionalString("kind");
        if (kind is null)
        {
            (IcEndpoint endpoint, string? within, IcAddressedRange resolved) = FixedLocation(layout, source);
            FirmwareMetadataLocator locator = endpoint switch
            {
                IcEndpoint.Region relative => Relative(layout, relative, within, node),
                IcEndpoint.Absolute absolute => Absolute(layout, absolute, within, node),
                _ => throw Error(node, IcFileErrorCode.InvalidField, "at"),
            };
            return (endpoint.Space, resolved.Range.Length, locator);
        }

        string space = source.String("space");
        long length = Hex(source.Get("length"));
        string region = source.String("within");
        FirmwareMetadataLocator dynamicLocator = kind switch
        {
            "marker" => Marker(layout, source, region),
            "selected" => Selected(layout, source, region),
            _ => throw Error(node, IcFileErrorCode.InvalidField, "at.kind"),
        };
        source.Finish();
        return (space, length, dynamicLocator);
    }

    private static (IcEndpoint Endpoint, string? Within, IcAddressedRange Resolved) FixedLocation(IcLayout layout, Reader source)
    {
        string? within = source.OptionalString("within");
        IcEndpoint endpoint = Endpoint(source.Node, source);
        source.Finish();
        return (endpoint, within, IcRuleRanges.Resolve(layout, endpoint));
    }

    private static FirmwareRegionRelativeLocator Relative(IcLayout layout, IcEndpoint.Region endpoint,
        string? within, YamlNode node)
    {
        string region = within ?? endpoint.RegionId;
        _ = RegionSpace(layout, region, node);
        return new FirmwareRegionRelativeLocator(endpoint.RegionId, endpoint.Offset, region);
    }

    private static FirmwareAbsoluteRangeLocator Absolute(IcLayout layout, IcEndpoint.Absolute endpoint,
        string? within, YamlNode node)
    {
        string region = within ?? throw Error(node, IcFileErrorCode.MissingField, "at.within");
        string physicalSpace = RegionSpace(layout, region, node);
        return layout.Regions[region].Range.Contains(endpoint.Range)
            ? new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange(physicalSpace, endpoint.Range), region)
            : throw Error(node, IcFileErrorCode.RegionOutsideParent, "at.within");
    }

    private static string RegionSpace(IcLayout layout, string id, YamlNode node)
    {
        return layout.Regions.TryGetValue(id, out IcRegion? region) ? region.Space :
            throw Error(node, IcFileErrorCode.DanglingReference, id);
    }

    private static FirmwareMarkerRelativeLocator Marker(IcLayout layout, Reader source, string region)
    {
        IcAddressedRange search = IcRuleRanges.Resolve(layout, Endpoint(source.Get("search")));
        byte[] bytes = Convert.FromHexString(source.String("bytes"));
        long offset = Integer(source.Get("offset"));
        string match = source.String("match");
        int? count = source.Maybe("match-count") is { } value ? checked((int)Integer(value)) : null;
        FirmwareMarkerSelection selection = match switch
        {
            "unique" when count is null => new FirmwareUniqueMarkerSelection(),
            "lowest" when count is { } expected => new FirmwareTerminalMarkerSelection(FirmwareMarkerTerminal.LowestAddress, expected),
            "highest" when count is { } expected => new FirmwareTerminalMarkerSelection(FirmwareMarkerTerminal.HighestAddress, expected),
            _ => throw Error(source.Node, IcFileErrorCode.InvalidField, "match"),
        };
        return new FirmwareMarkerRelativeLocator(new FirmwareAddressedRange(RegionSpace(layout, region, source.Node), search.Range),
            bytes, selection, offset, region);
    }

    private static FirmwareMetadataFieldSelectedLocator Selected(IcLayout layout, Reader source, string region)
    {
        (string structureId, string fieldId) = Reference(source.String("from-fields"), source.Node);
        List<FirmwareMetadataFieldSelectedBranch> branches = [];
        long? offset = null;
        foreach (YamlNode node in source.List("cases"))
        {
            Reader branch = new(node);
            Reader when = new(branch.Get("when"));
            _ = when.String("fact");
            _ = when.String("kind");
            ulong minimum = checked((ulong)Integer(when.Get("at-least")));
            ulong maximum = checked((ulong)Integer(when.Get("at-most")));
            when.Finish();
            IcAddressedRange anchor = IcRuleRanges.Resolve(layout, Endpoint(branch.Get("anchor")));
            IcAddressedRange result = IcRuleRanges.Resolve(layout, Endpoint(branch.Get("result")));
            offset = checked(result.Range.Start - anchor.Range.Start);
            branches.Add(new FirmwareMetadataFieldSelectedBranch(minimum, maximum,
                new FirmwareAddressedRange(RegionSpace(layout, region, node), anchor.Range)));
            branch.Finish();
        }

        return new FirmwareMetadataFieldSelectedLocator(structureId, fieldId, branches,
            offset ?? throw Error(source.Node, IcFileErrorCode.MissingField, "cases"), region);
    }

    private static (string StructureId, string FieldId) Reference(string text, YamlNode source)
    {
        string[] parts = text.Split('.');
        return parts is ["fields", string structureId, string fieldId] && structureId.Length > 0 && fieldId.Length > 0
            ? (structureId, fieldId)
            : throw Error(source, IcFileErrorCode.InvalidField, "from-fields");
    }

    private static IcEndpoint Endpoint(YamlNode node)
    {
        Reader source = new(node);
        IcEndpoint endpoint = Endpoint(node, source);
        source.Finish();
        return endpoint;
    }

    private static IcEndpoint Endpoint(YamlNode node, Reader source)
    {
        _ = source.Get("space");
        if (source.Maybe("region") is not null)
        {
            _ = source.Maybe("offset");
            _ = source.Maybe("length");
        }
        else
        {
            _ = source.Get("start");
            _ = source.Get("end");
        }

        // The existing binder and HexRangeParser retain endpoint semantics;
        // this reader adds only exhaustive key-consumption accounting.
        return IcRuleBinder.Endpoint(node);
    }
}
