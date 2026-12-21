using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Focused compilation seam required by host-backed General authoring defaults.</summary>
public interface IStandardMergeCompilationPort
{
    /// <summary>Compiles the exact Standard Merge composition for one optional DP length.</summary>
    bool TryCompileStandardMerge(
        string icId,
        long? dpInputLength,
        [NotNullWhen(true)] out CompiledComposition? composition,
        out IReadOnlyList<CompositionIssue> issues);
}

/// <summary>Read-only Standard declared-layout and source-envelope metadata lookup; never grants execution authority.</summary>
public interface IStandardMergeMetadataPlanQuery
{
    /// <summary>Returns null when the IC has neither a map-selection prerequisite nor a Standard source envelope.</summary>
    MetadataPlanResolutionResult? ResolveSourceEnvelopeMetadataPlan(string icId, long dpInputLength);
}

internal sealed partial class CanonicalCapabilityCompilerAdapter : IStandardMergeMetadataPlanQuery
{
    bool IStandardMergeCompilationPort.TryCompileStandardMerge(
        string icId,
        long? dpInputLength,
        [NotNullWhen(true)] out CompiledComposition? composition,
        out IReadOnlyList<CompositionIssue> issues)
    {
        return TryCompileStandardMerge(icId, dpInputLength, null, out composition, out _, out issues);
    }

    internal bool TryCompileStandardMerge(
        string icId,
        long? dpInputLength,
        IReadOnlyCollection<string>? selectedInputSlotIds,
        [NotNullWhen(true)] out CompiledComposition? composition,
        [NotNullWhen(true)] out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues, byte? outputFillByte = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return TryGetBuiltInV2StandardMergeCompilation(
                icId, dpInputLength, selectedInputSlotIds, out composition, out resolvedCapability, out issues, outputFillByte) &&
            composition is not null && resolvedCapability is not null;
    }

    internal bool TryCompileStandardMerge(
        string icId,
        ReadOnlyMemory<byte> capturedDp,
        IReadOnlyCollection<string> selectedInputSlotIds,
        [NotNullWhen(true)] out CompiledComposition? composition,
        [NotNullWhen(true)] out ResolvedCapability? resolvedCapability,
        out IReadOnlyList<CompositionIssue> issues, byte? outputFillByte = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentNullException.ThrowIfNull(selectedInputSlotIds);
        return TryGetBuiltInV2StandardMergeCompilation(
                icId, capturedDp, selectedInputSlotIds,
                out composition, out resolvedCapability, out issues, outputFillByte) &&
            composition is not null && resolvedCapability is not null;
    }
}
