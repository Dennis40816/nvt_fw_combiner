using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

// Application owns whether user facts block output. Domain retains range and
// access vocabulary; Profiles retains firmware declarations. No I/O or clock.
internal static partial class UserRuleCheckClassifier
{
    internal static UserRuleCheckResult Classify(UserRuleCheckRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<CompositionIssueReference> issues = [];
        if (!HasSupportedFacts(request))
        {
            Add(issues, UserRuleCheckKind.InvalidFacts, "request", new UserRuleCheckEvidence.Invalid(
                "Resolved facts require valid lengths, named spaces, unique identities and defined enum values."));
            return new UserRuleCheckResult([.. issues]);
        }

        UserRuleResolvedLayout layout = request.Layout;
        long outputLength = request.RequestedOutputLength ?? layout.Capacity;
        // Stable order: size, unknown integrity by id, then execution step order
        // (references, reads, writes, script), and finally naming. Within a write:
        // bounds, earlier-write pairs, regions by id, integrity by id and range.
        if (request.CheckDeclaredOutputLength && (request.FinalOutputLength ?? request.RequestedOutputLength) is { } requested && !layout.Sizes.Contains(requested))
        {
            Add(issues, UserRuleCheckKind.OutputLengthNotDeclared, "output",
                new UserRuleCheckEvidence.Size(requested, [.. layout.Sizes.Order()]));
        }
        foreach (UserRuleIntegrity integrity in layout.Integrity.OrderBy(static item => item.Id, StringComparer.Ordinal)
            .Where(static item => item.Kind == UserRuleIntegrityKind.Unknown))
        {
            Add(issues, UserRuleCheckKind.UnknownIntegrity, integrity.Id,
                new UserRuleCheckEvidence.Integrity(integrity, null));
        }

        List<(string StepId, FirmwareAddressedRange Location)> earlierWrites = [];
        for (int index = 0; index < request.Steps.Length; index++)
        {
            UserRuleStepFacts step = request.Steps[index];
            CheckReferences(layout, step, issues);
            CheckReads(step, issues);
            foreach (FirmwareAddressedRange write in step.Writes)
            {
                CheckWrite(request, index, write, outputLength, earlierWrites, issues);
            }
            earlierWrites.AddRange(step.Writes.Select(write => (step.StepId, write)));
            if (step.Script is { Status: UserRuleScriptStatus.Succeeded } script)
            {
                foreach (FirmwareAddressedRange change in script.ChangedRanges)
                {
                    CheckWritePolicy(request, index, change, issues);
                }
            }
            CheckScript(step, step.ScriptInputSlot ?? layout.OutputAddressSpaceId, issues, step.ScriptInputSlot);
        }
        if (request.DpVersion == UserRuleDpVersionStatus.Unreadable)
        {
            Add(issues, UserRuleCheckKind.DpVersionUnreadable, "dp-version",
                new UserRuleCheckEvidence.Naming("xxxx"));
        }
        return new UserRuleCheckResult([.. issues]);
    }

    private static void CheckReferences(
        UserRuleResolvedLayout layout, UserRuleStepFacts step, List<CompositionIssueReference> issues)
    {
        foreach (UserRuleRegionReference reference in step.RegionReferences)
        {
            if (!layout.Regions.Any(region => region.Id == reference.RegionId &&
                region.Location.AddressSpaceId == reference.AddressSpaceId))
            {
                CompositionIssueLocation location = new(reference.AddressSpaceId,
                    operationId: step.StepId, regionId: reference.RegionId);
                Add(issues, UserRuleCheckKind.MissingRegion, step.StepId,
                    new UserRuleCheckEvidence.RegionReference(reference), [location]);
            }
        }
    }

    private static void CheckReads(UserRuleStepFacts step, List<CompositionIssueReference> issues)
    {
        foreach (UserRuleRead read in step.Reads)
        {
            CompositionIssueLocation location = new(read.Location.AddressSpaceId, read.InputId,
                operationId: step.StepId, sourceRange: read.Location.Range);
            if (read.InputLength is not { } inputLength)
            {
                Add(issues, UserRuleCheckKind.InputUnreadable, step.StepId,
                    new UserRuleCheckEvidence.Read(read, 0), [location]);
                continue;
            }
            long filledLength = Math.Max(0, checked(read.Location.Range.EndExclusive - Math.Max(inputLength, read.Location.Range.Start)));
            if (filledLength > 0)
            {
                Add(issues, read.Padding is null ? UserRuleCheckKind.InputTooShort : UserRuleCheckKind.PaddingApplied,
                    step.StepId, new UserRuleCheckEvidence.Read(read, filledLength), [location]);
            }
        }
    }

    private static void Add(
        List<CompositionIssueReference> issues, UserRuleCheckKind kind, string subject,
        UserRuleCheckEvidence evidence, CompositionIssueLocation[]? locations = null, string variant = "",
        string? operationId = null)
    {
        (string code, string severity, string message) = UserRuleCheckCodes.Describe(kind);
        CompositionIssueLocation[] knownLocations = locations ?? [];
        CompositionIssue issue = new(code, evidence is UserRuleCheckEvidence.ScriptMessage annotation ? annotation.Message : message, operationId ?? knownLocations.FirstOrDefault()?.OperationId, severity);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.UserRule, code, subject, variant,
            knownLocations.FirstOrDefault());
        issues.Add(new CompositionIssueReference(cause, severity,
            new CompositionIssueUserRuleDetail(kind, issue, evidence), knownLocations));
    }

    private static CompositionIssueLocation OutputLocation(
        string stepId, FirmwareAddressedRange range, string? regionId = null)
    {
        return new CompositionIssueLocation(range.AddressSpaceId,
            operationId: stepId, outputRange: range.Range, regionId: regionId);
    }
}
