using System.Text.Json;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static ReportDifferenceDetailRead AttachReplay(ReportDifferenceDetailRead detail, JsonElement difference)
    {
        return detail with { Replay = ParseHexDiffReplay(difference) };
    }

    private static ReportHexDiffRangeViewModel CreateHexDiffRange(
        OutputDifferenceProjectionItem item, ReportDifferenceDetailRead difference,
        string outputSpaceId, long outputSize, ShellLanguage language, string sourceName)
    {
        ReportHexDiffRangeDescriptor descriptor = item.Range;
        OutputDifferenceReplaySegment? replay = null;
        if (difference.Replay is { } segment)
        {
            try
            {
                var range = new ByteRange(descriptor.Start, descriptor.Length);
                replay = segment.MatchesPersistableAlignedContext(outputSize, range) &&
                    segment.MatchesDifferenceEvidence(range, descriptor.ChangedByteCount,
                        difference.BeforeSha256, difference.AfterSha256) ? segment : null;
            }
            catch (Exception exception) when (exception is ArgumentException or OverflowException)
            {
                // A recorded range that is no range at all cannot own replay bytes.
            }
        }

        return new(descriptor, CreateOutputDifferenceLine(item, difference, language), outputSpaceId, language,
            sourceName, replay);
    }

    private static OutputDifferenceReplaySegment? ParseHexDiffReplay(JsonElement difference)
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
            return segment.Range.EndExclusive == endExclusive &&
                segment.BeforeSha256.Equals(GetString(replay, "BeforeSha256"), StringComparison.OrdinalIgnoreCase) &&
                segment.AfterSha256.Equals(GetString(replay, "AfterSha256"), StringComparison.OrdinalIgnoreCase)
                    ? segment
                    : null;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
