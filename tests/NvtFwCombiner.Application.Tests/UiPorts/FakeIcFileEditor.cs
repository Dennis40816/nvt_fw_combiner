// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable C2 fake over synthetic scalar fields; not a firmware/schema validator.</summary>
public sealed class FakeIcFileEditor : IIcFileEditor
{
    private readonly IcFileEditDocument _baseline;
    private readonly IcFileEditResult? _refusal;
    // UI-thread-only fixture state; every returned document is immutable.
    private IcFileEditDocument _current;

    /// <summary>Creates normal, empty or 500-field data and an optional deterministic refusal.</summary>
    public FakeIcFileEditor(UiPortSample sample = UiPortSample.Normal, IcFileEditResult? refusal = null)
    {
        int count = UiPortSamples.Count(sample);
        _baseline = new IcFileEditDocument("demo", "ic/demo.yaml", UiPortSamples.BaseHash,
            [.. Enumerable.Range(0, count).Select(index => Field(index, count))]);
        _current = _baseline;
        _refusal = refusal;
    }

    /// <inheritdoc />
    public ValueTask<IcFileEditResult> OpenAsync(string icId, CancellationToken cancellationToken)
    {
        return ValueTask.FromResult<IcFileEditResult>(cancellationToken.IsCancellationRequested
            ? new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.cancelled"))
            : _refusal is IcFileEditResult.NotFound or IcFileEditResult.Unavailable
            ? _refusal : icId == _current.IcId
                ? new IcFileEditResult.Opened(_current)
                : new IcFileEditResult.NotFound(UiPortSamples.Message("ic.file.not-found")));
    }

    /// <inheritdoc />
    public ValueTask<IcFileEditResult> ValidateAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ValueTask.FromResult(cancellationToken.IsCancellationRequested
            ? new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.cancelled"))
            : Validate(document, edits));
    }

    /// <inheritdoc />
    public ValueTask<IcFileEditResult> SaveAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.cancelled")));
        }

        IcFileEditResult validation = Validate(document, edits);
        if (validation is not IcFileEditResult.Valid)
        {
            return ValueTask.FromResult(validation);
        }

        ImmutableDictionary<string, RuleValue> values = edits.ToImmutableDictionary(
            static edit => edit.FieldId, static edit => edit.Value, StringComparer.Ordinal);
        _current = _current with
        {
            Fields = [.. _current.Fields.Select(field => values.TryGetValue(field.Id, out RuleValue? value)
                ? field with { Value = value } : field)],
        };
        return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Saved(_current));
    }

    /// <inheritdoc />
    public ValueTask<IcFileEditResult> RestoreFieldAsync(IcFileEditDocument document, string fieldId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.cancelled")));
        }
        IcFileField? original = _baseline.Fields.FirstOrDefault(field => field.Id == fieldId);
        IcFileEditResult validation = Validate(document, []);
        if (validation is not IcFileEditResult.Valid)
        {
            return ValueTask.FromResult(validation);
        }

        if (original is null || !original.IsEditable)
        {
            return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Invalid(
                [Issue(fieldId, original is null ? "UnknownId" : "ForbiddenTarget")]));
        }

        _current = _current with
        {
            Fields = [.. _current.Fields.Select(field => field.Id == fieldId ? original : field)],
        };
        return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Saved(_current));
    }

    /// <inheritdoc />
    public ValueTask<IcFileEditResult> RestoreFileAsync(IcFileEditDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.edit.cancelled")));
        }

        IcFileEditResult validation = Validate(document, []);
        if (validation is not IcFileEditResult.Valid)
        {
            return ValueTask.FromResult(validation);
        }

        _current = _baseline;
        return ValueTask.FromResult<IcFileEditResult>(new IcFileEditResult.Saved(_current));
    }

    private IcFileEditResult Validate(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits)
    {
        if (_refusal is not null)
        {
            return _refusal;
        }

        if (document.BaseHash != _current.BaseHash)
        {
            return new IcFileEditResult.BaseChanged(document.BaseHash, _current.BaseHash);
        }

        ImmutableArray<UiPortFieldIssue>.Builder issues = ImmutableArray.CreateBuilder<UiPortFieldIssue>();
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (IcFileEdit edit in edits)
        {
            IcFileField? field = _current.Fields.FirstOrDefault(field => field.Id == edit.FieldId);
            string? code = !seen.Add(edit.FieldId) ? "DuplicateTarget"
                : field is null ? "UnknownId"
                : !field.IsEditable ? "ForbiddenTarget"
                : edit.Value is not RuleValue.Number ? "WrongType"
                : string.IsNullOrWhiteSpace(edit.Reason) ? "MissingReason"
                : !field.AllowedValues.Contains(edit.Value) ? "SourceValidation" : null;
            if (code is not null)
            {
                issues.Add(Issue(edit.FieldId, code));
            }
        }

        return issues.Count == 0 ? new IcFileEditResult.Valid() : new IcFileEditResult.Invalid(issues.ToImmutable());
    }

    private static UiPortFieldIssue Issue(string fieldId, string code)
    {
        return new UiPortFieldIssue(fieldId, UiPortSamples.Message("ic.change." + code));
    }

    private static IcFileField Field(int index, int count)
    {
        bool readOnly = index == count - 1;
        return new IcFileField("size-" + UiPortSamples.Id(index), "ic.field.size", new RuleValue.Number(4096),
            IcFileFieldKind.Numeric, [new RuleValue.Number(4096), new RuleValue.Number(8192)],
            readOnly ? null : new IcFileEditTarget("demo", "main", IcFileTargetKind.Layout, null, "size"),
            readOnly ? UiPortSamples.Message("ic.field.read-only") : null, []);
    }
}
