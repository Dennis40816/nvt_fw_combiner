using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>The trailing footer of one selected input: a recognized method with its fields, or the refusal of a wrong value.</summary>
internal sealed record InputVendorFooter(
    FileStamp SourceStamp, VendorFooterIntent? Intent, VendorFooterParseResult? Fields, CompositionIssue? Issue)
{
    /// <summary>Splits a declared footer off one captured input; null when the whole input is payload.</summary>
    internal static InputVendorFooter? Read(
        ICanonicalDynamicCompilationAdapter declarations, string icId, string workflowId, ReadOnlySpan<byte> source)
    {
        (VendorFooterReadResult read, VendorFooterIntent? intent) = declarations.ReadVendorFooter(icId, workflowId, source);
        return intent is null && read.Issue is null
            ? null
            : new(FileStamp.FromBytes(source), intent, VendorFooterParser.Parse(source[^VendorFooterReader.Length..]), read.Issue);
    }
}
