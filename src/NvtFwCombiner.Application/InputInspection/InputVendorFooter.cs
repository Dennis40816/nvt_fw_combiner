using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>The trailing footer of one selected input: a recognized method with its fields, or the refusal of a wrong value.
/// PayloadLength counts the bytes in front of the footer.</summary>
internal sealed record InputVendorFooter(
    FileStamp SourceStamp, int PayloadLength, VendorFooterIntent? Intent, VendorFooterParseResult? Fields, CompositionIssue? Issue)
{
    /// <summary>Splits a declared footer off one captured input; null when the whole input is payload.</summary>
    internal static InputVendorFooter? Read(
        ICanonicalDynamicCompilationAdapter declarations, string icId, string workflowId, ReadOnlySpan<byte> source)
    {
        (VendorFooterReadResult read, VendorFooterIntent? intent) = declarations.ReadVendorFooter(icId, workflowId, source);
        int payloadLength = source.Length - VendorFooterReader.Length;
        return intent is null && read.Issue is null
            ? null
            : new(FileStamp.FromBytes(source), payloadLength, intent, VendorFooterParser.Parse(source[payloadLength..]), read.Issue);
    }
}
