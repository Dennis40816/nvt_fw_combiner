// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    // Collection metadata describes TP inputs. Raw fields retain physical reference
    // coordinates for bank admission and execution through ProjectField.
    private static IcFileResult<IcMetadataProjection> ProjectReferenceBankField(IcLayout layout, IcLocatedField field)
    {
        IcFileResult<IcMetadataProjection> raw = ProjectField(layout, field);
        return raw is IcFileResult<IcMetadataProjection>.Success success && !layout.Banks.IsEmpty
            ? Attempt(field.Resolved.Declaration, () =>
            {
                IcMetadataProjection projection = success.Value;
                FirmwareMetadataStructure[] structures = [.. projection.Structures.Select(structure =>
                    ProjectReferenceBankStructure(layout, field, structure))];
                Dictionary<string, string> inputs = structures.ToDictionary(static structure => structure.StructureId,
                    static structure => structure.ArtifactBindingId, StringComparer.Ordinal);
                return projection with
                {
                    Structures = [.. structures],
                    Bindings = [.. projection.Bindings.Select(binding => binding.Input == CompositionAddressSpaceIds.ReferenceBase
                        ? binding with { Input = inputs[binding.StructureId] } : binding)],
                    Selections = [.. projection.Selections.Select(selection => selection.Input == CompositionAddressSpaceIds.ReferenceBase
                        ? selection with { Input = inputs[selection.StructureId] } : selection)],
                };
            })
            : raw;
    }

    private static FirmwareMetadataStructure ProjectReferenceBankStructure(
        IcLayout layout, IcLocatedField field, FirmwareMetadataStructure structure)
    {
        if (structure.ArtifactBindingId != CompositionAddressSpaceIds.ReferenceBase)
        {
            return structure;
        }

        IcBank[] banks = [.. layout.Banks.OrderBy(static bank => bank.Start)];
        if (banks.Length != 2 || banks[0].Start != 0 || banks[0].Start == banks[1].Start ||
            banks.Any(bank => bank.TpCodeRegion is null || !layout.Regions.ContainsKey(bank.TpCodeRegion)))
        {
            throw Error(field.Resolved.Declaration, IcFileErrorCode.MissingFact, "metadata.bank-geometry");
        }

        FirmwareAddressedRange physical = structure.Locator switch
        {
            FirmwareAbsoluteRangeLocator absolute => absolute.Range,
            FirmwareMarkerRelativeLocator marker => marker.SearchRange,
            _ => throw Error(field.Resolved.Declaration, IcFileErrorCode.UnsupportedPlan, "metadata.bank-locator"),
        };
        IcBank[] containing = [.. banks.Where(bank => layout.Regions[bank.TpCodeRegion!].Space == physical.AddressSpaceId &&
            layout.Regions[bank.TpCodeRegion!].Range.Contains(physical.Range))];
        if (containing is not [IcBank owner])
        {
            throw Error(field.Resolved.Declaration, IcFileErrorCode.RegionOutsideParent, "metadata.bank-range");
        }

        ByteRange local = new(checked(physical.Range.Start - owner.Start), physical.Range.Length);
        string region = banks[0].TpCodeRegion!;
        FirmwareAddressedRange range = new(layout.Regions[region].Space, local);
        if (!layout.Regions[region].Range.Contains(local))
        {
            throw Error(field.Resolved.Declaration, IcFileErrorCode.RegionOutsideParent, "metadata.bank-local-range");
        }

        FirmwareMetadataLocator locator = structure.Locator switch
        {
            FirmwareAbsoluteRangeLocator => new FirmwareAbsoluteRangeLocator(range, region),
            FirmwareMarkerRelativeLocator marker => new FirmwareMarkerRelativeLocator(range,
                marker.MarkerBytes.Bytes, marker.Selection, marker.ResultOffset, region),
            _ => throw Error(field.Resolved.Declaration, IcFileErrorCode.UnsupportedPlan, "metadata.bank-locator"),
        };
        string input = owner == banks[0] ? CompositionAddressSpaceIds.TpAInput : CompositionAddressSpaceIds.TpBInput;
        return new FirmwareMetadataStructure(structure.StructureId, input, structure.Definition, locator);
    }
}
