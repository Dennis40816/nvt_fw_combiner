// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Authoring;

public sealed partial class SavedRuleDocumentLifecycleUseCase
{
    private static readonly UiPortMessage StepsUnavailable = new("saved-rule.steps.unavailable", []);

    /// <inheritdoc />
    public SavedRuleStepProjection ReadSteps(SavedRuleFileSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return _fileCodec is ISavedRuleStepCodec codec
            ? codec.ReadSteps(session)
            : new SavedRuleStepProjection.Refused(SavedRuleFileStatus.Unavailable, StepsUnavailable);
    }

    /// <inheritdoc />
    public SavedRuleStepEditResult EditSteps(SavedRuleFileSession session, SavedRuleStepProjection.Ready steps)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(steps);
        if (_fileCodec is not ISavedRuleStepCodec codec)
        {
            return new SavedRuleStepEditResult(new SavedRuleFileResult(SavedRuleFileStatus.Unavailable),
                [new UiPortFieldIssue("steps", StepsUnavailable)]);
        }

        SavedRuleStepText written = codec.WriteSteps(session, steps);
        return new SavedRuleStepEditResult(written.Text is null
            ? new SavedRuleFileResult(SavedRuleFileStatus.InvalidDocument)
            : Edit(session, written.Text), written.Issues);
    }
}
