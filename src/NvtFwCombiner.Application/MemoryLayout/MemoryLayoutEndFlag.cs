using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.MemoryLayout;

/// <summary>Display-only source inspection and declared position, translated to output coordinates.</summary>
public sealed record MemoryLayoutEndFlag(string SlotId, string ParentRegionId, FirmwareAddressedRange OutputRange,
    long? Marker, long? ExpectedMarker, bool IsExpected, bool IsSourcePosition)
{
    /// <summary>No observed marker; the range is a declared TP search area only.</summary>
    public bool IsPending => Marker is null;
    /// <summary>Existing declaration or compiled placement disagrees with the observed position.</summary>
    public bool IsMismatch => Marker is { } actual && ExpectedMarker is { } expected && actual != expected;
}

public static partial class MemoryLayoutProjector
{
    private static System.Collections.ObjectModel.ReadOnlyCollection<MemoryLayoutEndFlag> ProjectEndFlags(CompiledComposition composition,
        ActiveSessionSnapshot authoring, FirmwareMapGeometry? map, string addressSpace, IReadOnlyList<MemoryLayoutSectionLocator> sections,
        Func<string, ByteRange, IReadOnlyList<ByteRange>> locate)
    {
        if (map is null || composition.V2Details.ExperienceId == ExperienceIds.GeneralMerge) { return []; }
        var facts = new List<MemoryLayoutEndFlag>();
        FirmwareNvtEndFlagResolution declaration = composition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution;
        foreach (CompiledInputSpaceBinding binding in composition.V2Details.InputContract.SpaceBindings)
        {
            CompiledInputSlotRequirement slot = composition.V2Details.InputContract.Slots.Single(slot => slot.SlotId == binding.SlotId);
            if (slot.ArtifactClass != CompiledInputArtifactClass.TpFirmware && slot.Role != "reference-base") { continue; }
            AuthoringInputSlotStatus? status = authoring.InputSlotStatuses.FirstOrDefault(status => status.SlotId == slot.SlotId);
            FirmwareConfigMetadata? backup = status?.Inspection?.Tp is { Issue: null } tp ? tp.Metadata : status?.Observation.Backup;
            if (composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } banks })
            {
                foreach (CompiledReferenceBank bank in banks.Banks)
                {
                    CompiledReferenceBankObservation? observed = status?.Observation.ReferenceBanks.FirstOrDefault(item => item.BankId == bank.BankId);
                    Add(bank.Reference.ArtifactId, slot.SlotId, observed?.Backup,
                        bank.LocalComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution,
                        bank.LocalComposition, slot.Role == "reference-base");
                }
            }
            else { Add(binding.AddressSpaceId, slot.SlotId, backup, declaration, composition, slot.Role == "reference-base"); }
        }
        return facts.AsReadOnly();

        void Add(string space, string slot, FirmwareConfigMetadata? backup, FirmwareNvtEndFlagResolution rule,
            CompiledComposition local, bool reference)
        {
            bool loaded = authoring.Slots.Any(state => state.DefinitionId == slot && state.SelectedPath is not null);
            long? actual = backup is { } metadata ? checked(metadata.StructureStart - FirmwareNvtEndFlag.BackupStartOffsetFromMarker) : null;
            long? expected = local.V2Details.Provenance.ValidationRequirements
                .OfType<CompiledFirmwareConfigBackupExpectedAddressValidation>().FirstOrDefault()?.ExpectedStart;
            expected = expected is { } start ? checked(start - FirmwareNvtEndFlag.BackupStartOffsetFromMarker) : rule.EndFlag?.Position.Range.Start;
            ByteRange? source = actual is { } marker
                ? ByteRange.FromStartEndExclusive(backup!.Value.StructureStart, checked(marker + FirmwareNvtEndFlag.MarkerBytes.Length))
                : !loaded ? rule.EndFlag?.TouchRange?.Range : null;
            if (source is not { } range) { return; }
            // Translate the envelope endpoints through the existing source trace, including pending bindings.
            foreach (ByteRange first in locate(space, new ByteRange(range.Start, 1)))
            {
                long offset = checked(first.Start - range.Start);
                if (!locate(space, new ByteRange(range.EndExclusive - 1, 1)).Any(last => last.Start == range.EndExclusive - 1 + offset)) { continue; }
                var output = new ByteRange(first.Start, range.Length);
                long? found = actual is { } a ? checked(a + offset) : null;
                long? target = expected is { } e ? checked(e + offset) : null;
                AddRange(output, false);
                if (found is not null && target is { } wanted && target != found)
                {
                    AddRange(new ByteRange(checked(wanted + FirmwareNvtEndFlag.BackupStartOffsetFromMarker), range.Length), true);
                }

                void AddRange(ByteRange display, bool expectedBox)
                {
                    FirmwareRegion? parent = sections.FirstOrDefault(section => section.ContentRole == MemoryContentRole.Tp && section.Range.Contains(display))?.CanonicalRegion;
                    parent ??= map.Regions.Where(region => region.Owner == FirmwareRegionOwner.Tp && region.Range.Contains(display))
                        .MinBy(static region => region.Range.Length);
                    if (parent is not null)
                    {
                        facts.Add(new(slot, parent.RegionId, new(addressSpace, display), found, target, expectedBox,
                            reference));
                    }
                }
            }
        }
    }
}
