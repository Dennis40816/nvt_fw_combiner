using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Closed version facts decoded from one compiled input role.</summary>
public enum CompiledInputVersionKind
{
    /// <summary>DP bank A CMI version.</summary>
    DpA,

    /// <summary>DP bank B CMI version.</summary>
    DpB,

    /// <summary>TP bank A firmware version.</summary>
    TpA,

    /// <summary>TP bank B firmware version.</summary>
    TpB,

    /// <summary>TP firmware version from a CtrlRAM Reference Base FWConfig Backup.</summary>
    TpReferenceFirmwareConfig,
}

/// <summary>One typed version observation from the accepted immutable source snapshot.</summary>
public sealed record CompiledInputVersionObservation
{
    internal CompiledInputVersionObservation(
        CompiledInputVersionKind kind,
        byte? major,
        byte? minor,
        ushort? trackerId = null)
    {
        if (major.HasValue != minor.HasValue || (!major.HasValue && trackerId.HasValue))
        {
            throw new ArgumentException("Known version components must be supplied together.");
        }

        Kind = kind;
        Major = major;
        Minor = minor;
        TrackerId = trackerId;
    }

    /// <summary>Compiled semantic version role.</summary>
    public CompiledInputVersionKind Kind { get; }

    /// <summary>Major version byte, or null when unreadable.</summary>
    public byte? Major { get; }

    /// <summary>Minor version byte, or null when unreadable.</summary>
    public byte? Minor { get; }

    /// <summary>Optional project tracker id decoded with a DP CMI version.</summary>
    public ushort? TrackerId { get; }

    /// <summary>True only when both version components were decoded.</summary>
    public bool IsKnown => Major.HasValue;
}

/// <summary>One stable non-blocking diagnostic owned by compiled input inspection.</summary>
public sealed record CompiledInputArtifactInspectionAdvisory(
    string IssueCode,
    CompiledInputArtifactInspectionNextAction NextAction);

/// <summary>Immutable typed observations and advisories from one canonical input inspection.</summary>
public sealed class CompiledInputArtifactObservationResult
{
    internal CompiledInputArtifactObservationResult(
        IEnumerable<CompiledInputVersionObservation> versions,
        IEnumerable<CompiledInputArtifactInspectionAdvisory> advisories,
        IEnumerable<CompiledReferenceBankObservation>? referenceBanks = null, FirmwareConfigMetadata? backup = null)
    {
        Backup = backup;
        Versions = Array.AsReadOnly([.. versions]);
        Advisories = Array.AsReadOnly([.. advisories]);
        ReferenceBanks = Array.AsReadOnly([.. referenceBanks ?? []]);
    }

    /// <summary>Backup located by this same Reference observation, in source coordinates.</summary>
    public FirmwareConfigMetadata? Backup { get; }

    /// <summary>No role-specific observations or advisories.</summary>
    public static CompiledInputArtifactObservationResult Empty { get; } = new([], []);

    /// <summary>Typed version facts, if declared by the compiled input role.</summary>
    public IReadOnlyList<CompiledInputVersionObservation> Versions { get; }

    /// <summary>Inspected selected banks of an explicit AB Reference.</summary>
    public IReadOnlyList<CompiledReferenceBankObservation> ReferenceBanks { get; }

    /// <summary>Stable accepted-input advisories ordered by issue code.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionAdvisory> Advisories { get; }

}

/// <summary>Application-owned observation policy selected only by compiled role and naming contracts.</summary>
internal static class CompiledInputArtifactObservationService
{
    private const string DpRole = "dp-ab";
    private const string ReferenceBaseRole = "reference-base";
    private const string TpARole = "tp-a";
    private const string TpBRole = "tp-b";
    private static readonly IReadOnlyList<(CompiledInputVersionKind Kind, string RegionId)> s_dpVersionCarriers =
        Array.AsReadOnly<(CompiledInputVersionKind Kind, string RegionId)>(
        [
            (CompiledInputVersionKind.DpA, "a-cmi-dp-version"),
            (CompiledInputVersionKind.DpB, "b-cmi-dp-version"),
        ]);

    /// <summary>Returns exact declared extractor carriers, without asserting readable version values.</summary>
    internal static IReadOnlyList<(CompiledInputVersionKind Kind, FirmwareRegion? Region)> GetDeclaredDpVersionCarriers(
        CompiledComposition composition)
    {
        CompiledComposition layout = composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } bank }
            ? bank.LayoutComposition : composition;
        return !layout.V2Details.OutputNamingRequirement.IsAbFlashCode ||
            layout.V2Details.Provenance.Context is not IPhysicalCompilationContext
            ? []
            : Array.AsReadOnly(s_dpVersionCarriers.Select(carrier =>
                (carrier.Kind, Region: FindDpVersionCarrier(layout, carrier.RegionId))).ToArray());
    }

    internal static CompiledInputArtifactObservationResult Observe(
        CompiledComposition composition,
        string addressSpaceId,
        ReadOnlyMemory<byte>? sourceBytes,
        CompiledInputArtifactInspectionResult? inspection)
    {
        CompiledInputSpaceBinding binding = composition.V2Details.InputContract.SpaceBindings.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.AddressSpaceId, addressSpaceId));
        CompiledInputSlotRequirement slot = composition.V2Details.InputContract.Slots.Single(candidate =>
            StringComparer.Ordinal.Equals(candidate.SlotId, binding.SlotId));
        ReadOnlyMemory<byte> acceptedSnapshot = GetAcceptedSnapshot(sourceBytes, inspection);
        if (slot.Role == ReferenceBaseRole && composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null })
        {
            return inspection is { BlocksBuild: false }
                ? new CompiledInputArtifactObservationResult([], [], inspection.ReferenceBanks)
                : CompiledInputArtifactObservationResult.Empty;
        }
        // NVT-END-FLAG-1113-01: a Base or TP input is read at the end flag its layout declares, if any.
        FirmwareNvtEndFlagResolution endFlag = DeclaredNvtEndFlag(composition);
        if (slot.Role == ReferenceBaseRole)
        {
            CompiledInputVersionObservation version = DecodeTp(CompiledInputVersionKind.TpReferenceFirmwareConfig,
                acceptedSnapshot, endFlag, out FirmwareConfigMetadata? backup);
            return new([version], [], backup: backup);
        }

        CompiledOutputNamingRequirement naming = composition.V2Details.OutputNamingRequirement;
        if (!naming.IsAbFlashCode)
        {
            return CompiledInputArtifactObservationResult.Empty;
        }

        CompiledInputVersionObservation[] versions = slot.Role switch
        {
            DpRole => [.. s_dpVersionCarriers.Select(carrier =>
                DecodeDpRegion(composition, carrier.Kind, carrier.RegionId, acceptedSnapshot))],
            "ldc" => [],
            TpARole => [ProjectTp(CompiledInputVersionKind.TpA, inspection?.Tp?.Metadata)],
            TpBRole => [ProjectTp(CompiledInputVersionKind.TpB, inspection?.Tp?.Metadata)],
            _ => throw new InvalidOperationException(
                $"AB Code naming declares unsupported compiled input role '{slot.Role}'."),
        };
        CompiledInputArtifactInspectionAdvisory[] advisories =
            inspection is { BlocksBuild: false } && versions.Any(static version => !version.IsKnown)
                ? [new(
                    InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown,
                    CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion)]
                : [];
        return new CompiledInputArtifactObservationResult(versions, advisories);
    }

    private static FirmwareRegion? FindDpVersionCarrier(CompiledComposition composition, string regionId)
    {
        FirmwareRegion? region = composition.V2Details.Provenance.PhysicalContext.Geometry.Regions
            .SingleOrDefault(candidate => StringComparer.Ordinal.Equals(candidate.RegionId, regionId));
        return region is { Range.Length: 3 } ? region : null;
    }

    internal static CompiledInputVersionObservation DecodeDpRegion(
        CompiledComposition composition,
        CompiledInputVersionKind kind,
        string regionId,
        ReadOnlyMemory<byte> snapshot)
    {
        FirmwareRegion? region = FindDpVersionCarrier(composition, regionId);
        if (region is null || region.Range.Start < 0 ||
            region.Range.EndExclusive > snapshot.Length || region.Range.Start > int.MaxValue)
        {
            return Unknown(kind);
        }

        ReadOnlySpan<byte> registers = snapshot.Span.Slice(checked((int)region.Range.Start), 3);
        byte register16 = registers[0];
        byte register18 = registers[2];
        ushort trackerId = (ushort)(register16 | ((register18 & 0x0F) << 8));
        return new CompiledInputVersionObservation(
            kind,
            registers[1],
            (byte)(register18 >> 4),
            trackerId == 0 ? null : trackerId);
    }

    /// <summary>The NVT end-flag declaration of a map-bound composition; unresolved without a map.</summary>
    internal static FirmwareNvtEndFlagResolution DeclaredNvtEndFlag(CompiledComposition composition)
    {
        return composition.V2Details.Provenance.Context is IPhysicalCompilationContext mapBound
            ? mapBound.NvtEndFlagResolution
            : FirmwareNvtEndFlagResolution.Unresolved;
    }

    internal static CompiledInputVersionObservation DecodeTp(
        CompiledInputVersionKind kind,
        ReadOnlyMemory<byte> snapshot,
        FirmwareNvtEndFlagResolution declaredEndFlag)
    {
        return DecodeTp(kind, snapshot, declaredEndFlag, out _);
    }

    private static CompiledInputVersionObservation DecodeTp(CompiledInputVersionKind kind,
        ReadOnlyMemory<byte> snapshot, FirmwareNvtEndFlagResolution declaredEndFlag, out FirmwareConfigMetadata? backup)
    {
        backup = FirmwareConfigMetadataReader.TryReadBackup(snapshot.Span, declaredEndFlag,
            out FirmwareConfigMetadata metadata, out _) ? metadata : null;
        return ProjectTp(kind, backup);
    }

    private static CompiledInputVersionObservation ProjectTp(
        CompiledInputVersionKind kind, FirmwareConfigMetadata? backup)
    {
        return backup is { IsFirmwareVersionBarValid: true } metadata
            ? new CompiledInputVersionObservation(
                    kind,
                    metadata.FirmwareVersion,
                    metadata.FirmwareSubVersion)
                : Unknown(kind);
    }

    private static ReadOnlyMemory<byte> GetAcceptedSnapshot(
        ReadOnlyMemory<byte>? sourceBytes,
        CompiledInputArtifactInspectionResult? inspection)
    {
        return sourceBytes is { } source &&
            inspection?.AcceptedSnapshotRange is { Start: 0 } accepted &&
            accepted.EndExclusive <= source.Length &&
            accepted.Length <= int.MaxValue
                ? source[..checked((int)accepted.Length)]
                : ReadOnlyMemory<byte>.Empty;
    }

    private static CompiledInputVersionObservation Unknown(CompiledInputVersionKind kind)
    {
        return new CompiledInputVersionObservation(kind, null, null);
    }
}
