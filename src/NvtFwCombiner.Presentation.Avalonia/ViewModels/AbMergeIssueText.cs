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
        var text = ShellTextResources.For(language);
        return code switch
        {
            "firmware-config.chip-count-required" => text.Get("TpChipCountRequired"),
            "firmware-config.chip-count-unreadable" => text.Get("TpChipCountUnreadable"),
            "AB_TP_TOPOLOGY_MISMATCH" => text.Get("AbTpTopologyMismatch"),
            "AB_TP_TOPOLOGY_SELECTION_MISMATCH" => text.Get("AbTpTopologySelectionMismatch"),
            "AB_TP_SOURCE_GEOMETRY_INVALID" => text.Get("AbTpSourceGeometryInvalid"),
            "AB_FORMAT_MISMATCH" => text.Get("AbFormatMismatch"),
            "AB_FORMAT_NOT_DECLARED" => text.Get("AbFormatNotDeclared"),
            "AB_FORMAT_CONFIGURATION_INVALID" => text.Get("AbFormatConfigurationInvalid"),
            "AB_FORMAT_PRIMARY_INVALID" => text.Get("AbFormatPrimaryInvalid"),
            "AB_FORMAT_TOPOLOGY_REQUIRED" => text.Get("AbFormatTopologyRequired"),
            "AB_FORMAT_TOPOLOGY_UNEXPECTED" => text.Get("AbFormatTopologyUnexpected"),
            "AB_FORMAT_MAP_UNAVAILABLE" => text.Get("AbFormatMapUnavailable"),
            "AB_FORMAT_INPUT_INVALID" => text.Get("AbFormatInputInvalid"),
            "AB_FORMAT_ROUTE_UNAVAILABLE" => text.Get("AbFormatRouteUnavailable"),
            "AB_FORMAT_ROUTE_MISMATCH" => text.Get("AbFormatRouteMismatch"),
            "AB_FORMAT_PUBLICATION_STALE" => text.Get("AbFormatPublicationStale"),
            _ => null,
        };
    }
}
