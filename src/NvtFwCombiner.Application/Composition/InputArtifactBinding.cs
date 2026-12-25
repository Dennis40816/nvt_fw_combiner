using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Application binding from an address space to a report-safe id and infrastructure artifact locator.</summary>
public sealed class InputArtifactBinding
{
    /// <summary>Creates an immutable input artifact binding.</summary>
    public InputArtifactBinding(
        string addressSpaceId,
        string bindingId,
        string artifactId,
        string? originalFileName = null,
        CompiledInputArtifactClass? artifactClass = null,
        FileStamp? acceptedContentStamp = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);
        EnsureReportSafeId(bindingId);
        if (originalFileName is not null)
        {
            EnsureOriginalFileName(originalFileName);
        }

        if (artifactClass is { } value && !Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(nameof(artifactClass), value, "Unknown input artifact class.");
        }

        AddressSpaceId = addressSpaceId;
        BindingId = bindingId;
        SelectionId = bindingId;
        ArtifactId = artifactId;
        OriginalFileName = originalFileName;
        ArtifactClass = artifactClass;
        AcceptedContentStamp = acceptedContentStamp;
    }

    /// <summary>Address space populated by this binding.</summary>
    public string AddressSpaceId { get; }

    /// <summary>Report-safe input id that never contains a host path.</summary>
    public string BindingId { get; }

    /// <summary>Infrastructure-specific artifact locator used only by artifact reader adapters.</summary>
    public string ArtifactId { get; }

    /// <summary>Original plain file name retained for profile acceptance and traceability; null before authoring projection.</summary>
    public string? OriginalFileName { get; }

    /// <summary>Caller-declared typed slot assertion matched to a compiled input slot; null before authoring projection.</summary>
    public CompiledInputArtifactClass? ArtifactClass { get; }

    /// <summary>
    /// Accepted immutable content identity verified immediately after the run
    /// opens this artifact and before any bytes are consumed.
    /// </summary>
    public FileStamp? AcceptedContentStamp { get; }

    internal string? CompiledSlotId { get; init; }

    /// <summary>The original picker or mapping identity, independent of the execution address space.</summary>
    internal string SelectionId { get; init; }

    internal AuthoringInputSlotStatus? Status { get; init; }

    // CtrlRAM exposes each selected instance. Customized Merge exposes the shared compiled source slot.
    internal string BundleSlotId => Status?.SlotId ?? CompiledSlotId!;

    internal FileStamp? PayloadStamp => Status?.Inspection?.PayloadStamp;

    /// <summary>The session owns this immutable buffer. An uncaptured binding uses the artifact reader.</summary>
    internal byte[]? AcceptedBytes
    {
        get;
        init
        {
            field = value;
            CapturedStamp = value is null ? null : FileStamp.FromBytes(value);
        }
    }

    internal FileStamp? CapturedStamp { get; private init; }

    internal CompiledInputArtifactInspectionResult? AcceptedInspection { get; init; }

    internal CompiledComposition? InspectedComposition { get; init; }

    internal CompiledInputArtifactInspectionResult? InspectionFor(CompiledComposition composition)
    {
        return ReferenceEquals(InspectedComposition, composition) ? AcceptedInspection : null;
    }

    private static void EnsureReportSafeId(string value)
    {
        if (FileNameRules.HasPathSyntax(value))
        {
            throw new ArgumentException("Binding id must be report-safe and must not contain path syntax.", nameof(value));
        }
    }

    private static void EnsureOriginalFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || FileNameRules.HasPathOrControlSyntax(value))
        {
            throw new ArgumentException(
                "Original file name must be a plain filename without path or control syntax.",
                nameof(value));
        }
    }
}
