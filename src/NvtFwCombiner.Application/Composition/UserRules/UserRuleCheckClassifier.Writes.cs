using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

internal static partial class UserRuleCheckClassifier
{
    private static void CheckWrite(
        UserRuleCheckRequest request, int stepIndex, FirmwareAddressedRange write, long outputLength,
        List<(string StepId, FirmwareAddressedRange Location)> earlierWrites, List<CompositionIssueReference> issues)
    {
        UserRuleStepFacts step = request.Steps[stepIndex];
        if (write.Range.EndExclusive > outputLength)
        {
            Add(issues, UserRuleCheckKind.WritePastOutputLength, step.StepId,
                new UserRuleCheckEvidence.Write(write, outputLength), [OutputLocation(step.StepId, write)]);
        }
        foreach ((string earlierStepId, FirmwareAddressedRange earlierWrite) in earlierWrites)
        {
            if (Intersect(write, earlierWrite) is { } intersection)
            {
                Add(issues, UserRuleCheckKind.OverlappingWrites, step.StepId,
                    new UserRuleCheckEvidence.Overlap(earlierStepId, step.StepId, intersection),
                    [OutputLocation(earlierStepId, intersection), OutputLocation(step.StepId, intersection)], earlierStepId, step.StepId);
            }
        }
        CheckWritePolicy(request, stepIndex, write, issues);
    }

    private static void CheckWritePolicy(UserRuleCheckRequest request, int stepIndex,
        FirmwareAddressedRange write, List<CompositionIssueReference> issues)
    {
        UserRuleStepFacts step = request.Steps[stepIndex];
        foreach (UserRuleRegion region in request.Layout.Regions.OrderBy(static item => item.Id, StringComparer.Ordinal))
        {
            if ((region.Access is RegionAccessKind.Hidden or RegionAccessKind.ReadOnly) &&
                Intersect(write, region.Location) is { } intersection)
            {
                Add(issues, UserRuleCheckKind.RestrictedRegionWrite, step.StepId,
                    new UserRuleCheckEvidence.Access(region.Id, region.Access, intersection),
                    [ScriptLocation(step.StepId, intersection, step.ScriptInputSlot, region.Id)], region.Id);
            }
        }
        CheckIntegrity(request, stepIndex, write, issues);
    }

    private static void CheckIntegrity(
        UserRuleCheckRequest request, int stepIndex, FirmwareAddressedRange write, List<CompositionIssueReference> issues)
    {
        UserRuleStepFacts step = request.Steps[stepIndex];
        foreach (UserRuleIntegrity integrity in request.Layout.Integrity.OrderBy(static item => item.Id, StringComparer.Ordinal))
        {
            if (integrity.Kind is not (UserRuleIntegrityKind.Crc or UserRuleIntegrityKind.Checksum) ||
                request.Steps.Skip(stepIndex).Any(candidate => candidate.RecalculatesIntegrityIds.Contains(integrity.Id)))
            {
                continue;
            }
            foreach (FirmwareAddressedRange coverage in integrity.Coverage
                .OrderBy(static item => item.AddressSpaceId, StringComparer.Ordinal)
                .ThenBy(static item => item.Range.Start).ThenBy(static item => item.Range.EndExclusive))
            {
                if (Intersect(write, coverage) is { } intersection)
                {
                    Add(issues, UserRuleCheckKind.IntegrityNotRecalculated, step.StepId,
                        new UserRuleCheckEvidence.Integrity(integrity, intersection),
                        [ScriptLocation(step.StepId, intersection, step.ScriptInputSlot)], integrity.Id);
                }
            }
        }
    }

    private static void CheckScript(
        UserRuleStepFacts step, string outputSpace, List<CompositionIssueReference> issues, string? inputSlot = null)
    {
        if (step.Script is not { } script)
        {
            return;
        }
        UserRuleCheckKind? failure = script.Status switch
        {
            UserRuleScriptStatus.Succeeded => null,
            UserRuleScriptStatus.NonZeroExit => UserRuleCheckKind.ScriptNonZeroExit,
            UserRuleScriptStatus.TimedOut => UserRuleCheckKind.ScriptTimedOut,
            UserRuleScriptStatus.InterpreterNotFound => UserRuleCheckKind.InterpreterNotFound,
            UserRuleScriptStatus.InputUnreadable => UserRuleCheckKind.InputUnreadable,
            _ => UserRuleCheckKind.InvalidFacts,
        };
        if (failure is { } kind)
        {
            Add(issues, kind, step.StepId, new UserRuleCheckEvidence.Script(outputSpace, script, []), operationId: step.StepId);
            return;
        }
        ByteRange[] allowed = [.. step.Writes.Select(static write => write.Range)];
        FirmwareAddressedRange[] outside = script.HostOutsideWrites is { } observed ? [.. observed] : [.. script.ChangedRanges
            .SelectMany(change => change.Range.Subtract(allowed))
            .Distinct().OrderBy(static range => range.Start).ThenBy(static range => range.EndExclusive)
            .Select(range => new FirmwareAddressedRange(outputSpace, range))];
        if (outside.Length > 0)
        {
            Add(issues, UserRuleCheckKind.ScriptWriteOutsideDeclaredRange, step.StepId,
                new UserRuleCheckEvidence.Script(outputSpace, script, [.. outside]),
                [.. outside.Select(range => ScriptLocation(step.StepId, range, inputSlot))]);
        }
        if (script.BeforeLength != script.AfterLength)
        {
            Add(issues, UserRuleCheckKind.ScriptLengthChanged, step.StepId,
                new UserRuleCheckEvidence.Script(outputSpace, script, [.. outside]), operationId: step.StepId);
        }
        foreach (string slot in script.ChangedInputSlots)
        {
            Add(issues, UserRuleCheckKind.ScriptInputCopyChanged, step.StepId,
                new UserRuleCheckEvidence.Script(outputSpace, script, [.. outside]),
                [new CompositionIssueLocation(slot, slotId: slot, operationId: step.StepId)], slot, step.StepId);
        }
        foreach (UserRuleScriptWarning warning in script.Warnings)
        {
            CompositionIssueLocation[] locations = warning.Location is { } location
                ? [ScriptLocation(step.StepId, location, inputSlot, warning.RegionId)]
                : warning.RegionId is { } region
                    ? [new CompositionIssueLocation(outputSpace, inputSlot, operationId: step.StepId, regionId: region)] : [];
            Add(issues, UserRuleCheckKind.ScriptWarning, step.StepId, new UserRuleCheckEvidence.ScriptMessage(warning.Message),
                locations, warning.Message, step.StepId);
        }
    }

    private static CompositionIssueLocation ScriptLocation(string stepId, FirmwareAddressedRange range,
        string? inputSlot, string? regionId = null)
    {
        return inputSlot is null ? OutputLocation(stepId, range, regionId)
            : new CompositionIssueLocation(range.AddressSpaceId, inputSlot, operationId: stepId,
                sourceRange: range.Range, regionId: regionId);
    }

    private static FirmwareAddressedRange? Intersect(FirmwareAddressedRange left, FirmwareAddressedRange right)
    {
        return left.AddressSpaceId == right.AddressSpaceId && left.Range.Intersect(right.Range) is { } range
            ? new FirmwareAddressedRange(left.AddressSpaceId, range) : null;
    }
}
