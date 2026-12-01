// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable C3 facade; the existing lifecycle owns all file decisions behind in-memory seams.</summary>
public sealed class FakeSavedRuleFileService : ISavedRuleFileService
{
    private readonly SavedRuleDocumentLifecycleUseCase _lifecycle;
    private readonly SavedRuleUiStorage _storage;
    private readonly SavedRuleUiCodec _codec;

    /// <summary>Creates normal, empty or 500-step data with an optional typed file refusal.</summary>
    public FakeSavedRuleFileService(UiPortSample sample = UiPortSample.Normal, SavedRuleFileStatus? refusal = null)
    {
        _codec = new SavedRuleUiCodec(sample);
        _storage = new SavedRuleUiStorage(_codec.InitialText, refusal);
        _lifecycle = new SavedRuleDocumentLifecycleUseCase(_storage, _codec);
    }

    /// <summary>Simulates an independent editor changing raw disk bytes.</summary>
    public void ChangeOnDisk(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _storage.ChangeOnDisk(text);
    }

    /// <inheritdoc />
    public SavedRuleFileResult Create(string text)
    {
        return _lifecycle.Create(text);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> OpenAsync(string documentReference, CancellationToken cancellationToken)
    {
        return _lifecycle.OpenAsync(documentReference, cancellationToken);
    }

    /// <inheritdoc />
    public SavedRuleFileValidation Validate(string text)
    {
        return _lifecycle.Validate(text);
    }

    /// <inheritdoc />
    public SavedRuleFileResult Edit(SavedRuleFileSession session, string text)
    {
        return _lifecycle.Edit(session, text);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> SaveAsync(SavedRuleFileSession session, CancellationToken cancellationToken,
        SavedRuleFileRevision? overwriteChoice = null)
    {
        return _lifecycle.SaveAsync(session, cancellationToken, overwriteChoice);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> SaveAsAsync(SavedRuleFileSession session, string targetReference,
        CancellationToken cancellationToken, SavedRuleFileRevision? overwriteChoice = null)
    {
        return _lifecycle.SaveAsAsync(session, targetReference, cancellationToken, overwriteChoice);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> ReloadAsync(SavedRuleFileSession session, CancellationToken cancellationToken,
        bool discardChanges = false)
    {
        return _lifecycle.ReloadAsync(session, cancellationToken, discardChanges);
    }

    /// <inheritdoc />
    public SavedRuleFileResult Close(SavedRuleFileSession session, bool discardChanges = false)
    {
        return _lifecycle.Close(session, discardChanges);
    }

    /// <inheritdoc />
    public SavedRuleStepProjection ReadSteps(SavedRuleFileSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return _codec.Project(session);
    }

    /// <inheritdoc />
    public SavedRuleStepEditResult EditSteps(SavedRuleFileSession session, SavedRuleStepProjection.Ready steps)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(steps);
        RuleRunStep[] rows = [.. steps.Pre, .. steps.Steps, .. steps.Post];
        if (rows.Select(static step => step.Id).Distinct(StringComparer.Ordinal).Count() != rows.Length)
        {
            return new SavedRuleStepEditResult(new SavedRuleFileResult(SavedRuleFileStatus.InvalidDocument),
                [new UiPortFieldIssue("steps", UiPortSamples.Message("saved-rule.step.duplicate-id"))]);
        }

        (string Phase, ImmutableArray<RuleRunStep> Rows)[] phases =
            [("pre", steps.Pre), ("steps", steps.Steps), ("post", steps.Post)];
        foreach ((string phase, ImmutableArray<RuleRunStep> phaseRows) in phases)
        {
            for (int index = 0; index < phaseRows.Length; index++)
            {
                RuleRunStep row = phaseRows[index];
                string path = FormattableString.Invariant($"$.{phase}[{index}]");
                if (!_codec.IsCurrentHandle(session, row))
                {
                    return new SavedRuleStepEditResult(new SavedRuleFileResult(SavedRuleFileStatus.InvalidDocument),
                        [new UiPortFieldIssue(path + ".handle", UiPortSamples.Message("saved-rule.step.stale-handle"))]);
                }
                if (!_codec.CanEdit(session.Document.CanonicalText, row))
                {
                    string field = !row.Enabled ? ".enabled" : row.Notes is not null ? ".notes" : ".conditions";
                    return new SavedRuleStepEditResult(new SavedRuleFileResult(SavedRuleFileStatus.InvalidDocument),
                        [new UiPortFieldIssue(path + field, UiPortSamples.Message("saved-rule.step.unsupported-edit"))]);
                }
            }
        }

        string text = _codec.Admit(steps);
        return new SavedRuleStepEditResult(_lifecycle.Edit(session, text), []);
    }
}
