// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

public sealed partial class StagedExternalProcessorHost
{
    private static async ValueTask<UserScriptOutcome> ImportUserScriptOutputAsync(
        UserScriptRequest request,
        string runDirectory,
        UserScriptExecutionAudit audit,
        CancellationToken cancellationToken)
    {
        byte[] output;
        try
        {
            UserScriptProcessorAdapter.RejectLink(runDirectory);
            string workPath = Path.Combine(runDirectory, "work.bin");
            UserScriptProcessorAdapter.RejectLink(workPath);
            RegularFileGuard.RequirePath(workPath);
            await using FileStream stream = new(workPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
            RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, workPath);
            if (stream.Length > int.MaxValue)
            {
                throw new IOException("work.bin is too large to import into a managed image.");
            }

            output = new byte[(int)stream.Length];
            await stream.ReadExactlyAsync(output, cancellationToken).ConfigureAwait(false);
            if (stream.Length != output.Length)
            {
                throw new IOException("work.bin changed while being imported.");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.UnreadableOutput,
                $"work.bin could not be imported ({exception.GetType().Name}).", audit);
        }

        audit = audit with { AfterSha256 = UserScriptProcessorAdapter.Hash(output) };
        UserScriptWarning[] warnings;
        string[] notes;
        try
        {
            (warnings, notes) = await UserScriptProcessorAdapter.ReadResultAsync(runDirectory, request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.UnreadableResult,
                $"result.json could not be admitted ({exception.GetType().Name}).", audit);
        }

        List<string> changedInputs = [];
        foreach (UserScriptInput input in request.Inputs)
        {
            if (!await UserScriptInputMatchesAsync(runDirectory, input, cancellationToken).ConfigureAwait(false))
            {
                changedInputs.Add(input.Slot);
            }
        }

        ByteRange[] changed = FindUserScriptChangedRanges(request.WorkBytes.Span, output);
        ByteRange[] writable = [.. request.Writable.Select(range => ByteRange.FromStartEndExclusive(range.Start, range.End))];
        UserScriptMutationAudit mutation = new(request.OutputLength,
            Array.AsReadOnly(changed.Select(ToWorkRange).ToArray()),
            Array.AsReadOnly(changed.SelectMany(range => range.Subtract(writable)).Select(ToWorkRange).ToArray()),
            changedInputs.AsReadOnly());
        return UserScriptOutcome.FromAudit(output, mutation, audit, warnings, notes);
    }

    private static async ValueTask<bool> UserScriptInputMatchesAsync(
        string runDirectory, UserScriptInput input, CancellationToken cancellationToken)
    {
        try
        {
            UserScriptProcessorAdapter.RejectLink(Path.Combine(runDirectory, "inputs"));
            string path = Path.Combine(runDirectory, "inputs", input.Slot + ".bin");
            UserScriptProcessorAdapter.RejectLink(path);
            RegularFileGuard.RequirePath(path);
            return await StagedArtifactFileVerifier.MatchesAsync(path, input.Bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Missing, replaced and unreadable input copies are equally ignored; originals remain owned snapshots.
            return false;
        }
    }

    private static ByteRange[] FindUserScriptChangedRanges(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
    {
        int sharedLength = Math.Min(before.Length, after.Length);
        List<ByteRange> changed = [.. ByteDiff.FindChangedRanges(before[..sharedLength], after[..sharedLength])];
        if (before.Length != after.Length)
        {
            ByteRange tail = new(sharedLength, Math.Abs((long)after.Length - before.Length));
            if (changed.Count > 0 && changed[^1].EndExclusive == tail.Start)
            {
                changed[^1] = ByteRange.FromStartEndExclusive(changed[^1].Start, tail.EndExclusive);
            }
            else
            {
                changed.Add(tail);
            }
        }

        return [.. changed];
    }

    private static UserScriptRange ToWorkRange(ByteRange range)
    {
        return new("work", range.Start, range.EndExclusive);
    }
}
