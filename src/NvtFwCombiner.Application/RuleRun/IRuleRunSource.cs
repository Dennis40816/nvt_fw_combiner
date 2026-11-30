// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.RuleRun;

/// <summary>Adapter-owned identity. Application retains it without inspecting its implementation.</summary>
public abstract record RuleRunHandle
{
    /// <summary>Creates an opaque adapter identity.</summary>
    protected RuleRunHandle() { }
}

/// <summary>Exactly one value or error code; Application refuses inconsistent results and owns terminal outcomes.</summary>
public sealed record RuleRunSourceResult<T>(T? Value, string? Code = null, string? Subject = null, bool IsFailure = false)
    where T : class;

/// <summary>Resolved declaration identity and diagnostics, without profile objects.</summary>
public sealed record RuleRunDeclaration(string Id, RuleRunHandle Handle, bool IsSaved,
    string? SourcePath, ImmutableArray<CompositionIssue> Notices);

/// <summary>One complete immutable file snapshot, with its accepted content digest.</summary>
public sealed record RuleRunSnapshot(string Path, ImmutableArray<byte> Bytes, string Sha256);

/// <summary>Declared slot binding for comparison with the accepted host request.</summary>
public sealed record RuleRunSlot(string BindingId, string SlotId, long Length);

/// <summary>Plain naming declaration; Application owns rendering and override decisions.</summary>
public sealed record RuleRunNaming(string Id, string Template, bool Locked, ImmutableArray<RuleRunNamingToken> Tokens);

/// <summary>Declared token source and formatter, including its explicit unreadable-field fallback.</summary>
public sealed record RuleRunNamingToken(string Id, string? Fact, string? Formatter, bool HasFieldSources, string? MissingText);

/// <summary>Captured existing public host contracts, never inferred from a compiler observation.</summary>
public sealed record RuleRunHostAdmission(CompositionRunRequest Request, IExternalProcessor? Processor,
    ImmutableArray<RuleRunConfirmation> Confirmations, string BindingId, string LayoutId);

/// <summary>IC declaration facts and the opaque prepared lowering identity.</summary>
public sealed record RuleRunPreparation(RuleRunHandle Handle, string IcId, string ExperienceId,
    string BindingId, string LayoutId, long? IcCount, RuleRunNaming Naming,
    ImmutableArray<RuleRunSlot> Slots, string? UnknownIntegrityId, bool HasIntegritySteps,
    RuleRunHostAdmission? HostAdmission)
{
    /// <summary>User-only declarations; built-in preparation must leave this absent.</summary>
    public RuleRunScripts? Scripts { get; init; }
}

/// <summary>Immutable script declarations projected by the saved-rule adapter.</summary>
public sealed record RuleRunScripts(ImmutableArray<UserScriptSequenceStep> Pre,
    ImmutableArray<UserScriptSequenceStep> Post, ImmutableArray<UserScriptSequenceStep> Global,
    ImmutableHashSet<UserScriptIdentity> SkippedGlobals);

/// <summary>The single adapter projection of canonical plan/metadata facts into the staged protocol.</summary>
public interface IRuleRunScriptSource
{
    /// <summary>Supplies a per-run uniqueness nonce; adapters may inject a deterministic source for tests.</summary>
    Guid CreateRunNonce();

    /// <summary>Builds a request from declarations and existing readers, without executing or publishing.</summary>
    UserScriptRequest CreateScriptRequest(RuleRunHandle handle, CompositionPlan plan,
        UserScriptSequenceInvocation invocation, ImmutableDictionary<string, RuleRunSnapshot> inputs, string runId);

    /// <summary>Projects pure final-byte observations; empty bytes also expose unsupported declarations before execution.</summary>
    ImmutableArray<RuleRunIntegrityObservation> ReadFinalIntegrity(RuleRunHandle handle, ReadOnlyMemory<byte> finalBytes);
}

/// <summary>Stored and calculated bytes, or an explicit inability to evaluate a declared final check.</summary>
public sealed record RuleRunIntegrityObservation(string Id, RuleRunIntegrityObservationKind Kind, string? FailureCode,
    ImmutableArray<byte> Stored, ImmutableArray<byte> Calculated);

/// <summary>Calculator capability and final-byte readability are distinct facts.</summary>
public enum RuleRunIntegrityObservationKind
{
    /// <summary>The complete stored and calculated values are available.</summary>
    Calculated,
    /// <summary>The declared check is supported, but the final image cannot supply its ranges.</summary>
    Unreadable,
    /// <summary>Coverage, address-space or calculator semantics are unsupported.</summary>
    Unsupported,
}

/// <summary>Lowered Domain plan and explicit checks; neither constitutes execution admission.</summary>
public sealed record RuleRunLoweredPlan(CompositionPlan Plan, ImmutableArray<CompiledValidationRequirement> Validations);

/// <summary>Canonical region projection for saved checks; ranges name their address space and are half-open.</summary>
public sealed record RuleRunRegion(string Id, FirmwareAddressedRange Location, RegionAccessKind Access);

/// <summary>Uninterpreted integrity kind and canonical coverage for the Application classifier.</summary>
public sealed record RuleRunIntegrity(string Id, string? Kind, ImmutableArray<FirmwareAddressedRange> Coverage);

/// <summary>Saved-only canonical layout facts; classification belongs to Application.</summary>
public sealed record RuleRunSavedFacts(ImmutableArray<long> Sizes, ImmutableArray<RuleRunRegion> Regions,
    ImmutableArray<RuleRunIntegrity> Integrity, bool RequiresDpVersion)
{
    /// <summary>Final-byte observations are supplied only after the script sequence completes.</summary>
    public ImmutableArray<RuleRunIntegrityObservation> FinalIntegrity { get; init; } = [];
}

/// <summary>Profiles and snapshot adapter port. It never executes, checks, names, reports or publishes a run.</summary>
public interface IRuleRunSource
{
    /// <summary>Resolves a rule and projects its immutable identity.</summary>
    ValueTask<RuleRunSourceResult<RuleRunDeclaration>> ResolveAsync(RuleRunRequest request, CancellationToken token);

    /// <summary>Captures whole input files using declared slots.</summary>
    ValueTask<RuleRunSourceResult<ImmutableDictionary<string, RuleRunSnapshot>>> BindAsync(
        RuleRunRequest request, RuleRunDeclaration rule, CancellationToken token);

    /// <summary>Binds options and projects declarations plus any separately captured host admission.</summary>
    ValueTask<RuleRunSourceResult<RuleRunPreparation>> PrepareAsync(RuleRunRequest request, RuleRunDeclaration rule,
        ImmutableDictionary<string, RuleRunSnapshot> inputs, CancellationToken token);

    /// <summary>Lowers the adapter-created identity through the sole IC compiler.</summary>
    ValueTask<RuleRunSourceResult<RuleRunLoweredPlan>> CompileAsync(RuleRunHandle handle, CancellationToken token);

    /// <summary>Projects layout facts only when Application explicitly requests saved-rule checks.</summary>
    ValueTask<RuleRunSourceResult<RuleRunSavedFacts>> ReadSavedFactsAsync(RuleRunHandle handle, CancellationToken token);
}
