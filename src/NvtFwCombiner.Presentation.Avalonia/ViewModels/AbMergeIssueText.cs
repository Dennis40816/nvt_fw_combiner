// Copyright (c) 2026 Dennis Liu. All rights reserved.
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
            "firmware-config.chip-count-required" => "TpChipCountRequired",
            "firmware-config.chip-count-unreadable" => "TpChipCountUnreadable",
            "AB_TP_TOPOLOGY_MISMATCH" => "AbTpTopologyMismatch",
            "AB_TP_TOPOLOGY_SELECTION_MISMATCH" => "AbTpTopologySelectionMismatch",
            "AB_TP_SOURCE_GEOMETRY_INVALID" => "AbTpSourceGeometryInvalid",
            "AB_FORMAT_MISMATCH" => "AbFormatMismatch",
            "AB_FORMAT_NOT_DECLARED" => "AbFormatNotDeclared",
            "AB_FORMAT_CONFIGURATION_INVALID" => "AbFormatConfigurationInvalid",
            "AB_FORMAT_PRIMARY_INVALID" => "AbFormatPrimaryInvalid",
            "AB_FORMAT_TOPOLOGY_REQUIRED" => "AbFormatTopologyRequired",
            "AB_FORMAT_TOPOLOGY_UNEXPECTED" => "AbFormatTopologyUnexpected",
            "AB_FORMAT_MAP_UNAVAILABLE" => "AbFormatMapUnavailable",
            "AB_FORMAT_INPUT_INVALID" => "AbFormatInputInvalid",
            "AB_FORMAT_ROUTE_UNAVAILABLE" => "AbFormatRouteUnavailable",
            "AB_FORMAT_ROUTE_MISMATCH" => "AbFormatRouteMismatch",
            "AB_FORMAT_PUBLICATION_STALE" => "AbFormatPublicationStale",
            "AB_FORMAT_FEATURE_DISABLED" => "AbFormatFeatureDisabled",
            _ => null,
        };
    }
}
