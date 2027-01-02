// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Shared localized wording for existing AB authoring diagnostics.</summary>
internal static class AbMergeIssueText
{
    /// <summary>Returns the shared card sentence for a diagnostic code, or a generic Merge sentence for an unknown code.</summary>
    internal static string Sentence(string code, ShellLanguage language)
    {
        // Standard and AB Merge both publish compilation refusals here, so the fallback names no single mode.
        return AuthoringIssueText.Find(language, code) ?? ShellTextResources.For(language).Get("MergeCompilationRefused");
    }

    /// <summary>Returns the AB sentence for a known AB diagnostic code, or null; <see cref="AuthoringIssueText"/> chains it.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        return Key(code) is { } key ? ShellTextResources.For(language).Get(key) : null;
    }

    internal static string? Key(string code)
    {
        return code switch
        {
            InputArtifactInspectionIssueCodes.TpChipCountRequired => "TpChipCountRequired",
            InputArtifactInspectionIssueCodes.TpChipCountUnreadable => "TpChipCountUnreadable",
            CompositionPlanningIssueCodes.AbTpTopologyMismatch => "AbTpTopologyMismatch",
            CompositionPlanningIssueCodes.AbTpTopologySelectionMismatch => "AbTpTopologySelectionMismatch",
            CompositionPlanningIssueCodes.AbTpSourceGeometryInvalid => "AbTpSourceGeometryInvalid",
            CompositionPlanningIssueCodes.AbFormatMismatch => "AbFormatMismatch",
            CompositionPlanningIssueCodes.AbFormatNotDeclared => "AbFormatNotDeclared",
            CompositionPlanningIssueCodes.AbFormatConfigurationInvalid => "AbFormatConfigurationInvalid",
            CompositionPlanningIssueCodes.AbFormatPrimaryInvalid => "AbFormatPrimaryInvalid",
            CompositionPlanningIssueCodes.AbFormatTopologyRequired => "AbFormatTopologyRequired",
            CompositionPlanningIssueCodes.AbFormatTopologyUnexpected => "AbFormatTopologyUnexpected",
            CompositionPlanningIssueCodes.AbFormatMapUnavailable => "AbFormatMapUnavailable",
            CompositionPlanningIssueCodes.AbFormatInputInvalid => "AbFormatInputInvalid",
            CompositionPlanningIssueCodes.AbFormatRouteUnavailable => "AbFormatRouteUnavailable",
            CompositionPlanningIssueCodes.AbFormatRouteMismatch => "AbFormatRouteMismatch",
            CompositionPlanningIssueCodes.AbFormatPublicationStale => "AbFormatPublicationStale",
            CompositionPlanningIssueCodes.AbFormatFeatureDisabled => "AbFormatFeatureDisabled",
            _ => null,
        };
    }
}
