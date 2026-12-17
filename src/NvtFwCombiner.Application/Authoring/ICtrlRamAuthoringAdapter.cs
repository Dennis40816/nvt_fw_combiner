using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Host adapter for profile-owned CtrlRAM compilation and display facts.</summary>
public interface ICtrlRamAuthoringAdapter
{
    /// <summary>Recognizes a base footer only through declared CtrlRAM routes and methods.</summary>
    (VendorFooterReadResult Payload, VendorFooterIntent? Intent) ReadBaseFooter(string icId, ReadOnlySpan<byte> bytes)
    {
        return (VendorFooterReader.Read(bytes, [], new Dictionary<byte, string>()), null);
    }

    CapabilityRouteResolutionResult ResolveAbReferenceRoute(string icId, string number);

    /// <summary>Checks captured AB Reference structure through the same trusted guards as execution.</summary>
    AbReferenceValidation ValidateAbReference(CompiledComposition layout, ReadOnlyMemory<byte> reference);

    CtrlRamInspectionDisplay GetDiscoveryDisplay(
        string icId,
        string number);

    CtrlRamInspectionDisplay GetDiscoveryDisplayFromAcceptedBase(
        string icId,
        string number,
        ReadOnlyMemory<byte> acceptedBaseBytes);

    CtrlRamAuthoringCompilation Resolve(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes = null);

    /// <summary>Compiles captured selections normally, permitting an inspection-only shape for unreadable replacements.</summary>
    CtrlRamAuthoringCompilation ResolveForInspection(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]> selectedInputBytes);

    bool IsAcceptedCapability(
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        CtrlRamAuthoringDraftState? firmwareVersionEdit,
        IReadOnlyDictionary<string, byte[]>? selectedInputBytes,
        ResolvedCapability capability,
        out IReadOnlyDictionary<string, string> expectedPaths,
        out IReadOnlyList<CompositionIssue> issues);
}

/// <summary>Trusted AB structural proof retained separately from native metadata issues.</summary>
public sealed class AbReferenceValidation
{
    public AbReferenceValidation(bool hasTrustedAbStructure, IEnumerable<CompositionIssue> issues)
    {
        HasTrustedAbStructure = hasTrustedAbStructure;
        Issues = Array.AsReadOnly([.. issues]);
    }

    public bool HasTrustedAbStructure { get; }

    public IReadOnlyList<CompositionIssue> Issues { get; }
}

public sealed class CtrlRamAuthoringCompilation
{
    public CtrlRamAuthoringCompilation(
        ResolvedCapability? capability,
        IReadOnlyDictionary<string, string> expectedPaths,
        IEnumerable<CompositionIssue> issues,
        IEnumerable<CompiledInputArtifactInspectionFinding>? findings = null)
    {
        ArgumentNullException.ThrowIfNull(expectedPaths);
        ArgumentNullException.ThrowIfNull(issues);
        Capability = capability;
        ExpectedPaths = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(expectedPaths, StringComparer.Ordinal));
        Issues = Array.AsReadOnly([.. issues]);
        Findings = Array.AsReadOnly<CompiledInputArtifactInspectionFinding>([.. findings ?? []]);
    }

    /// <summary>Source-specific diagnostics published by the same compilation attempt.</summary>
    public IReadOnlyList<CompiledInputArtifactInspectionFinding> Findings { get; }

    public ResolvedCapability? Capability { get; }

    public IReadOnlyDictionary<string, string> ExpectedPaths { get; }

    public IReadOnlyList<CompositionIssue> Issues { get; }
}
