using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static ReportHexDiffRangeViewModel ParseHexDiffRange(
        string reportJson, JsonValueSlice slice, ReportHexDiffRangeDescriptor descriptor,
        string outputSpaceId, long outputSize, ShellLanguage language)
    {
        using var document = JsonDocument.Parse(reportJson.AsMemory(slice.CharStart, slice.CharLength));
        JsonElement difference = document.RootElement;
        return new(descriptor, ParseOutputDifference(difference, language), outputSpaceId, language,
            ParseHexDiffReplay(difference, descriptor, outputSize));
    }

    private static ReportHexDiffRangeViewModel ProjectHexDiffRange(
        OutputDifferenceSummary difference, ReportHexDiffRangeDescriptor descriptor,
        string outputSpaceId, long outputSize, ShellLanguage language)
    {
        OutputDifferenceReplaySegment? replay = difference.Replay is { } candidate &&
            candidate.MatchesPersistableAlignedContext(outputSize, difference.Range) &&
            candidate.MatchesDifferenceEvidence(difference.Range, difference.ChangedByteCount,
                difference.BeforeSha256, difference.AfterSha256) ? candidate : null;
        return new(descriptor, ProjectOutputDifference(difference, language), outputSpaceId, language, replay);
    }

    private static OutputDifferenceReplaySegment? ParseHexDiffReplay(
        JsonElement difference, ReportHexDiffRangeDescriptor descriptor, long outputSize)
    {
        if (!difference.TryGetProperty("Replay", out JsonElement replay) ||
            replay.ValueKind != JsonValueKind.Object ||
            !TryGetHexDiffRange(replay, out long start, out long length, out long endExclusive))
        {
            return null;
        }

        try
        {
            var segment = new OutputDifferenceReplaySegment(new ByteRange(start, length),
                Convert.FromBase64String(GetString(replay, "BeforeBytes")),
                Convert.FromBase64String(GetString(replay, "AfterBytes")));
            var range = new ByteRange(descriptor.Start, descriptor.Length);
            return segment.Range.EndExclusive == endExclusive &&
                segment.BeforeSha256.Equals(GetString(replay, "BeforeSha256"), StringComparison.OrdinalIgnoreCase) &&
                segment.AfterSha256.Equals(GetString(replay, "AfterSha256"), StringComparison.OrdinalIgnoreCase) &&
                segment.MatchesPersistableAlignedContext(outputSize, range) &&
                segment.MatchesDifferenceEvidence(range, descriptor.ChangedByteCount,
                    GetString(difference, "BeforeSha256"), GetString(difference, "AfterSha256")) ? segment : null;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
