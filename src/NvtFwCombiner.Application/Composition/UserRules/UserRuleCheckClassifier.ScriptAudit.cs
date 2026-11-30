// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

internal static partial class UserRuleCheckClassifier
{
    // Host findings are authoritative. Do not calculate a second diff or
    // subtract write ranges again while projecting a completed invocation.
    internal static ImmutableArray<UserRuleStepFacts> ScriptFacts(RuleRunScriptAudit? audit, string outputSpace, HashSet<string> usedStepIds)
    {
        List<UserRuleStepFacts> facts = [];
        foreach (UserScriptSequenceAudit step in audit?.Steps ?? [])
        {
            if (step.Disposition != UserScriptSequenceDisposition.Ran) { continue; }
            string id = "script-" + step.StepNumber.ToString(CultureInfo.InvariantCulture);
            while (!usedStepIds.Add(id)) { id += "-script"; }
            string space = step.Phase == UserScriptPhase.Pre ? step.InputSlot! : outputSpace;
            ImmutableArray<FirmwareAddressedRange> outside = [.. step.OutsideWriteRanges.Select(range => Located(range, space))];
            UserRuleScriptOutcome outcome = new(UserRuleScriptStatus.Succeeded, step.ExitCode, step.OriginalLength,
                step.ResultLength, [.. step.ChangedRanges.Select(range => Located(range, space))])
            {
                HostOutsideWrites = outside,
                ChangedInputSlots = [.. step.ChangedInputSlots],
                Warnings = [.. step.Warnings.Where(static warning => warning.Code == UserScriptWarningCode.Script)
                    .Select(warning => new UserRuleScriptWarning(warning.Message,
                        warning.Range is { } range ? Located(range, space) : null, warning.Region))],
            };
            facts.Add(new UserRuleStepFacts(id)
            {
                Script = outcome,
                ScriptInputSlot = step.Phase == UserScriptPhase.Pre ? step.InputSlot : null,
            });
        }
        return [.. facts];
    }

    private static FirmwareAddressedRange Located(UserScriptRange range, string space)
    {
        return new FirmwareAddressedRange(space, ByteRange.FromStartEndExclusive(range.Start, range.End));
    }
}
