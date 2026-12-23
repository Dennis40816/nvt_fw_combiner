// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>One file a run delivers. Naming fixes its role, binding and name; its bytes follow once they exist.</summary>
/// <param name="Role">Writer receipt role.</param>
/// <param name="BindingId">Compiled declaration binding; null for the primary output.</param>
/// <param name="FileName">Prepared plain filename.</param>
/// <param name="SourceRange">Range of the accepted primary payload this file is cut from; null when it is not a cut.</param>
/// <param name="Bytes">Exact delivered bytes, or null before they are produced.</param>
/// <param name="FillRange">Compiled part of <paramref name="SourceRange"/> that Build fills instead of copying.</param>
public sealed record PreparedOutput(
    string Role,
    string? BindingId,
    string FileName,
    ByteRange? SourceRange = null,
    ReadOnlyMemory<byte>? Bytes = null,
    ByteRange? FillRange = null)
{
    /// <summary>Whether a name collision refuses the run; other files beside the primary take a numbered name in a bundle.</summary>
    public bool HasFixedName => StringComparer.Ordinal.Equals(Role, CompositionOutputBundleCommitArtifact.IntermediateRole);

    /// <summary>Names the mandatory TP-firmware file of a Normal AB run; it never carries a vendor footer.</summary>
    internal static PreparedOutput TpFirmware(string fileName, ReadOnlyMemory<byte>? bytes = null)
    {
        return new(CompositionOutputBundleCommitArtifact.IntermediateRole, "ab-dummy-dp", fileName, Bytes: bytes);
    }

    internal ReadOnlyMemory<byte> RequireBytes()
    {
        return Bytes ?? throw new InvalidOperationException($"Output '{FileName}' has no prepared bytes.");
    }
}

/// <summary>Every file one run delivers, in receipt order.</summary>
/// <param name="Primary">The composed image, published last.</param>
/// <param name="Required">Files that succeed or fail together with the primary.</param>
/// <param name="Optional">Files whose failure is reported without withdrawing the primary.</param>
internal sealed record CompositionOutputSet(
    PreparedOutput Primary,
    IReadOnlyList<PreparedOutput> Required,
    IReadOnlyList<PreparedOutput> Optional)
{
    /// <summary>Orders the required files: the delivery selected for the bundle, then the intermediates.</summary>
    internal static IReadOnlyList<PreparedOutput> OrderRequired(
        CompositionAdditionalDeliveryPlan? bundled, IReadOnlyList<PreparedOutput> intermediates)
    {
        return bundled is null ? intermediates : [FromDelivery(bundled, bundled.FileName), .. intermediates];
    }

    /// <summary>Names one additional delivery that is cut from the accepted primary payload.</summary>
    internal static PreparedOutput FromDelivery(CompositionAdditionalDeliveryPlan delivery, string fileName)
    {
        return new(CompositionOutputBundleCommitArtifact.AdditionalDeliveryRole, delivery.DeliveryKind, fileName,
            delivery.SourceRange, FillRange: delivery.FillRange);
    }
}
