using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class StandardMergeTestSupport
{
    // Item 45: reconstruct historical Replace inputs without changing their independent expected outputs.
    internal static byte[] PreviousBlankFill(string icId, ReadOnlySpan<byte> current)
    {
        ByteRange[] ranges = icId switch
        {
            "NT51950" or "NT51951" => [],
            "NT51925" => [new(0x30000, 0xE000)],
            "NT51923" or "NT51926" => [new(0x3C000, 0x2000)],
            "NT51917" or "NT51927" => [new(0x35000, 0x7000)],
            "NT51928" when current.Length == 0x80000 => [new(0x35000, 0x7000), new(0x62000, 0x1E000)],
            "NT51928" => [new(0x35000, 0x7000)],
            "NT51919" or "NT51929" or "NT51932" => [new(0x6000, 0x1000)],
            _ => throw new ArgumentException("No item 45 golden difference is declared for this IC.", nameof(icId)),
        };
        byte[] previous = current.ToArray();
        foreach (ByteRange range in ranges)
        {
            Span<byte> blank = previous.AsSpan(checked((int)range.Start), checked((int)range.Length));
            Assert.True(blank.IndexOfAnyExcept((byte)0xFF) < 0, "Declared Standard Merge gap must contain only FF bytes.");
            blank.Clear();
        }
        return previous;
    }

    internal static void StampValidSingleIcFirmwareConfig(byte[] tp)
    {
        const int backupStart = 0x1000;
        const int markerStart = backupStart + 0xFFC;
        const byte version = 0x81;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = version;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~version);
        tp[backupStart + FirmwareConfigLayout.ChipNumberOffset] = 1;
        tp[markerStart] = 0x00;
        tp[markerStart + 1] = (byte)'N';
        tp[markerStart + 2] = (byte)'V';
        tp[markerStart + 3] = (byte)'T';
    }

    internal static async ValueTask<CompositionRunResult> RunAsync(
        CompositionHostServices host,
        string icId,
        IReadOnlyDictionary<string, string> slotPaths,
        bool build,
        CancellationToken cancellationToken,
        string? outputPath = null,
        CompositionRunProgressFeed? progress = null)
    {
        List<CompiledAuthoringSelectedInput> inputs = [];
        foreach ((string slotId, string path) in slotPaths)
        {
            try
            {
                inputs.Add(new CompiledAuthoringSelectedInput(
                    slotId,
                    path,
                    File.ReadAllBytes(path)));
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                string message = StringComparer.Ordinal.Equals(
                        slotId,
                        CompositionAddressSpaceIds.DpInput) &&
                    !File.Exists(path)
                        ? $"Selected DP BIN path does not exist for {icId} Standard Merge."
                        : exception.Message;
                throw new InvalidOperationException(
                    $"{CompositionPlanningIssueCodes.InputArtifactReadFailed}: {message}",
                    exception);
            }
        }

        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared =
            host.StandardMergeAuthoring.PrepareSession(
                session,
                icId,
                inputs);
        return prepared.Succeeded
            ? Assert.IsType<CompositionRunResult>(await host.CompositionExecution
                .ExecuteAsync(
                    new AcceptedCompositionExecutionRequest(
                        prepared.Snapshot!,
                        CompositionExecutionTestSupport.Destination(build, outputPath, prepared.Snapshot!)),
                    progress ?? new CompositionRunProgressFeed(),
                    cancellationToken)
                .ConfigureAwait(false))
            : throw new InvalidOperationException(CompositionExecutionTestSupport.FormatIssues(
                prepared.Issues.Count != 0
                    ? prepared.Issues
                    : [new CompositionIssue(
                        prepared.SessionIssue?.Code ?? AuthoringSessionIssueCodes.StaleInspection,
                        prepared.SessionIssue?.Message ??
                            "Standard Merge preparation did not produce one accepted session.")]));
    }
}
