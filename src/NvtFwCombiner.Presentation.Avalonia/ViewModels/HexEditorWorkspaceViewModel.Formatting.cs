using System.Globalization;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    private string CreateReadyStatus()
    {
        return string.Format(CultureInfo.InvariantCulture, Text.HexEditorSourceReadyDetail, _state.WorkingLength, _state.UndoCount);
    }

    private string DescribeIssue(RawBinaryEditorIssue issue)
    {
        return issue.Code switch
        {
            RawBinaryEditorIssueCode.NoDocument => Text.HexEditorSourceEmptyDetail,
            RawBinaryEditorIssueCode.InvalidAddress => Text.HexEditorInvalidAddressDetail,
            RawBinaryEditorIssueCode.AddressOutOfRange => Text.HexEditorInvalidAddressDetail,
            RawBinaryEditorIssueCode.InvalidHexByte => Text.HexEditorInvalidByteDetail,
            RawBinaryEditorIssueCode.InvalidHexBytes => Text.HexEditorInvalidByteDetail,
            RawBinaryEditorIssueCode.InvalidRange => Text.HexEditorInvalidRangeDetail,
            RawBinaryEditorIssueCode.InputExceedsRange => Text.HexEditorInputExceedsRangeDetail,
            RawBinaryEditorIssueCode.InvalidByteCount => Text.HexEditorInvalidByteCountDetail,
            RawBinaryEditorIssueCode.NothingToUndo => Text.HexEditorNothingToUndoDetail,
            RawBinaryEditorIssueCode.NothingToRedo => Text.HexEditorNothingToRedoDetail,
            RawBinaryEditorIssueCode.InvalidAsciiText => Text.HexEditorInvalidAsciiSearchDetail,
            RawBinaryEditorIssueCode.AsciiTextNotFound => Text.HexEditorAsciiSearchNotFoundDetail,
            RawBinaryEditorIssueCode.SourcePathReadOnly or RawBinaryEditorIssueCode.OutputAlreadyExists
                => Text.HexEditorFileOperationFailedDetail,
            _ => Text.HexEditorFileOperationFailedDetail,
        };
    }

    private static string FormatAddress(long address)
    {
        return FormattableString.Invariant($"0x{address:X6}");
    }
}
