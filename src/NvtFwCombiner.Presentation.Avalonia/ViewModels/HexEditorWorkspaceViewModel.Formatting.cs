using System.Globalization;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    private string CreateReadyStatus()
    {
        return string.Format(CultureInfo.InvariantCulture, Text.HexEditorSourceReadyDetail, _state.WorkingLength, _state.UndoCount);
    }

    internal string DescribeIssue(RawBinaryEditorIssue issue, string? submittedValue = null, decimal? requestedByteCount = null)
    {
        return issue.Code switch
        {
            RawBinaryEditorIssueCode.NoDocument => Text.HexEditorSourceEmptyDetail,
            RawBinaryEditorIssueCode.InvalidAddress => Text.FormatInvariant(
                submittedValue is null ? nameof(Text.HexEditorInvalidAddressDetail) : "HexEditorInvalidAddressValueDetail",
                submittedValue ?? RangeStartAddress, RangeEndAddress, _state.WorkingLength),
            RawBinaryEditorIssueCode.AddressOutOfRange => Text.FormatInvariant(
                submittedValue is null ? "HexEditorAddressOutOfRangeDetail" : "HexEditorAddressOutOfRangeValueDetail",
                submittedValue ?? RangeStartAddress, RangeEndAddress, _state.WorkingLength),
            RawBinaryEditorIssueCode.InvalidHexByte => Text.FormatInvariant(nameof(Text.HexEditorInvalidByteDetail), submittedValue ?? RangeValue),
            RawBinaryEditorIssueCode.InvalidHexBytes => Text.FormatInvariant("HexEditorInvalidBytesDetail", submittedValue ?? RangeValue),
            RawBinaryEditorIssueCode.InvalidRange => Text.FormatInvariant(nameof(Text.HexEditorInvalidRangeDetail),
                RangeStartAddress, RangeEndAddress, _state.WorkingLength),
            RawBinaryEditorIssueCode.InputExceedsRange => Text.FormatInvariant(nameof(Text.HexEditorInputExceedsRangeDetail), RangeStartAddress, RangeEndAddress),
            RawBinaryEditorIssueCode.InvalidByteCount => DescribeInvalidByteCount(requestedByteCount ?? InsertByteCount),
            RawBinaryEditorIssueCode.NothingToUndo => Text.FormatInvariant(nameof(Text.HexEditorNothingToUndoDetail), _state.UndoCount),
            RawBinaryEditorIssueCode.NothingToRedo => Text.FormatInvariant(nameof(Text.HexEditorNothingToRedoDetail), _state.RedoCount),
            RawBinaryEditorIssueCode.InvalidAsciiText => Text.HexEditorInvalidAsciiSearchDetail,
            RawBinaryEditorIssueCode.AsciiTextNotFound => Text.FormatInvariant(nameof(Text.HexEditorAsciiSearchNotFoundDetail), AsciiSearchText, _state.WorkingLength),
            RawBinaryEditorIssueCode.SourcePathReadOnly or RawBinaryEditorIssueCode.OutputAlreadyExists
                => Text.HexEditorFileOperationFailedDetail,
            _ => Text.HexEditorFileOperationFailedDetail,
        };
    }

    // The per-insert limit is wrong advice once the document limit leaves less room than that.
    private string DescribeInvalidByteCount(decimal requested)
    {
        long room = RawBinaryEditorSession.MaximumDocumentLength - _state.WorkingLength;
        return room >= MaximumInsertByteCount || requested <= room
            ? Text.FormatInvariant(nameof(Text.HexEditorInvalidByteCountDetail), requested, MaximumInsertByteCount, _state.WorkingLength)
            : Text.FormatInvariant(room > 0 ? "HexEditorInsertExceedsRoomDetail" : "HexEditorDocumentFullDetail",
                requested, room, _state.WorkingLength);
    }

    internal string DescribeFileFailure(RawBinaryEditorFileResult result, string path, bool isSave)
    {
        string? key = null;
        if (result.Issue?.Code == RawBinaryEditorIssueCode.SourcePathReadOnly)
        {
            key = "HexEditorSourceReadOnlyDetail";
        }
        else if (result.Issue?.Code == RawBinaryEditorIssueCode.OutputAlreadyExists)
        {
            key = "HexEditorOutputExistsDetail";
        }
        // The legacy adapter has no typed reason for these outcomes. Match whole messages only;
        // all displayed values come from the caller or the Application limit, never diagnostic parsing.
        key ??= result.ErrorMessage switch
        {
            "Select a BIN file to open in Hex Editor." => "HexEditorNoBinSelectedDetail",
            "The selected BIN path has no usable parent folder." => "HexEditorNoParentFolderDetail",
            string message when message == FormattableString.Invariant(
                $"The selected BIN exceeds the {RawBinaryEditorSession.MaximumDocumentLength} byte Hex Editor limit.")
                => "HexEditorDocumentTooLargeDetail",
            "The selected BIN could not be opened." => "HexEditorOpenFailedDetail",
            "Open a BIN before exporting an edited copy." => "HexEditorNoExportDocumentDetail",
            "Choose a new BIN output path." => "HexEditorNoOutputDestinationDetail",
            "Choose a valid new BIN output path." => "HexEditorInvalidOutputDestinationDetail",
            "The output BIN was not written. Choose a new writable path that does not already exist." => "HexEditorSaveFailedDetail",
            _ => null,
        };
        return key is not null
            ? Text.FormatInvariant(key, path, SourcePath, RawBinaryEditorSession.MaximumDocumentLength)
            : Text.FormatInvariant("HexEditorFileOperationFailedContextDetail", path,
                Text.Get(isSave ? "HexEditorRetrySaveAction" : "HexEditorRetryOpenAction"));
    }
}
