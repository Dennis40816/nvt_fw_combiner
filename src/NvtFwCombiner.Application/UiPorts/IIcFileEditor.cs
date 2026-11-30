// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>Application projection of the existing scalar override target vocabulary.</summary>
public enum IcFileTargetKind
{
    /// <summary>An existing layout scalar.</summary>
    Layout,
    /// <summary>An existing region scalar.</summary>
    Region,
    /// <summary>An existing field scalar.</summary>
    Field,
    /// <summary>An unambiguous setting default.</summary>
    Setting,
}

/// <summary>Stable semantic target, never a parser for a display field id.</summary>
public sealed record IcFileEditTarget(string IcId, string LayoutId, IcFileTargetKind Kind,
    string? Id, string Property);

/// <summary>Typed tree shape; scalar values reuse RuleValue and groups have no scalar value.</summary>
public enum IcFileFieldKind
{
    /// <summary>A structural group.</summary>
    Group,
    /// <summary>A string scalar.</summary>
    Text,
    /// <summary>An integer scalar.</summary>
    Numeric,
    /// <summary>A boolean scalar.</summary>
    Flag,
}

/// <summary>One immutable field; a missing target or a reason makes it read-only.</summary>
public sealed record IcFileField(string Id, string LabelKey, RuleValue? Value, IcFileFieldKind Kind,
    ImmutableArray<RuleValue> AllowedValues, IcFileEditTarget? Target, UiPortMessage? ReadOnlyReason,
    ImmutableArray<IcFileField> Children)
{
    /// <summary>Only explicitly admitted scalar targets are editable.</summary>
    public bool IsEditable => Target is not null && ReadOnlyReason is null && Kind != IcFileFieldKind.Group;
}

/// <summary>An opened field tree and formatter-produced H3 base stamp; adapters never recompute H3.</summary>
public sealed record IcFileEditDocument(string IcId, string File, string BaseHash,
    ImmutableArray<IcFileField> Fields);

/// <summary>One requested scalar replacement; the existing override contract requires a nonblank reason.</summary>
public sealed record IcFileEdit(string FieldId, RuleValue Value, string Reason);

/// <summary>Closed edit outcomes; failures never carry a replacement document.</summary>
public abstract record IcFileEditResult
{
    private IcFileEditResult() { }

    /// <summary>An immutable opened tree, without a write.</summary>
    public sealed record Opened(IcFileEditDocument Document) : IcFileEditResult;
    /// <summary>The complete edit set passed canonical admission without writing or publishing.</summary>
    public sealed record Valid : IcFileEditResult;
    /// <summary>An override or restore was persisted and reloaded before returning this document.</summary>
    public sealed record Saved(IcFileEditDocument Document) : IcFileEditResult;
    /// <summary>The complete edit set was refused; no partial changes were saved.</summary>
    public sealed record Invalid(ImmutableArray<UiPortFieldIssue> Issues) : IcFileEditResult;
    /// <summary>The exact built-in base changed; this result never confirms a new stamp.</summary>
    public sealed record BaseChanged(string ExpectedHash, string? ActualHash) : IcFileEditResult;
    /// <summary>Storage could not publish; the message code distinguishes the IO cause.</summary>
    public sealed record CannotWrite(UiPortMessage Message) : IcFileEditResult;
    /// <summary>The requested unit or source is absent.</summary>
    public sealed record NotFound(UiPortMessage Message) : IcFileEditResult;
    /// <summary>The staged adapter cannot supply this operation or safely read its source.</summary>
    public sealed record Unavailable(UiPortMessage Message) : IcFileEditResult;
}

/// <summary>Typed projection of override admission and reload transactions, without a second validator.</summary>
public interface IIcFileEditor
{
    /// <summary>Reads a tree; unrecognized fields remain visible and read-only with a reason.</summary>
    ValueTask<IcFileEditResult> OpenAsync(string icId, CancellationToken cancellationToken);
    /// <summary>Validates all edits using the original schema/binders, without saving or notifying.</summary>
    ValueTask<IcFileEditResult> ValidateAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits,
        CancellationToken cancellationToken);
    /// <summary>Compares the base and saves only user overrides; stale or invalid sets write nothing.</summary>
    ValueTask<IcFileEditResult> SaveAsync(IcFileEditDocument document, ImmutableArray<IcFileEdit> edits,
        CancellationToken cancellationToken);
    /// <summary>Removes one field's user customization, preserving other fields and the packed source.</summary>
    ValueTask<IcFileEditResult> RestoreFieldAsync(IcFileEditDocument document, string fieldId,
        CancellationToken cancellationToken);
    /// <summary>Removes this file's user customization, revealing packed content without rewriting it.</summary>
    ValueTask<IcFileEditResult> RestoreFileAsync(IcFileEditDocument document, CancellationToken cancellationToken);
}
