// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Ports;

/// <summary>A canonical step projection or a typed refusal, without a second file lifecycle.</summary>
public abstract record SavedRuleStepProjection
{
    private SavedRuleStepProjection() { }
    /// <summary>Rows in declaration order, with phase retained separately from script execution order.</summary>
    public sealed record Ready(ImmutableArray<RuleRunStep> Pre, ImmutableArray<RuleRunStep> Steps,
        ImmutableArray<RuleRunStep> Post) : SavedRuleStepProjection;
    /// <summary>The adapter cannot project or edit this document.</summary>
    public sealed record Refused(SavedRuleFileStatus Status, UiPortMessage Message) : SavedRuleStepProjection;
}

/// <summary>An edit receipt using existing lifecycle statuses and unformatted field issues.</summary>
public sealed record SavedRuleStepEditResult(SavedRuleFileResult FileResult,
    ImmutableArray<UiPortFieldIssue> Issues);

public partial interface ISavedRuleFileService
{
    /// <summary>
    /// Projects admitted canonical declarations for either General mode. The existing staged codec
    /// remains unavailable until its adapter can project every row without losing information.
    /// </summary>
    SavedRuleStepProjection ReadSteps(SavedRuleFileSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new SavedRuleStepProjection.Refused(SavedRuleFileStatus.Unavailable,
            new UiPortMessage("saved-rule.steps.unavailable", []));
    }

    /// <summary>
    /// Replaces typed rows through the canonical reader/writer and existing Edit operation.
    /// Unsupported properties, stale handles and unknown kinds must refuse the entire edit.
    /// Enabled/notes are not yet persisted by v1; adapters must refuse unsupported changes.
    /// </summary>
    SavedRuleStepEditResult EditSteps(SavedRuleFileSession session, SavedRuleStepProjection.Ready steps)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(steps);
        return new SavedRuleStepEditResult(new SavedRuleFileResult(SavedRuleFileStatus.Unavailable),
            [new UiPortFieldIssue("steps", new UiPortMessage("saved-rule.steps.unavailable",
                []))]);
    }
}
