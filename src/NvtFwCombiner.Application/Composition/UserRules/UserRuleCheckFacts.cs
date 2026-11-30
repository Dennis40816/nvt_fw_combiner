using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition.UserRules;

// Staged use-case facts, not another plan or executor. The future user-rule
// caller must resolve these from the canonical layout and observed run facts.
internal sealed record UserRuleResolvedLayout(
    string OutputAddressSpaceId,
    long Capacity,
    ImmutableArray<long> Sizes,
    ImmutableArray<UserRuleRegion> Regions,
    ImmutableArray<UserRuleIntegrity> Integrity);

internal sealed record UserRuleRegion(
    string Id, FirmwareAddressedRange Location, RegionAccessKind Access);

internal enum UserRuleIntegrityKind { Crc, Checksum, None, Unknown }

internal sealed record UserRuleIntegrity(
    string Id, UserRuleIntegrityKind Kind, ImmutableArray<FirmwareAddressedRange> Coverage);

internal sealed record UserRuleRegionReference(string AddressSpaceId, string RegionId);

// A missing length is an unreadable input, not a zero-byte input. Padding is
// an explicit fill byte, never an inferred permission to read beyond a file.
internal sealed record UserRuleRead(
    string InputId, FirmwareAddressedRange Location, long? InputLength, byte? Padding = null);

internal enum UserRuleScriptStatus { Succeeded, NonZeroExit, TimedOut, InterpreterNotFound, InputUnreadable }

internal sealed record UserRuleScriptOutcome(
    UserRuleScriptStatus Status,
    int? ExitCode,
    long? BeforeLength,
    long? AfterLength,
    ImmutableArray<FirmwareAddressedRange> ChangedRanges)
{
    internal ImmutableArray<FirmwareAddressedRange>? HostOutsideWrites { get; init; }
    internal ImmutableArray<string> ChangedInputSlots { get; init; } = [];
    internal ImmutableArray<UserRuleScriptWarning> Warnings { get; init; } = [];
}

internal sealed record UserRuleScriptWarning(string Message, FirmwareAddressedRange? Location = null, string? RegionId = null);

internal sealed record UserRuleStepFacts(string StepId)
{
    // Order is execution order, including pre and post steps. Writes are the
    // declared targets, also serving as a script's declared write allowance.
    internal ImmutableArray<FirmwareAddressedRange> Writes { get; init; } = [];
    internal ImmutableArray<UserRuleRead> Reads { get; init; } = [];
    internal ImmutableArray<UserRuleRegionReference> RegionReferences { get; init; } = [];
    internal ImmutableArray<string> RecalculatesIntegrityIds { get; init; } = [];
    internal UserRuleScriptOutcome? Script { get; init; }
    internal string? ScriptInputSlot { get; init; }
}

internal enum UserRuleDpVersionStatus { NotApplicable, Readable, Unreadable }

// RequestedOutputLength retains the planned write bound. FinalOutputLength only
// supplies the adopted image length for declared-size warnings.
internal sealed record UserRuleCheckRequest(
    UserRuleResolvedLayout Layout,
    ImmutableArray<UserRuleStepFacts> Steps,
    long? RequestedOutputLength = null,
    UserRuleDpVersionStatus DpVersion = UserRuleDpVersionStatus.NotApplicable,
    long? FinalOutputLength = null,
    bool CheckDeclaredOutputLength = true);
