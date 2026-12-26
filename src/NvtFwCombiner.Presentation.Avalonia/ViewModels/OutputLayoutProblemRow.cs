// Copyright (c) 2026 Dennis Liu. All rights reserved.
namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>A problem button's display data and path into the current layout tree.</summary>
internal sealed record OutputLayoutProblemRow(OutputLayoutNodeViewModel Node, string Detail, string Tooltip, IReadOnlyList<string> OpenPath)
{
    internal static IReadOnlyList<OutputLayoutProblemRow> Create(
        IReadOnlyList<OutputLayoutNodeViewModel> roots, ShellTextResources text)
    {
        var rows = new List<OutputLayoutProblemRow>();
        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (OutputLayoutNodeViewModel root in roots)
        {
            foreach (OutputLayoutNodeViewModel node in root.Children.Count > 0 ? root.Children : [root])
            {
                if (!node.HasProblem && !node.HasWarning) { continue; }
                string overlap = node.Problems.FirstOrDefault(fact => fact.Label == text.Get("OutputLayoutOverlap"))?.Value ?? string.Empty;
                string other = node.Problems.FirstOrDefault(fact => fact.Label == text.Get("OutputLayoutWith"))?.Value ?? string.Empty;
                string[] sides = [node.DisplayName, other];
                Array.Sort(sides, StringComparer.Ordinal);
                if (overlap.Length > 0 && !listed.Add(overlap + string.Join("|", sides))) { continue; }
                string detail = overlap.Length > 0 ? overlap + " · " + text.Format("OutputLayoutAnd", sides[0], sides[1])
                    : node.DisplayName + " · " + (node.Node.EndFlags.FirstOrDefault(static flag => flag.IsMismatch) is { } flag
                        ? text.FormatMemoryEndFlag(flag)
                        : (node.Problems is [var problem, ..] ? problem.Value : null) ?? text.Get(node.HasProblem ? "MergeIssueInputError" : "MergeIssueInputWarning"));
                string action = text.Get(overlap.Length > 0 ? "MappingTargetIntersectionAction" : "InputIssueCheckBin");
                string tooltip = string.Join(", ", node.Ranges) + Environment.NewLine + action;
                rows.Add(new(node, detail, tooltip, root.Id == node.Id ? [root.Id] : [root.Id, node.Id]));
            }
        }
        return rows;
    }
}
