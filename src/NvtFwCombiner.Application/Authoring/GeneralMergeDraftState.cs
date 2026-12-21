using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Stable Customized Merge initializer validation codes shared by adapters.</summary>
public static class GeneralMergeInitializerIssueCodes
{
    /// <summary>Capacity text is missing, invalid, or non-positive.</summary>
    public const string CapacityInvalid = "ui.customized-merge.capacity-invalid";

    /// <summary>Capacity exceeds the supported in-memory output domain.</summary>
    public const string CapacityUnsupported =
        "ui.customized-merge.capacity-unsupported";

    /// <summary>Fill text does not identify exactly one byte.</summary>
    public const string FillByteInvalid =
        "ui.customized-merge.fill-byte-invalid";
}

/// <summary>
/// UI/CLI-facing text boundary for the canonical Customized Merge initializer.
/// Omitted fill text resolves to <c>0xFF</c>.
/// </summary>
public sealed record GeneralMergeInitializerInput(
    string? CapacityText,
    string? FillByteText = null)
{
    /// <summary>Resolves editable invariant text into one typed initializer.</summary>
    // Feature: NfcMergeFill
    public bool TryResolve(
        out GeneralMergeOutputInitializer? initializer,
        out CompositionIssue? issue)
    {
        if (!AuthoringByteRangeCodec.TryParseNonNegativeLong(
                CapacityText,
                out long capacity) ||
            capacity <= 0)
        {
            initializer = null;
            issue = new CompositionIssue(
                GeneralMergeInitializerIssueCodes.CapacityInvalid,
                "Customized Merge output length must be a positive byte count.",
                "output-length");
            return false;
        }

        if (capacity > GeneralMergeOutputInitializer.MaximumCapacity)
        {
            initializer = null;
            issue = new CompositionIssue(
                GeneralMergeInitializerIssueCodes.CapacityUnsupported,
                "Customized Merge output length exceeds the supported in-memory composition size.",
                "output-length");
            return false;
        }

        if (!TryResolveFillByte(FillByteText, out byte fillByte, out issue))
        {
            initializer = null;
            issue = new CompositionIssue(
                issue!.Code,
                $"Customized {issue.Message}",
                issue.OperationId,
                issue.Severity);
            return false;
        }

        initializer = new GeneralMergeOutputInitializer(capacity, fillByte);
        return true;
    }

    /// <summary>Resolves the shared optional merge fill text into one byte.</summary>
    public static bool TryResolveFillByte(string? text, out byte fillByte, out CompositionIssue? issue)
    {
        fillByte = GeneralMergeOutputInitializer.DefaultFillByte;
        bool hasFillByte = !string.IsNullOrWhiteSpace(text);
        long parsedFillByte = 0;
        if (hasFillByte &&
            (!AuthoringByteRangeCodec.TryParseNonNegativeLong(
                    text,
                    out parsedFillByte) ||
             parsedFillByte > byte.MaxValue))
        {
            issue = new CompositionIssue(
                GeneralMergeInitializerIssueCodes.FillByteInvalid,
                "Merge fill byte must be a hexadecimal or decimal value from 0x00 through 0xFF.",
                "fill-byte");
            return false;
        }

        if (hasFillByte)
        {
            fillByte = checked((byte)parsedFillByte);
        }

        issue = null;
        return true;
    }
}

/// <summary>
/// Complete immutable Customized Merge authoring draft.
/// </summary>
public sealed record GeneralMergeDraftState : AuthoringDraftState
{
    /// <summary>Creates one exact initializer plus ordered mapping draft.</summary>
    public GeneralMergeDraftState(
        GeneralMergeOutputInitializer outputInitializer,
        GeneralMappingDraftState mappings)
        : base(AuthoringDraftKind.GeneralMerge)
    {
        ArgumentNullException.ThrowIfNull(outputInitializer);
        ArgumentNullException.ThrowIfNull(mappings);
        OutputInitializer = outputInitializer;
        Mappings = mappings;
    }

    /// <summary>Exact blank output initialization for this authoring revision.</summary>
    public GeneralMergeOutputInitializer OutputInitializer { get; }

    /// <summary>Shared typed mapping rows compiled after initialization.</summary>
    public GeneralMappingDraftState Mappings { get; }

    internal override AuthoringDraftState CreateImmutableSnapshot()
    {
        return this;
    }

    internal override bool HasSameValue(AuthoringDraftState other)
    {
        return other is GeneralMergeDraftState merge &&
            Equals(OutputInitializer, merge.OutputInitializer) &&
            Mappings.HasSameValue(merge.Mappings);
    }
}
