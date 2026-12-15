// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Contracts.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

internal sealed partial class LegacyCombinerProcessorAdapter
{
    private static CompositionIssue? ApplyStagedSourceOverrides(
        byte[] stagedSourceBytes,
        IReadOnlyList<ExternalProcessorStagedSource> stagedSources)
    {
        if (stagedSources.Count == 0)
        {
            return null;
        }

        bool[] written = new bool[stagedSourceBytes.Length];
        foreach (ExternalProcessorStagedSource source in stagedSources)
        {
            int conflict = WriteProjection(stagedSourceBytes, written, checked((int)source.FirmwareRange.Start), source.Bytes.Span);
            if (conflict >= 0)
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.LegacyStagedSourceConflict,
                    $"Staged source bytes conflict at firmware offset 0x{conflict:X}.");
            }
        }

        return null;
    }

    // A second projection may repeat a byte but cannot change it.
    private static int WriteProjection(byte[] target, bool[] written, int offset, ReadOnlySpan<byte> source)
    {
        for (int index = 0; index < source.Length; index++)
        {
            int position = checked(offset + index);
            if (written[position] && target[position] != source[index])
            {
                return position;
            }

            target[position] = source[index];
            written[position] = true;
        }

        return -1;
    }

    private static CompositionIssue? MaterializeStagedBlockFiles(
        IReadOnlyList<ExternalProcessorProtocolBlock> blocks,
        byte[] firmwareBytes,
        Dictionary<string, ExternalProcessorStagedArtifact> artifactsById,
        string binDirectory)
    {
        Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, bool[]> written = new(StringComparer.OrdinalIgnoreCase);
        foreach (ExternalProcessorProtocolBlock block in blocks
            .Where(block => block.SourceKind is ExternalProcessorProtocolBlockSourceKind.StagedFile or
                ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
            .OrderBy(block => block.SourceFileName, StringComparer.Ordinal)
            .ThenBy(block => block.SourceOffset)
            .ThenBy(block => block.FirmwareRange.Start))
        {
            if (block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedFile &&
                block.StagedArtifactId is not null &&
                artifactsById.TryGetValue(block.StagedArtifactId, out ExternalProcessorStagedArtifact? fileArtifact))
            {
                if (block.SourceOffset > 0 &&
                    checked(block.SourceOffset + block.FirmwareRange.Length) > fileArtifact.Bytes.Length)
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.StagedFileRangeOutsideArtifact,
                        $"Postbuild block '{block.BlockId}' reads outside staged file artifact '{block.StagedArtifactId}'.",
                        block.BlockId);
                }

                byte[] exactFileBytes = fileArtifact.Bytes.ToArray();
                if (files.TryGetValue(block.SourceFileName, out byte[]? existingFileBytes))
                {
                    if (!existingFileBytes.AsSpan().SequenceEqual(exactFileBytes))
                    {
                        return new CompositionIssue(
                            ExternalToolIssueCodes.LegacyStagingProjectionConflict,
                            $"Postbuild staged file '{block.SourceFileName}' has conflicting exact artifacts.",
                            block.BlockId);
                    }
                }
                else
                {
                    files.Add(block.SourceFileName, exactFileBytes);
                    bool[] exactWrittenBytes = new bool[exactFileBytes.Length];
                    Array.Fill(exactWrittenBytes, true);
                    written.Add(block.SourceFileName, exactWrittenBytes);
                }

                continue;
            }

            ReadOnlySpan<byte> sourceBytes;
            if (block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
            {
                ExternalProcessorStagedArtifact artifact = artifactsById[block.StagedArtifactId!];
                if (checked(block.SourceOffset + block.FirmwareRange.Length) > artifact.Bytes.Length)
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.StagedArtifactRangeOutsideArtifact,
                        $"Postbuild block '{block.BlockId}' reads outside staged artifact '{block.StagedArtifactId}'.",
                        block.BlockId);
                }

                sourceBytes = artifact.Bytes.Span.Slice(
                    checked((int)block.SourceOffset),
                    checked((int)block.FirmwareRange.Length));
            }
            else
            {
                if (block.FirmwareRange.EndExclusive > firmwareBytes.LongLength)
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.LegacyStagingRangeOutsideInput,
                        $"Postbuild block '{block.BlockId}' reads outside the staged firmware image.",
                        block.BlockId);
                }

                sourceBytes = firmwareBytes.AsSpan(
                    (int)block.FirmwareRange.Start,
                    (int)block.FirmwareRange.Length);
            }

            long requiredLength = checked(block.SourceOffset + block.FirmwareRange.Length);
            byte[] fileBytes = GetOrGrow(files, block.SourceFileName, requiredLength);
            bool[] writtenBytes = GetOrGrow(written, block.SourceFileName, requiredLength);
            int conflict = WriteProjection(fileBytes, writtenBytes, checked((int)block.SourceOffset), sourceBytes);
            if (conflict >= 0)
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.LegacyStagingProjectionConflict,
                    $"Postbuild block '{block.BlockId}' writes conflicting bytes to staged file '{block.SourceFileName}' at offset 0x{conflict:X}.",
                    block.BlockId);
            }
        }

        foreach ((string fileName, byte[] bytes) in files)
        {
            File.WriteAllBytes(Path.Combine(binDirectory, fileName), bytes);
        }

        return null;
    }

    private static CompositionIssue? ValidateStagedArtifacts(
        ExternalProcessorProtocolPlan commandPlan,
        Dictionary<string, ExternalProcessorStagedArtifact> artifactsById)
    {
        HashSet<string> accepted = new(StringComparer.Ordinal);
        foreach (ExternalProcessorProtocolBlock block in commandPlan.Commands.SelectMany(static command => command.Blocks))
        {
            if (block.StagedArtifactId is { } id)
            {
                if (block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedArtifact && !artifactsById.ContainsKey(id))
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.StagedArtifactUnknown,
                        $"Selected postbuild command requires staged artifact '{id}'.");
                }

                _ = accepted.Add(id);
            }
        }

        string? unusedArtifact = artifactsById.Keys.FirstOrDefault(id => !accepted.Contains(id));
        return unusedArtifact is null
            ? null
            : new CompositionIssue(
                ExternalToolIssueCodes.StagedArtifactUnused,
                $"Staged artifact '{unusedArtifact}' is not consumed by the selected postbuild command plan.");
    }

    private static async ValueTask<CompositionIssue?> VerifyStagedArtifactsUnchangedAsync(
        IReadOnlyList<ExternalProcessorProtocolBlock> blocks,
        Dictionary<string, ExternalProcessorStagedArtifact> artifactsById,
        string binDirectory,
        CancellationToken cancellationToken)
    {
        foreach (ExternalProcessorProtocolBlock block in blocks
            .Where(block => block.StagedArtifactId is not null)
            .DistinctBy(block => block.StagedArtifactId, StringComparer.Ordinal))
        {
            if (artifactsById.TryGetValue(block.StagedArtifactId!, out ExternalProcessorStagedArtifact? artifact))
            {
                CompositionIssue? issue = await VerifyArtifactAsync(
                    Path.Combine(binDirectory, block.SourceFileName), artifact, block, cancellationToken).ConfigureAwait(false);
                if (issue is not null)
                {
                    return issue;
                }
            }
        }

        return null;
    }

    private static void ResetDirectory(string directory)
    {
        foreach (string filePath in Directory.EnumerateFiles(directory))
        {
            File.Delete(filePath);
        }
    }

    private static async ValueTask<ShortOutputTailSnapshot?> CaptureShortOutputTailAsync(
        string firmwarePath,
        ExternalProcessorProtocolCommand command,
        long expectedLength,
        CancellationToken cancellationToken)
    {
        if (!command.RetainShortOutputTail)
        {
            return null;
        }

        long minimumLength = command.Blocks.Count == 0
            ? expectedLength
            : command.Blocks.Max(block => block.FirmwareRange.EndExclusive);
        if (minimumLength >= expectedLength)
        {
            return null;
        }

        byte[] tailBytes = new byte[checked((int)(expectedLength - minimumLength))];
        await using FileStream stream = new(
            firmwarePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length != expectedLength)
        {
            throw new IOException("The staged firmware length changed before short-output normalization capture.");
        }

        stream.Position = minimumLength;
        await stream.ReadExactlyAsync(tailBytes, cancellationToken).ConfigureAwait(false);
        return new ShortOutputTailSnapshot(minimumLength, tailBytes);
    }

    private static async ValueTask<CompositionIssue?> NormalizeShortenedFirmwareAsync(
        string firmwarePath,
        ExternalProcessorProtocolCommand command,
        long expectedLength,
        ShortOutputTailSnapshot? tailSnapshot,
        CancellationToken cancellationToken)
    {
        long outputLength = new FileInfo(firmwarePath).Length;
        if (outputLength == expectedLength)
        {
            return null;
        }

        if (outputLength > expectedLength)
        {
            return new CompositionIssue(
                ExternalToolIssueCodes.OutputLengthChanged,
                "External processor changed the firmware image length.",
                command.CommandId);
        }

        if (tailSnapshot is null || outputLength < tailSnapshot.Start)
        {
            return new CompositionIssue(
                ExternalToolIssueCodes.OutputLengthChanged,
                $"External processor command '{command.CommandId}' shortened the firmware image below its declared write coverage.",
                command.CommandId);
        }

        int tailOffset = checked((int)(outputLength - tailSnapshot.Start));
        await using FileStream stream = new(
            firmwarePath,
            FileMode.Append,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await stream.WriteAsync(tailSnapshot.Bytes.AsMemory(tailOffset), cancellationToken).ConfigureAwait(false);
        return null;
    }

    private static T[] GetOrGrow<T>(Dictionary<string, T[]> files, string fileName, long requiredLength)
    {
        if (requiredLength > int.MaxValue)
        {
            throw new IOException("Staged block file exceeds supported runtime length.");
        }

        int length = checked((int)requiredLength);
        if (!files.TryGetValue(fileName, out T[]? bytes) || bytes.Length < length)
        {
            Array.Resize(ref bytes, length);
            files[fileName] = bytes;
        }

        return bytes;
    }

    private static StagingTreePolicy CreateStagingTreePolicy(
        ExternalCombinerToolManifest manifest,
        ExternalProcessorProtocolPlan commandPlan,
        Dictionary<string, ExternalProcessorStagedArtifact> artifacts)
    {
        HashSet<string> allowedRelativePaths = new(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(OutputDirectoryName, commandPlan.TargetFileName),
            Path.Combine(OutputDirectoryName, MapFileName),
        };
        foreach (string stagedFileName in commandPlan.Commands
            .SelectMany(static command => command.Blocks)
            .Where(static block => block.SourceKind is
                ExternalProcessorProtocolBlockSourceKind.StagedFile or
                ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
            .Select(block => block.SourceFileName))
        {
            _ = allowedRelativePaths.Add(Path.Combine(BinDirectoryName, stagedFileName));
        }

        foreach (string extraFileName in manifest.AllowedExtraOutputFiles)
        {
            _ = allowedRelativePaths.Add(Path.Combine(OutputDirectoryName, extraFileName));
        }

        return new StagingTreePolicy(allowedRelativePaths, artifacts);
    }

    private static CompositionIssue? ValidateStagingTree(
        string runDirectory,
        StagingTreePolicy policy)
    {
        foreach (string directoryPath in Directory.EnumerateDirectories(runDirectory, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(runDirectory, directoryPath);
            if (!StringComparer.OrdinalIgnoreCase.Equals(relativePath, OutputDirectoryName) &&
                !StringComparer.OrdinalIgnoreCase.Equals(relativePath, BinDirectoryName))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagingUnexpectedDirectory,
                    $"External processor left unexpected staging directory '{relativePath}'.");
            }
        }

        foreach (string filePath in Directory.EnumerateFiles(runDirectory, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(runDirectory, filePath);
            if (!policy.Files.Contains(relativePath))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagingUnexpectedFile,
                    $"External processor left unexpected staging file '{relativePath}'.");
            }
        }

        return null;
    }

    private sealed record StagingTreePolicy(
        HashSet<string> Files, Dictionary<string, ExternalProcessorStagedArtifact> Artifacts);

    private sealed record ShortOutputTailSnapshot(long Start, byte[] Bytes);
}
