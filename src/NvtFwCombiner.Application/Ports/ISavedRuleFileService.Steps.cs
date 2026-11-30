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

/// <summary>Canonical text for a complete step list, or the field issues that refuse it.</summary>
public sealed record SavedRuleStepText(string? Text, ImmutableArray<UiPortFieldIssue> Issues);

/// <summary>Step projection seam of the format; the lifecycle keeps every file decision.</summary>
public interface ISavedRuleStepCodec : ISavedRuleFileCodec
{
    /// <summary>Projects every row of an admitted session or refuses the whole document.</summary>
    SavedRuleStepProjection ReadSteps(SavedRuleFileSession session);
    /// <summary>Writes the complete lists as canonical text without any IO.</summary>
    SavedRuleStepText WriteSteps(SavedRuleFileSession session, SavedRuleStepProjection.Ready steps);
}

public partial interface ISavedRuleFileService
{
    /// <summary>
    /// Projects admitted canonical declarations for either General mode. A format without a step
    /// codec is unavailable: every row is projected without losing information or none is.
    /// </summary>
    SavedRuleStepProjection ReadSteps(SavedRuleFileSession session);

    /// <summary>
    /// Replaces typed rows through the canonical reader/writer and existing Edit operation.
    /// Unsupported properties, stale handles and unknown kinds must refuse the entire edit.
    /// Enabled/notes are not yet persisted by v1; adapters must refuse unsupported changes.
    /// </summary>
    SavedRuleStepEditResult EditSteps(SavedRuleFileSession session, SavedRuleStepProjection.Ready steps);
}
