using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies the canonical typed General mapping draft and range codec.</summary>
public sealed class GeneralMappingDraftStateTests
{
    /// <summary>Valid range text at an unaligned destination retains the target-specific explanation.</summary>
    [Fact]
    public void UnalignedMappingIdentifiesTheTargetRange()
    {
        AuthoringMappingState state = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "header", "source.bin", "0", "0x12", "4", alignment: 4);

        Assert.Null(state.Mapping);
        AuthoringMappingIssue issue = Assert.IsType<AuthoringMappingIssue>(state.Issue);
        Assert.Equal("authoring.general.mapping.invalid", issue.Code);
        Assert.Equal("Target start must satisfy the mapping alignment. (Parameter 'targetRange')", issue.Message);
    }

    /// <summary>File selection identity changes the draft without changing compilation inputs.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void FileReselectionPreservesCompilationInputs(bool differentPath, bool sameBytes)
    {
        GeneralMappingDraftRow initial = FileRow("mapping",
            new ByteRange(0, 4), new ByteRange(4, 4)).WithAcceptedFileStamp(FileStamp.FromBytes([1, 2, 3, 4]));
        GeneralMappingDraftRow selected = initial.RebindSelectedFile(differentPath ? "second.bin" : "dp.bin")
            .WithAcceptedFileStamp(FileStamp.FromBytes(sameBytes ? [1, 2, 3, 4] : [5, 6, 7, 8]));
        GeneralMappingDraftState before = new([initial]);
        GeneralMappingDraftState after = new([selected]);

        Assert.True(before.HasSameCompilationInputs(after));
        Assert.True(after.HasSameCompilationInputs(before));
        Assert.False(before.HasSameValue(after));
        Assert.False(before.HasSameCompilationInputs(new GeneralMappingDraftState(
            [FileRow("mapping", new ByteRange(0, 4), new ByteRange(5, 4))])));
        Assert.False(before.HasSameCompilationInputs(new GeneralMappingDraftState(
            [FileRow("mapping", new ByteRange(0, 4), new ByteRange(4, 4), OperationProvenance.SavedRule("rule", "1.0.0"))])));
    }

    /// <summary>Draft snapshots retain typed facts without caller-owned collection aliases.</summary>
    [Fact]
    public void DraftDefensivelyCopiesRowsAndPreservesCanonicalFacts()
    {
        List<GeneralMappingDraftRow> rows =
        [
            FileRow(
                "copy-dp",
                new ByteRange(0x10, 0x20),
                new ByteRange(0x100, 0x20)),
        ];

        var draft = new GeneralMappingDraftState(rows);
        rows.Clear();

        GeneralMappingDraftRow row = Assert.Single(draft.Rows);
        Assert.Equal(AuthoringDraftKind.GeneralMapping, draft.DraftKind);
        Assert.Equal("dp.bin", row.SourceReference);
        Assert.Null(row.AcceptedFileStamp);
        Assert.Equal(new ByteRange(0x10, 0x20), row.SourceRange);
        Assert.Equal(new ByteRange(0x100, 0x20), row.TargetRange);
        Assert.Equal(0x120, row.TargetRange.EndExclusive);
        ExplicitMapping copy = row.ToGeneralMergeMapping(0, "copy-dp-input");
        Assert.Equal(ExplicitMappingOperationKind.CopyRange, copy.OperationKind);
        Assert.Equal(OverlapPolicy.Reject, copy.OverlapPolicy);
        Assert.Equal("copy-dp-input", copy.SourceBindingId);
    }

    /// <summary>Stable row identities remain unique within one draft.</summary>
    [Fact]
    public void DraftRejectsDuplicateMappingIds()
    {
        GeneralMappingDraftRow row = FileRow(
            "duplicate",
            new ByteRange(0, 1),
            new ByteRange(0, 1));

        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralMappingDraftState([row, row]));
    }

    /// <summary>Source and target ranges must describe an equal-length operation.</summary>
    [Fact]
    public void MappingRowRejectsUnequalSourceAndTargetLengths()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralMappingDraftRow(
                "bad-length",
                "input.bin",
                new ByteRange(0, 2),
                new ByteRange(0, 3),
                alignment: 1,
                "Copy explicit mapping."));
    }

    /// <summary>Editable state reports non-range mapping invariants without throwing.</summary>
    [Fact]
    public void AuthoringStateCapturesMappingInvariantFailure()
    {
        AuthoringMappingState state = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "bad-alignment",
            "input.bin",
            "0",
            "0",
            "1",
            alignment: 0,
            "Copy explicit mapping.");

        Assert.False(state.IsValid);
        Assert.Null(state.Mapping);
        Assert.Equal(AuthoringMappingIssueCodes.MappingInvalid, state.Issue!.Code);
    }

    /// <summary>Hexadecimal and decimal authoring text produce one half-open range.</summary>
    [Theory]
    [InlineData("0x10", "0x20", 0x10, 0x20)]
    [InlineData("16", "32", 0x10, 0x20)]
    public void RangeCodecUsesStartAndLength(
        string start,
        string length,
        long expectedStart,
        long expectedLength)
    {
        bool parsed = AuthoringByteRangeCodec.TryParseStartAndLength(
            start,
            length,
            out ByteRange range,
            out AuthoringRangeTextIssue? issue);

        Assert.True(parsed, issue?.Message);
        Assert.Null(issue);
        Assert.Equal(expectedStart, range.Start);
        Assert.Equal(expectedLength, range.Length);
        Assert.Equal(expectedStart + expectedLength, range.EndExclusive);
        Assert.Equal("0x10", AuthoringByteRangeCodec.FormatHex(range.Start));
    }

    /// <summary>Invalid or overflowing authoring ranges fail closed with typed causes.</summary>
    [Theory]
    [InlineData("0", "0", AuthoringRangeTextIssueKind.LengthInvalid)]
    [InlineData("-1", "1", AuthoringRangeTextIssueKind.StartInvalid)]
    [InlineData("9223372036854775807", "1", AuthoringRangeTextIssueKind.RangeOverflow)]
    public void RangeCodecFailsClosed(
        string start,
        string length,
        AuthoringRangeTextIssueKind expectedKind)
    {
        bool parsed = AuthoringByteRangeCodec.TryParseStartAndLength(
            start,
            length,
            out _,
            out AuthoringRangeTextIssue? issue);

        Assert.False(parsed);
        Assert.Equal(expectedKind, Assert.IsType<AuthoringRangeTextIssue>(issue).Kind);
    }

    /// <summary>UI and CLI text resolve through one capacity/fill validation contract.</summary>
    [Theory]
    [InlineData("0x10", null, 0x10, 0xFF)]
    [InlineData("0x10", "0x00", 0x10, 0x00)]
    [InlineData("16", "90", 0x10, 0x5A)]
    [InlineData("0x10", "0xFF", 0x10, 0xFF)]
    public void InitializerInputResolvesCanonicalTypedValue(
        string capacity,
        string? fill,
        long expectedCapacity,
        int expectedFill)
    {
        bool resolved = new GeneralMergeInitializerInput(
            capacity,
            fill).TryResolve(
                out GeneralMergeOutputInitializer? initializer,
                out CompositionIssue? issue);

        Assert.True(resolved, issue?.Message);
        Assert.Null(issue);
        Assert.Equal(expectedCapacity, initializer!.Capacity);
        Assert.Equal(expectedFill, initializer.FillByte);
    }

    /// <summary>Out-of-domain fill text fails with the same stable adapter issue.</summary>
    [Theory]
    [InlineData("-1")]
    [InlineData("0x100")]
    [InlineData("invalid")]
    public void InitializerInputRejectsInvalidFill(string fill)
    {
        bool resolved = new GeneralMergeInitializerInput(
            "0x10",
            fill).TryResolve(
                out GeneralMergeOutputInitializer? initializer,
                out CompositionIssue? issue);

        Assert.False(resolved);
        Assert.Null(initializer);
        Assert.Equal(
            GeneralMergeInitializerIssueCodes.FillByteInvalid,
            issue!.Code);
    }

    /// <summary>Alignment and file presets are validated before a draft can be accepted.</summary>
    [Fact]
    public void MappingRowRejectsInvalidAlignmentAndPresets()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CreateRow("input.bin", alignment: 0));
        _ = Assert.Throws<ArgumentException>(() => CreateRow("input.bin", targetStart: 1, alignment: 2));
        _ = Assert.Throws<ArgumentException>(() => CreateRow(
            "input.bin", sourceStart: 1, fileRangePreset: GeneralMappingFileRangePreset.FromFileStart));
        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralMappingDraftState([null!]));
    }

    /// <summary>Use-full-file-length requires one exact inspected From File Start row.</summary>
    [Fact]
    public void MaterializeFullFileLengthFailsClosedAndUpdatesOnlyTheSelectedRow()
    {
        GeneralMappingDraftRow sourceSlice = CreateRow(
            "slice.bin", FileStamp.FromBytes([0x01]),
            sourceStart: 1,
            fileRangePreset: GeneralMappingFileRangePreset.SourceSlice,
            mappingId: "slice");
        GeneralMappingDraftRow uninspected = CreateRow(
            "pending.bin",
            fileRangePreset: GeneralMappingFileRangePreset.FromFileStart,
            mappingId: "pending");
        GeneralMappingDraftRow empty = CreateRow(
            "empty.bin", FileStamp.FromBytes([]),
            fileRangePreset: GeneralMappingFileRangePreset.FromFileStart,
            mappingId: "empty");
        GeneralMappingDraftRow accepted = CreateRow(
            "accepted.bin", FileStamp.FromBytes([1, 2, 3]),
            fileRangePreset: GeneralMappingFileRangePreset.FromFileStart,
            mappingId: "accepted");
        GeneralMappingDraftRow untouched = CreateRow(
            "other.bin",
            mappingId: "other");
        var draft = new GeneralMappingDraftState(
            [sourceSlice, uninspected, empty, accepted, untouched]);

        _ = Assert.Throws<ArgumentException>(() => draft.MaterializeFullFileLength("missing"));
        _ = Assert.Throws<InvalidOperationException>(() =>
            draft.MaterializeFullFileLength("slice"));
        _ = Assert.Throws<InvalidOperationException>(() =>
            draft.MaterializeFullFileLength("pending"));
        _ = Assert.Throws<InvalidOperationException>(() =>
            draft.MaterializeFullFileLength("empty"));

        GeneralMappingDraftState materialized =
            draft.MaterializeFullFileLength("accepted");

        Assert.Equal(3, materialized.Rows.Single(row =>
            row.MappingId == "accepted").SourceRange.Length);
        Assert.Same(
            untouched,
            materialized.Rows.Single(row => row.MappingId == "other"));
    }

    private static GeneralMappingDraftRow CreateRow(
        string source,
        FileStamp? stamp = null,
        int alignment = 1,
        long sourceStart = 0,
        long targetStart = 0,
        GeneralMappingFileRangePreset? fileRangePreset = null,
        string mappingId = "mapping")
    {
        return new GeneralMappingDraftRow(mappingId, source, new ByteRange(sourceStart, 1),
            new ByteRange(targetStart, 1), alignment, "Test mapping.",
            fileRangePreset: fileRangePreset, acceptedFileStamp: stamp);
    }

    private static GeneralMappingDraftRow FileRow(
        string mappingId,
        ByteRange sourceRange,
        ByteRange targetRange,
        OperationProvenance? provenance = null)
    {
        return new GeneralMappingDraftRow(mappingId, "dp.bin", sourceRange, targetRange,
            alignment: 1, "Copy explicit mapping.", provenance);
    }
}
