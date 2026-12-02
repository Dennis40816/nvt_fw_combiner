using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record IcEditorRow(string Label, IReadOnlyList<IcEditorField> Fields, bool IsHeading = false,
    IReadOnlyList<string>? Columns = null);

internal sealed record IcEditorTab(string Label, IReadOnlyList<IcEditorRow> Rows);

internal static class IcEditorTree
{
    internal static IReadOnlyList<IcEditorTab> Tabs(IcFileEditDocument document,
        IReadOnlyDictionary<string, IcEditorField> fields, IcEditorText text)
    {
        return [.. document.Fields.Where(static field => field.Kind == IcFileFieldKind.Group)
            .Select(group => new IcEditorTab(text.Label(group.LabelKey), Rows(group, fields, text)))];
    }

    private static List<IcEditorRow> Rows(IcFileField group,
        IReadOnlyDictionary<string, IcEditorField> fields, IcEditorText text)
    {
        List<IcEditorRow> rows = [];
        Append(group, fields, text, rows, false);
        return rows;
    }

    private static void Append(IcFileField group, IReadOnlyDictionary<string, IcEditorField> fields,
        IcEditorText text, List<IcEditorRow> rows, bool heading)
    {
        if (heading)
        {
            rows.Add(new IcEditorRow(text.Label(group.LabelKey), [], true));
        }
        if (IsTable(group))
        {
            foreach (IcFileField child in group.Children)
            {
                foreach (IcFileField field in child.Children)
                {
                    fields[field.Id].RowLabel = text.Label(child.LabelKey);
                }
            }
            rows.Add(new IcEditorRow(string.Empty, [], true,
                [text.Label(group.LabelKey), .. group.Children[0].Children.Select(field => text.Label(field.LabelKey))]));
            rows.AddRange(group.Children.Select(child => new IcEditorRow(text.Label(child.LabelKey),
                [.. child.Children.Select(field => fields[field.Id])])));
            return;
        }
        foreach (IcFileField child in group.Children)
        {
            if (child.Kind == IcFileFieldKind.Group)
            {
                Append(child, fields, text, rows, true);
            }
            else
            {
                rows.Add(new IcEditorRow(text.Label(child.LabelKey), [fields[child.Id]]));
            }
        }
    }

    private static bool IsTable(IcFileField group)
    {
        if (group.Children.Length == 0 || group.Children.Any(static child =>
                child.Kind != IcFileFieldKind.Group || child.Children.Length == 0 ||
                child.Children.Any(static leaf => leaf.Kind == IcFileFieldKind.Group)))
        {
            return false;
        }
        IEnumerable<string> labels = group.Children[0].Children.Select(static field => field.LabelKey);
        return group.Children.All(child => labels.SequenceEqual(child.Children.Select(static field => field.LabelKey)));
    }

    internal static IEnumerable<IcFileField> Leaves(IEnumerable<IcFileField> fields)
    {
        foreach (IcFileField field in fields)
        {
            if (field.Kind == IcFileFieldKind.Group)
            {
                foreach (IcFileField leaf in Leaves(field.Children))
                {
                    yield return leaf;
                }
            }
            else
            {
                yield return field;
            }
        }
    }
}
