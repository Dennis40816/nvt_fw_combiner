// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Copies accepted source-space bindings and file names for the memory display.</summary>
internal static class MemoryDisplaySourceProjection
{
    /// <summary>Resolves sources only from the layout and its accepted authoring session.</summary>
    internal static Dictionary<string, MemoryDisplaySource> SelectedSources(MemoryLayoutSnapshot layout,
        ActiveSessionSnapshot authoring)
    {
        Dictionary<string, MemoryDisplaySource> result = new(StringComparer.Ordinal);
        foreach (MemoryLayoutSegment segment in layout.AfterSegments.Concat(layout.BeforeSegments))
        {
            Add(segment.SourceSpaceId, segment.SourceSlotId);
            Add(segment.ContentSource?.SourceSpaceId, segment.ContentSource?.SourceSlotId);
        }

        return result;

        void Add(string? spaceId, string? slotId)
        {
            if (spaceId is null || slotId is null || result.ContainsKey(spaceId))
            {
                return;
            }

            AuthoringSlotState? slot = authoring.Slots.FirstOrDefault(
                candidate => StringComparer.Ordinal.Equals(candidate.DefinitionId, slotId));
            if (slot is { SelectedPath: { } path, FileStamp: not null })
            {
                result.Add(spaceId, new MemoryDisplaySource(Path.GetFileName(path)));
            }
        }
    }
}

/// <summary>The accepted source file name used by memory display rows.</summary>
internal sealed record MemoryDisplaySource(string FileName);
