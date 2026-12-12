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
            if (source.FirmwareRange.EndExclusive > stagedSourceBytes.LongLength)
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.LegacyStagedSourceRangeOutsideInput,
                    "Staged source bytes target a range outside the staged firmware image.");
            }

            ReadOnlySpan<byte> bytes = source.Bytes.Span;
            int targetStart = checked((int)source.FirmwareRange.Start);
            for (int index = 0; index < bytes.Length; index++)
            {
                int targetIndex = targetStart + index;
                if (written[targetIndex] && stagedSourceBytes[targetIndex] != bytes[index])
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.LegacyStagedSourceConflict,
                        $"Staged source bytes conflict at firmware offset 0x{targetIndex:X}.");
                }

                stagedSourceBytes[targetIndex] = bytes[index];
                written[targetIndex] = true;
            }
        }

        return null;
    }

    private static CompositionIssue? MaterializeStagedBlockFiles(
        IReadOnlyList<ExternalProcessorProtocolBlock> blocks,
        byte[] firmwareBytes,
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        string binDirectory)
    {
        if (!TryCreateArtifactIndex(stagedArtifacts, out Dictionary<string, ExternalProcessorStagedArtifact>? artifactsById, out CompositionIssue? artifactIndexIssue))
        {
            return artifactIndexIssue;
        }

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
                artifactsById!.TryGetValue(block.StagedArtifactId, out ExternalProcessorStagedArtifact? fileArtifact))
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
                if (!artifactsById!.TryGetValue(block.StagedArtifactId!, out ExternalProcessorStagedArtifact? artifact))
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.StagedArtifactUnknown,
                        $"Postbuild block '{block.BlockId}' requires staged artifact '{block.StagedArtifactId}'.",
                        block.BlockId);
                }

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
            int targetStart = checked((int)block.SourceOffset);
            for (int index = 0; index < sourceBytes.Length; index++)
            {
                int targetIndex = targetStart + index;
                if (writtenBytes[targetIndex] && fileBytes[targetIndex] != sourceBytes[index])
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.LegacyStagingProjectionConflict,
                        $"Postbuild block '{block.BlockId}' writes conflicting bytes to staged file '{block.SourceFileName}' at offset 0x{targetIndex:X}.",
                        block.BlockId);
                }

                fileBytes[targetIndex] = sourceBytes[index];
                writtenBytes[targetIndex] = true;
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
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts)
    {
        if (!TryCreateArtifactIndex(stagedArtifacts, out Dictionary<string, ExternalProcessorStagedArtifact>? artifactsById, out CompositionIssue? artifactIndexIssue))
        {
            return artifactIndexIssue;
        }

        HashSet<string> requiredArtifactIds = [
            .. commandPlan.Commands
                .SelectMany(command => command.Blocks)
                .Where(block => block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
                .Select(block => block.StagedArtifactId!),
        ];
        foreach (string artifactId in requiredArtifactIds)
        {
            if (!artifactsById!.ContainsKey(artifactId))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactUnknown,
                    $"Selected postbuild command requires staged artifact '{artifactId}'.");
            }
        }

        HashSet<string> acceptedArtifactIds = [
            .. commandPlan.Commands
                .SelectMany(command => command.Blocks)
                .Where(block => block.StagedArtifactId is not null)
                .Select(block => block.StagedArtifactId!),
        ];
        ExternalProcessorStagedArtifact? unusedArtifact = stagedArtifacts.FirstOrDefault(
            artifact => !acceptedArtifactIds.Contains(artifact.ArtifactId));
        return unusedArtifact is null
            ? null
            : new CompositionIssue(
                ExternalToolIssueCodes.StagedArtifactUnused,
                $"Staged artifact '{unusedArtifact.ArtifactId}' is not consumed by the selected postbuild command plan.");
    }

    private static async ValueTask<CompositionIssue?> VerifyStagedArtifactsUnchangedAsync(
        IReadOnlyList<ExternalProcessorProtocolBlock> blocks,
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        string binDirectory,
        CancellationToken cancellationToken)
    {
        foreach (ExternalProcessorProtocolBlock block in blocks
            .Where(block => block.StagedArtifactId is not null)
            .DistinctBy(block => block.StagedArtifactId, StringComparer.Ordinal))
        {
            ExternalProcessorStagedArtifact? artifact = stagedArtifacts.FirstOrDefault(
                candidate => string.Equals(candidate.ArtifactId, block.StagedArtifactId, StringComparison.Ordinal));
            if (artifact is null)
            {
                if (block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
                {
                    return new CompositionIssue(
                        ExternalToolIssueCodes.StagedArtifactUnknown,
                        $"Postbuild block '{block.BlockId}' requires staged artifact '{block.StagedArtifactId}'.",
                        block.BlockId);
                }

                continue;
            }

            string artifactPath = Path.Combine(binDirectory, block.SourceFileName);
            if (!File.Exists(artifactPath))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactModified,
                    $"External processor removed staged artifact file '{block.SourceFileName}'.",
                    block.BlockId);
            }

            if (!await StagedArtifactFileVerifier
                    .MatchesAsync(artifactPath, artifact.Bytes, cancellationToken)
                    .ConfigureAwait(false))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactModified,
                    $"External processor modified immutable staged artifact '{block.StagedArtifactId}'.",
                    block.BlockId);
            }
        }

        return null;
    }

    private static bool TryCreateArtifactIndex(
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        out Dictionary<string, ExternalProcessorStagedArtifact>? artifactsById,
        out CompositionIssue? issue)
    {
        artifactsById = new Dictionary<string, ExternalProcessorStagedArtifact>(StringComparer.Ordinal);
        foreach (ExternalProcessorStagedArtifact artifact in stagedArtifacts)
        {
            if (!artifactsById.TryAdd(artifact.ArtifactId, artifact))
            {
                issue = new CompositionIssue(
                    ExternalToolIssueCodes.StagedArtifactDuplicate,
                    $"Staged artifact '{artifact.ArtifactId}' is supplied more than once.");
                artifactsById = null;
                return false;
            }
        }

        issue = null;
        return true;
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

        long minimumLength = GetMinimumCommandOutputLength(command, expectedLength);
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

        long minimumLength = GetMinimumCommandOutputLength(command, expectedLength);
        if (outputLength < minimumLength || tailSnapshot is null)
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

    private static long GetMinimumCommandOutputLength(
        ExternalProcessorProtocolCommand command,
        long originalLength)
    {
        return command.Blocks.Count == 0
            ? originalLength
            : command.Blocks.Max(block => block.FirmwareRange.EndExclusive);
    }

    private static byte[] GetOrGrow(Dictionary<string, byte[]> files, string fileName, long requiredLength)
    {
        if (requiredLength > int.MaxValue)
        {
            throw new IOException("Staged block file exceeds supported runtime length.");
        }

        int length = checked((int)requiredLength);
        if (!files.TryGetValue(fileName, out byte[]? bytes))
        {
            bytes = new byte[length];
            files.Add(fileName, bytes);
            return bytes;
        }

        if (bytes.Length >= length)
        {
            return bytes;
        }

        Array.Resize(ref bytes, length);
        files[fileName] = bytes;
        return bytes;
    }

    private static bool[] GetOrGrow(Dictionary<string, bool[]> files, string fileName, long requiredLength)
    {
        if (requiredLength > int.MaxValue)
        {
            throw new IOException("Staged block file exceeds supported runtime length.");
        }

        int length = checked((int)requiredLength);
        if (!files.TryGetValue(fileName, out bool[]? bytes))
        {
            bytes = new bool[length];
            files.Add(fileName, bytes);
            return bytes;
        }

        if (bytes.Length >= length)
        {
            return bytes;
        }

        Array.Resize(ref bytes, length);
        files[fileName] = bytes;
        return bytes;
    }

    private static StagingTreePolicy CreateStagingTreePolicy(
        ExternalCombinerToolManifest manifest,
        ExternalProcessorProtocolPlan commandPlan)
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
            .Select(block => block.SourceFileName)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            _ = allowedRelativePaths.Add(Path.Combine(BinDirectoryName, stagedFileName));
        }

        foreach (string extraFileName in manifest.AllowedExtraOutputFiles)
        {
            _ = allowedRelativePaths.Add(Path.Combine(OutputDirectoryName, extraFileName));
        }

        HashSet<string> allowedRelativeDirectories = new(StringComparer.OrdinalIgnoreCase)
        {
            OutputDirectoryName,
            BinDirectoryName,
        };
        return new StagingTreePolicy(allowedRelativePaths, allowedRelativeDirectories);
    }

    private static CompositionIssue? ValidateStagingTree(
        string runDirectory,
        StagingTreePolicy policy)
    {
        foreach (string directoryPath in Directory.EnumerateDirectories(runDirectory, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(runDirectory, directoryPath);
            if (!policy.AllowsDirectory(relativePath))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagingUnexpectedDirectory,
                    $"External processor left unexpected staging directory '{relativePath}'.");
            }
        }

        foreach (string filePath in Directory.EnumerateFiles(runDirectory, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(runDirectory, filePath);
            if (!policy.AllowsFile(relativePath))
            {
                return new CompositionIssue(
                    ExternalToolIssueCodes.StagingUnexpectedFile,
                    $"External processor left unexpected staging file '{relativePath}'.");
            }
        }

        return null;
    }

    private sealed class StagingTreePolicy(
        HashSet<string> allowedRelativePaths,
        HashSet<string> allowedRelativeDirectories)
    {
        private readonly HashSet<string> _allowedRelativePaths = allowedRelativePaths;
        private readonly HashSet<string> _allowedRelativeDirectories = allowedRelativeDirectories;

        internal bool AllowsFile(string relativePath)
        {
            return _allowedRelativePaths.Contains(relativePath);
        }

        internal bool AllowsDirectory(string relativePath)
        {
            return _allowedRelativeDirectories.Contains(relativePath);
        }
    }

    private sealed record ShortOutputTailSnapshot(long Start, byte[] Bytes);
}
