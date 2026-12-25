// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Immutable text-to-draft preparation; it does not grant execution admission.</summary>
public sealed class GeneralMergeDraftPreparation
{
    internal GeneralMergeDraftPreparation(
        GeneralMergeOutputInitializer? initializer,
        CompositionIssue? initializerIssue,
        GeneralMappingDraftState? mappings,
        IReadOnlyList<CompositionIssue> draftIssues)
    {
        Initializer = initializer;
        InitializerIssue = initializerIssue;
        Draft = initializer is not null && mappings is not null ? new GeneralMergeDraftState(initializer, mappings) : null;
        DraftIssues = Array.AsReadOnly([.. draftIssues]);
        Issues = initializerIssue is null ? DraftIssues : Array.AsReadOnly<CompositionIssue>([initializerIssue, .. DraftIssues]);
    }

    /// <summary>The exact output initializer when parsing succeeded.</summary>
    public GeneralMergeOutputInitializer? Initializer { get; }

    /// <summary>The original refusal when the initializer could not be parsed.</summary>
    public CompositionIssue? InitializerIssue { get; }

    /// <summary>The complete typed draft, absent when either parser refused the input.</summary>
    public GeneralMergeDraftState? Draft { get; }

    /// <summary>All issues returned by the canonical mapping draft owner, in its order.</summary>
    public IReadOnlyList<CompositionIssue> DraftIssues { get; }

    /// <summary>Initializer refusal followed by mapping draft issues, without rewriting severity.</summary>
    public IReadOnlyList<CompositionIssue> Issues { get; }

    /// <summary>True only when the same initializer and mapping parsers both accepted.</summary>
    public bool Succeeded => Draft is not null && Issues.Count == 0;
}
