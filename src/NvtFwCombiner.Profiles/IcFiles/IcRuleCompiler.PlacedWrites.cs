// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        // Refuses an unsupported placement before any write range is resolved.
        private IcLocator.Marker? AdmitPlacementDeclaration(IcExternalInvocation declaration, IcResolvedProcessor resolution)
        {
            if (declaration.Placement is not { } placed)
            {
                return resolution.Placement is null ? null : throw Error(IcFileErrorCode.UnsupportedPlan, "placed-write");
            }

            IcLocatedField? field = selection.Layout.Fields.FirstOrDefault(field => field.Id == placed.Marker);
            return selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty &&
                field?.Resolved is { Kind: "structure", At: IcLocator.Marker marker }
                ? marker
                : throw Error(IcFileErrorCode.UnsupportedPlan, "placed-write");
        }

        private void AdmitPlacedWrite(IcExternalInvocation declaration, IcResolvedProcessor resolution,
            IcLocator.Marker? marker, CompositionOperation operation)
        {
            if (declaration.Placement is not { } placed || marker is null)
            {
                return;
            }

            if (resolution.Placement is not { } policy)
            {
                // V2 map preparation requires the declared marker artifact identity.
                // A host-resolved policy may bind an alias; a null policy cannot resolve it.
                if (Input(marker.Space).BindingId != marker.Space)
                {
                    throw Error(IcFileErrorCode.MissingFact, "placed-write");
                }

                // V2 omits placement obligations; shared authority narrowing still runs.
                return;
            }

            // This is admission of the canonical Backup contract, not another
            // marker resolver. The shared final-output validations locate and
            // audit the actual output, including ambiguity and inactive bytes.
            IcAddressedRange within = Range(placed.Within);
            IcAddressedRange search = Range(marker.Search);
            IcResolvedInput reference = Input(selection.Plan.Initial.Input
                ?? throw Error(IcFileErrorCode.MissingFact, CompositionAddressSpaceIds.ReferenceBase));
            if (!selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact))
            {
                throw Error(IcFileErrorCode.MissingFact, "ic-count");
            }

            long count = IcRuleSelector.ParseInteger(countFact);
            IcExpectedPlacement[] matches = [.. placed.ExpectedStart.Where(expected => expected.IcCount == count)];
            if (matches is not [IcExpectedPlacement expected])
            {
                throw Error(IcFileErrorCode.InvalidField, "placed-write.expected-start");
            }

            IcAddressedRange at = Range(expected.At);
            if (selection.Plan.Initial.Kind != IcInitialKind.Clone || placed.OnMismatch != "warn" ||
                marker.Space != selection.Plan.Initial.Input || search.Space != reference.BindingId ||
                marker.Match != "unique" || marker.MatchCount is not null ||
                !marker.Bytes.AsSpan().SequenceEqual(FirmwareNvtEndFlag.MarkerBytes) ||
                marker.Offset != FirmwareNvtEndFlag.BackupStartOffsetFromMarker ||
                marker.Length < placed.Length || placed.Length != policy.FirmwareConfigBackupLength ||
                within.Space != operation.TargetSpaceId || at.Space != within.Space ||
                within.Range != policy.ResolvedProcessorAuthority ||
                at.Range != new ByteRange(policy.ExpectedFirmwareConfigBackupStart, policy.FirmwareConfigBackupLength) ||
                !within.Range.Contains(at.Range) || !operation.TargetRange.Contains(within.Range) ||
                !Spaces[reference.BindingId].Contains(search.Range) ||
                !search.Range.Contains(new ByteRange(checked(at.Range.Start - marker.Offset), marker.Bytes.Length)) ||
                !selection.Layout.Regions.TryGetValue(marker.Within, out IcRegion? allowed) ||
                !allowed.Range.Contains(within.Range) || !allowed.Range.Contains(new ByteRange(at.Range.Start, marker.Length)))
            {
                throw Error(IcFileErrorCode.InvalidField, "placed-write");
            }

            Validations.AddRange(PostbuildPlacementRules.CreateRulePlacementValidations(policy, reference.BindingId));
            IcSourceContracts.AdmitHostPolicy(selection, request, policy, Validations);
        }
    }
}
