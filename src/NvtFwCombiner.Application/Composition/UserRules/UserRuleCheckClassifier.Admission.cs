using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

internal static partial class UserRuleCheckClassifier
{
    // These are invariants of resolved facts, not a replacement for YAML or IC
    // admission. Unsupported facts cannot accidentally produce an empty pass.
    private static bool HasSupportedFacts(UserRuleCheckRequest request)
    {
        if (request.Layout is not { } layout || string.IsNullOrWhiteSpace(layout.OutputAddressSpaceId) ||
            layout.Capacity <= 0 || request.RequestedOutputLength is <= 0 || request.FinalOutputLength is < 0 || !Enum.IsDefined(request.DpVersion) ||
            layout.Sizes.IsDefault || layout.Regions.IsDefault || layout.Integrity.IsDefault || request.Steps.IsDefault)
        {
            return false;
        }
        bool invalid = layout.Sizes.Any(static size => size <= 0) || layout.Sizes.Distinct().Count() != layout.Sizes.Length ||
            layout.Regions.Any(static region => region is null || string.IsNullOrWhiteSpace(region.Id) ||
                !ValidRange(region.Location) || !Enum.IsDefined(region.Access)) ||
            layout.Regions.Select(static region => (region.Id, region.Location.AddressSpaceId)).Distinct().Count() != layout.Regions.Length ||
            layout.Integrity.Any(static item => item is null || string.IsNullOrWhiteSpace(item.Id) ||
                !Enum.IsDefined(item.Kind) || item.Coverage.IsDefault || item.Coverage.Any(static range => !ValidRange(range))) ||
            layout.Integrity.Select(static item => item.Id).Distinct(StringComparer.Ordinal).Count() != layout.Integrity.Length ||
            request.Steps.Any(static step => step is null || string.IsNullOrWhiteSpace(step.StepId)) ||
            request.Steps.Select(static step => step.StepId).Distinct(StringComparer.Ordinal).Count() != request.Steps.Length;
        return !invalid && request.Steps.All(step => ValidStep(step, layout));
    }

    private static bool ValidStep(UserRuleStepFacts step, UserRuleResolvedLayout layout)
    {
        string scriptSpace = step.ScriptInputSlot ?? layout.OutputAddressSpaceId;
        bool invalid = (step.ScriptInputSlot is not null && (step.Script is null || string.IsNullOrWhiteSpace(step.ScriptInputSlot))) ||
            step.Writes.IsDefault || step.Reads.IsDefault || step.RegionReferences.IsDefault || step.RecalculatesIntegrityIds.IsDefault ||
            step.Writes.Any(write => !ValidRange(write) || write.AddressSpaceId != scriptSpace) ||
            step.Reads.Any(static read => read is null || string.IsNullOrWhiteSpace(read.InputId) ||
                !ValidRange(read.Location) || read.InputLength is < 0) ||
            step.RegionReferences.Any(static reference => reference is null || string.IsNullOrWhiteSpace(reference.RegionId) ||
                string.IsNullOrWhiteSpace(reference.AddressSpaceId)) ||
            step.RecalculatesIntegrityIds.Any(id => !layout.Integrity.Any(integrity => integrity.Id == id));
        return !invalid && (step.Script is not { } script || (Enum.IsDefined(script.Status) && !script.ChangedRanges.IsDefault &&
            script.BeforeLength is not < 0 && script.AfterLength is not < 0 &&
            !script.ChangedInputSlots.IsDefault && script.ChangedInputSlots.All(static slot => !string.IsNullOrWhiteSpace(slot)) &&
            !script.Warnings.IsDefault && script.Warnings.All(warning => warning is not null &&
                !string.IsNullOrWhiteSpace(warning.Message) && (warning.Location is null ||
                    (ValidRange(warning.Location) && warning.Location.AddressSpaceId == scriptSpace))) &&
            (script.HostOutsideWrites is not { } outside || (!outside.IsDefault &&
                outside.All(range => ValidRange(range) && range.AddressSpaceId == scriptSpace))) &&
            script.ChangedRanges.All(range => ValidRange(range) && range.AddressSpaceId == scriptSpace) &&
            (script.Status != UserRuleScriptStatus.Succeeded ||
                (script.ExitCode == 0 && script.BeforeLength is not null && script.AfterLength is not null)) &&
            (script.Status != UserRuleScriptStatus.NonZeroExit || script.ExitCode is not null and not 0)));
    }

    private static bool ValidRange(FirmwareAddressedRange? range)
    {
        return range is not null && !string.IsNullOrWhiteSpace(range.AddressSpaceId) && range.Range.Length > 0;
    }
}
