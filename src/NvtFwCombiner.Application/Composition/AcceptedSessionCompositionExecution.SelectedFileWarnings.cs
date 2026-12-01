// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class AcceptedSessionCompositionExecution
{
    /// <summary>Checks each distinct path once and keeps each selected row's accepted identity.</summary>
    internal static async ValueTask<ImmutableArray<CompositionIssue>> WarnChangedGeneralSelectionsAsync(
        IReadOnlyList<InputArtifactBinding> bindings,
        ISelectedFileContentInspector inspector,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(inspector);
        StringComparer comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        Dictionary<string, (FileStamp? Stamp, CompositionIssue? Failure)> reads = new(comparer);
        List<CompositionIssue> issues = [];
        foreach (InputArtifactBinding binding in bindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FileStamp accepted = binding.AcceptedContentStamp ??
                throw new InvalidOperationException("A selected General row requires an accepted content identity.");
            string path = Path.GetFullPath(binding.ArtifactId);
            if (!reads.TryGetValue(path, out (FileStamp? Stamp, CompositionIssue? Failure) read))
            {
                // Identity-only mode retains no current payload. A grown file still needs its complete SHA.
                read = await ReadSelectedFileIdentityAsync(binding, inspector, long.MaxValue, cancellationToken)
                    .ConfigureAwait(false);
                reads.Add(path, read);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (read.Failure is null && read.Stamp == accepted)
            {
                continue;
            }
            string fileName = Path.GetFileName(path);
            string acceptedPrefix = accepted.Sha256[..12];
            string currentPrefix = read.Stamp?.Sha256[..12] ?? string.Empty;
            string code = read.Failure is null
                ? GeneralSelectedFileWarningCodes.Changed : GeneralSelectedFileWarningCodes.Unavailable;
            string message = read.Failure is null
                ? $"Selected row '{binding.BindingId}' file '{fileName}' changed on disk (accepted SHA-256 {acceptedPrefix}, current {currentPrefix}). Build uses the accepted bytes. Select the file again to use its current content."
                : $"Selected row '{binding.BindingId}' file '{fileName}' could not be verified on disk. Build uses the accepted bytes. Check the file and select it again to use its current content.";
            issues.Add(new CompositionIssue(code, message, binding.BindingId, CompositionIssueSeverity.Warning,
                [binding.BindingId, fileName, acceptedPrefix, currentPrefix]));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return [.. issues];
    }

    private static async ValueTask<(FileStamp? Stamp, CompositionIssue? Failure)> ReadSelectedFileIdentityAsync(
        InputArtifactBinding binding, ISelectedFileContentInspector inspector, long maximumBytes,
        CancellationToken cancellationToken)
    {
        try
        {
            SelectedFileContentInspection current = await inspector.InspectAsync(
                binding.ArtifactId, maximumBytes, cancellationToken, SelectedFileContentInspectionMode.IdentityOnly)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return (current.FileStamp, null);
        }
        catch (Exception exception) when (
            exception is SelectedFileSizeLimitExceededException or SelectedFileChangedDuringInspectionException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (null, new CompositionIssue(
                CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
                $"Artifact binding '{binding.BindingId}' changed length or content during verification; the run was not started.",
                binding.BindingId));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
                System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (null, new CompositionIssue(
                CompositionPlanningIssueCodes.InputArtifactReadFailed,
                $"Unable to read artifact binding '{binding.BindingId}' ({exception.GetType().Name}); it may be missing or locked by another program. The run was not started.",
                binding.BindingId));
        }
    }
}

/// <summary>Nonblocking Build-start diagnostics for accepted General Merge selections.</summary>
public static class GeneralSelectedFileWarningCodes
{
    /// <summary>The current complete-file length or SHA differs from the accepted identity.</summary>
    public const string Changed = "authoring.general.selected-file-changed";
    /// <summary>No stable current identity could be read; execution still uses accepted bytes.</summary>
    public const string Unavailable = "authoring.general.selected-file-unavailable";
}
