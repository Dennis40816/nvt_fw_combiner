namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record PlanningCardText(
    string Title, string Subtitle, IReadOnlyList<string> Rows, string Status);
