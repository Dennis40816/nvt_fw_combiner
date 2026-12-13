// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class AcceptedSessionCompositionExecution
{
    internal static async ValueTask VerifySelectedFilesAsync(IReadOnlyList<InputArtifactBinding> bindings,
        ISelectedFileContentInspector inspector, CancellationToken cancellationToken)
    {
        ImmutableArray<CompositionIssue> issues = await CheckSelectedFilesAsync(bindings, inspector, cancellationToken).ConfigureAwait(false);
        if (!issues.IsEmpty)
        {
            throw new CompositionPreRunRefusalException(issues);
        }
    }

    /// <summary>Checks identity only; General Merge warns while fixed workflows refuse.</summary>
    internal static async ValueTask<ImmutableArray<CompositionIssue>> CheckSelectedFilesAsync(
        IReadOnlyList<InputArtifactBinding> bindings,
        ISelectedFileContentInspector inspector,
        CancellationToken cancellationToken,
        bool warnChanges = false)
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
                throw new InvalidOperationException($"Input binding '{binding.BindingId}' has no accepted content identity.");
            if (!warnChanges || !reads.TryGetValue(binding.ArtifactId, out (FileStamp? Stamp, CompositionIssue? Failure) read))
            {
                read = await ReadSelectedFileIdentityAsync(binding, inspector,
                    warnChanges ? long.MaxValue : Math.Max(1, accepted.AcceptedLength), cancellationToken).ConfigureAwait(false);
                if (warnChanges)
                {
                    reads.Add(binding.ArtifactId, read);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (read.Failure is null && read.Stamp == accepted)
            {
                continue;
            }
            issues.Add(warnChanges
                ? CreateSelectedFileWarning(binding, accepted, read.Stamp)
                : read.Failure ?? new CompositionIssue(
                    CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
                    $"Artifact binding '{binding.BindingId}' no longer matches its accepted length and SHA-256; the run was not started.",
                    binding.BindingId));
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
            return (current.FileStamp, null);
        }
        catch (Exception exception) when (
            exception is SelectedFileSizeLimitExceededException or SelectedFileChangedDuringInspectionException)
        {
            return (null, new CompositionIssue(
                CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
                $"Artifact binding '{binding.BindingId}' changed length or content during verification; the run was not started.",
                binding.BindingId));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
                System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            return (null, new CompositionIssue(
                CompositionPlanningIssueCodes.InputArtifactReadFailed,
                $"Unable to read artifact binding '{binding.BindingId}' ({exception.GetType().Name}); it may be missing or locked by another program. The run was not started.",
                binding.BindingId));
        }
    }

    private static CompositionIssue CreateSelectedFileWarning(InputArtifactBinding binding, FileStamp accepted, FileStamp? current)
    {
        string fileName = binding.OriginalFileName ?? Path.GetFileName(binding.ArtifactId);
        string acceptedPrefix = accepted.Sha256[..12];
        string currentPrefix = current?.Sha256[..12] ?? string.Empty;
        string code = current is null ? GeneralSelectedFileWarningCodes.Unavailable : GeneralSelectedFileWarningCodes.Changed;
        string message = current is null
            ? $"Selected row '{binding.BindingId}' file '{fileName}' could not be verified on disk. Build uses the accepted bytes. Check the file and select it again to use its current content."
            : $"Selected row '{binding.BindingId}' file '{fileName}' changed on disk (accepted SHA-256 {acceptedPrefix}, current {currentPrefix}). Build uses the accepted bytes. Select the file again to use its current content.";
        return new CompositionIssue(code, message, binding.BindingId, CompositionIssueSeverity.Warning,
            arguments: [binding.BindingId, fileName, acceptedPrefix, currentPrefix]);
    }

    internal static InputArtifactBinding[] CreateGeneralSelectionCheckBindings(
        IReadOnlyList<InputArtifactBinding> bindings, IReadOnlyList<InputArtifactBinding> plannedBindings)
    {
        Dictionary<string, InputArtifactBinding> bySpace = bindings.ToDictionary(
            static binding => binding.AddressSpaceId, StringComparer.Ordinal);
        return [.. plannedBindings.Select(row =>
        {
            InputArtifactBinding accepted = bySpace[row.AddressSpaceId];
            return new InputArtifactBinding(accepted.AddressSpaceId, row.BindingId, accepted.ArtifactId,
                accepted.OriginalFileName, accepted.ArtifactClass, accepted.AcceptedContentStamp);
        })];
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
