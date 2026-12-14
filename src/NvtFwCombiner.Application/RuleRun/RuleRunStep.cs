// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.RuleRun;

/// <summary>Adapter-owned identity. Application retains it without inspecting its implementation.</summary>
public abstract record RuleRunHandle
{
    /// <summary>Creates an opaque adapter identity.</summary>
    protected RuleRunHandle() { }
}

/// <summary>Display projection of the canonical step vocabulary; no kind grants execution capability.</summary>
public enum RuleRunStepKind
{
    /// <summary>Copies an input range.</summary>
    Copy,
    /// <summary>Replaces a target from an input range.</summary>
    Replace,
    /// <summary>Fills a target range.</summary>
    Fill,
    /// <summary>Patches an encoded scalar.</summary>
    Patch,
    /// <summary>Transforms a declared scalar.</summary>
    Transform,
    /// <summary>Invokes declared integrity processing; unknown integrity must be refused.</summary>
    Integrity,
    /// <summary>Initializes the work image.</summary>
    Initialize,
    /// <summary>Overlays declared sources.</summary>
    Overlay,
    /// <summary>Checks a declared input.</summary>
    CheckNonUniform,
    /// <summary>References an imported exact-hash user script.</summary>
    Script,
}

/// <summary>Projection of the canonical condition operators; the canonical evaluator remains the owner.</summary>
public enum RuleRunStepComparison
{
    /// <summary>The fact is present.</summary>
    Present,
    /// <summary>The fact is absent.</summary>
    Absent,
    /// <summary>The fact is at least the operand.</summary>
    AtLeast,
    /// <summary>The fact is at most the operand.</summary>
    AtMost,
    /// <summary>The fact is below the operand.</summary>
    Below,
    /// <summary>The fact equals the typed operand.</summary>
    EqualTo,
}

/// <summary>One member of a conjunctive condition; absent operands are valid only for presence operators.</summary>
public sealed record RuleRunStepCondition(string FactId, RuleRunStepComparison Comparison, RuleValue? Operand);

/// <summary>
/// The single General Merge/Replace row projection. Handle retains the canonical declaration,
/// region references and kind-specific data; presentation must not lower this row into operations.
/// </summary>
public sealed record RuleRunStep(string Id, RuleRunHandle Handle, RuleRunStepKind Kind,
    string? SourceInput, FirmwareAddressedRange? InputRange, FirmwareAddressedRange? OutputRange,
    ImmutableArray<RuleRunStepCondition> Conditions, bool Enabled, string? Notes)
{
    /// <summary>Existing script declaration, when applicable; never source bytes or an executable path.</summary>
    public UserScriptSequenceStep? Script { get; init; }

    /// <summary>Output start in OutputRange.AddressSpaceId, absent for steps without a target.</summary>
    public long? OutputAddress => OutputRange?.Range.Start;
    /// <summary>Resolved target length, otherwise input length; absent for non-range steps.</summary>
    public long? Length => OutputRange?.Range.Length ?? InputRange?.Range.Length;
}
