using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Projects the compiled IC plans of every route selection into the committed composition-step report.</summary>
public sealed partial class SupportMatrixChecksReportTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    private static readonly string[] Columns =
        ["IC", "Mode", "Route", "Map", "When", "Order", "Step", "Input", "From", "Target", "To", "Rule", "Conflict", "Source", "Test"];

    /// <summary>Both published formats must equal the current compiled operations byte for byte.</summary>
    [Fact]
    public void CompositionStepsMatchCommittedCsvAndMarkdown()
    {
        TableB report = Report;
        SupportMatrixChecksSnapshots.VerifyOrUpdate("table-b-composition-steps.csv", RenderCsv(report.Rows));
        SupportMatrixChecksSnapshots.VerifyOrUpdate("table-b-composition-steps.md", RenderMarkdown(report.Rows));
        output.WriteLine($"Selections={report.Visited.Length}; " +
            $"routes={report.Rows.Select(static row => row.Fields[2]).Distinct(StringComparer.Ordinal).Count()}; rows={report.Rows.Length}; " +
            $"BLOCKED={report.Rows.Count(static row => row.Fields[6] == "BLOCKED")}");
        foreach (IGrouping<CompositionOperationKind?, StepRow> kind in report.Rows.Where(static row => row.Kind is not null).GroupBy(static row => row.Kind).OrderBy(static group => group.Key))
        {
            output.WriteLine($"{kind.Key}={kind.Count()}");
        }
    }

    /// <summary>A reader can open every file the report names.</summary>
    [Fact]
    public void CompositionStepsNameOnlyCommittedSourceFiles()
    {
        string root = RepositoryPaths.FindRepositoryRoot();
        string[] missing = [.. Report.Rows.Select(static row => row.Fields[13]).Where(static path => path.Length > 0)
            .Distinct(StringComparer.Ordinal).Where(path => !File.Exists(Path.Combine(root, path)))];
        Assert.Empty(missing);
    }

    /// <summary>Rendered row groups preserve every complete selection identity visited by the comparison walk.</summary>
    [Fact]
    public void CompositionStepsPreserveEveryVisitedSelectionIdentity()
    {
        TableB report = Report;
        string[] visited = [.. report.Visited.Select(static selection => selection.Identity).Order(StringComparer.Ordinal)];
        string[] reported = [.. report.Rows.Select(static row => SelectionKey(row.Fields))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Assert.Equal(visited.Length, visited.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(visited, reported);
    }

    /// <summary>Every operation survives projection, including selections sharing the same route and map.</summary>
    [Fact]
    public void CompositionStepsPreserveEveryOperationOfEachSelection()
    {
        TableB report = Report;
        Dictionary<string, int> rowCounts = report.Rows.GroupBy(static row => SelectionKey(row.Fields))
            .ToDictionary(static group => group.Key, static group => group.Count(), StringComparer.Ordinal);

        Assert.All(report.Visited, selection =>
        {
            Assert.True(rowCounts.TryGetValue(selection.Identity, out int actual),
                $"Selection has no report rows: {selection.Identity}");
            Assert.Equal(selection.RowCount, actual);
        });
    }

    /// <summary>An unavailable compiled plan still produces a visible row carrying the refusal reason.</summary>
    [Fact]
    public void UnavailablePlanProducesBlockedRowWithReason()
    {
        string[] fields = ["NT51951", "Standard Merge", "route", "map", "selection=0", "", "", "", "", "", "", "", "", "rules/standard-merge.yaml", ""];
        List<StepRow> rows = [];
        AppendRows(rows, fields, new("BLOCKED", false, "Input length is unavailable."), []);

        StepRow row = Assert.Single(rows);
        Assert.Equal(SelectionKey(fields), SelectionKey(row.Fields));
        Assert.Equal("BLOCKED", row.Fields[6]);
        Assert.Equal("No compiled plan; BLOCKED: Input length is unavailable.", row.Fields[11]);
        Assert.Contains("\"BLOCKED\"", RenderCsv(rows), StringComparison.Ordinal);
        Assert.Contains("Input length is unavailable.", RenderMarkdown(rows), StringComparison.Ordinal);
    }

    /// <summary>Ranges and quoted fact values remain single CSV fields, and both formats use LF.</summary>
    [Fact]
    public void ReportsQuoteCsvFieldsAndEscapeMarkdownCells()
    {
        string[] fields = ["NT51951", "Standard Merge", "route", "map", "selection=0; value=\"a,b\" | when=count < 2",
            "1", "CopyRange: tp", "tp-input", "[0x0,0x2)", "output-image", "[0x0,0x2)", "absolute", "Reject",
            "profiles/ic-files/rules/standard-merge.yaml", ""];
        StepRow[] rows = [new(CompositionOperationKind.CopyRange, fields)];

        string csv = RenderCsv(rows);
        Assert.Equal("\"IC\",\"Mode\",\"Route\",\"Map\",\"When\",\"Order\",\"Step\",\"Input\",\"From\",\"Target\",\"To\",\"Rule\",\"Conflict\",\"Source\",\"Test\"\n" +
            "\"NT51951\",\"Standard Merge\",\"route\",\"map\",\"selection=0; value=\"\"a,b\"\" | when=count < 2\",\"1\",\"CopyRange: tp\"," +
            "\"tp-input\",\"[0x0,0x2)\",\"output-image\",\"[0x0,0x2)\",\"absolute\",\"Reject\",\"profiles/ic-files/rules/standard-merge.yaml\",\"\"\n", csv);

        string markdown = RenderMarkdown(rows);
        Assert.Contains("value=\"a,b\" &#124; when=count &lt; 2", markdown, StringComparison.Ordinal);
        Assert.Contains("[0x0,0x2)", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", markdown, StringComparison.Ordinal);
    }

    private TableB Report => products.GetOrCompile("support-matrix-checks", "table-b", CaptureTableB);

    private TableB CaptureTableB()
    {
        List<(string Identity, int RowCount)> visited = [];
        List<StepRow> rows = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes()
            .OrderBy(static route => route.IcId, StringComparer.Ordinal).ThenBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            CapabilityRouteIdentity identity = products.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId).Identity;
            for (int index = 0; index < route.Selections.Length; index++)
            {
                IcRuleInventorySelection selection = route.Selections[index];
                string facts = string.Join(", ", selection.Facts.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                    .Select(static pair => $"{pair.Key}={pair.Value.Kind}:{JsonSerializer.Serialize(pair.Value.Text)}"));
                string when = FormattableString.Invariant($"selection={index}; file={selection.File}; binding={selection.Binding}; plan={selection.Plan}; facts=[{facts}]");
                string[] fields = [route.IcId, Mode(identity.WorkflowId), route.RouteId, selection.Layout, when,
                    "", "", "", "", "", "", "", "", "", ""];
                string selectionIdentity = SelectionKey(fields);
                IcRuleRouteComparisonTests.IcRuleRouteComparisonResult result;
                IEnumerable<IcStep> steps = [];
                try
                {
                    IcRuleBinding binding = products.Catalog.Ics[selection.File].Bindings[selection.Binding];
                    IcRulePlan rule = products.Catalog.Rules[binding.RuleId].Plans[selection.Plan];
                    fields[13] = SourceFile(rule.Mark.SourcePath);
                    steps = rule.AllSteps;
                    result = new("PASS", true, "IC plan compiled") { Plan = CompilePlan(identity, route, selection) };
                }
                catch (Exception error) when (error is InvalidDataException or InvalidOperationException or
                    ArgumentException or KeyNotFoundException or OverflowException or IcBindingException)
                {
                    result = new("BLOCKED", false, error.Message);
                }

                visited.Add((selectionIdentity, Math.Max(1, result.Plan?.OrderedOperations.Count ?? 0)));
                AppendRows(rows, fields, result, steps);
            }
        }
        return new([.. visited], [.. rows]);
    }

    private static void AppendRows(List<StepRow> rows, string[] selection,
        IcRuleRouteComparisonTests.IcRuleRouteComparisonResult result, IEnumerable<IcStep> steps)
    {
        if (result.Plan is null || result.Plan.OrderedOperations.Count == 0)
        {
            string[] blocked = [.. selection];
            blocked[6] = "BLOCKED";
            blocked[11] = result.Plan is null ? $"No compiled plan; {result.Status}: {result.Detail}" : "Compiled plan has no operations.";
            rows.Add(new(null, blocked));
            return;
        }

        foreach (CompositionOperation operation in result.Plan.OrderedOperations)
        {
            string[] fields = [.. selection];
            IcStep? step = steps.FirstOrDefault(step => (step.Id ?? step.Run) == operation.OperationId);
            if (step is not null)
            {
                fields[4] += " | when=" + FormatWhen(step.When.Conditions);
                fields[13] = SourceFile(step.Mark.SourcePath);
            }
            fields[5] = operation.Sequence.ToString(CultureInfo.InvariantCulture);
            // Keep the descriptive source-label suffix after the current primitive name.
            fields[6] = operation.Kind + ": " + operation.OperationId[(operation.OperationId.IndexOf('-', StringComparison.Ordinal) + 1)..];
            fields[7] = operation.SourceSpaceId ?? "";
            fields[8] = operation.SourceRange?.ToString() ?? "";
            fields[9] = operation.TargetSpaceId;
            fields[10] = operation.TargetRange.ToString();
            fields[11] = operation.Kind switch
            {
                CompositionOperationKind.CopyRange => "absolute",
                CompositionOperationKind.ReplaceRange => "replace",
                CompositionOperationKind.ExclusiveMerge => "exclusive",
                CompositionOperationKind.FillRange or CompositionOperationKind.PatchScalar or
                    CompositionOperationKind.RunExternalProcessor or CompositionOperationKind.TransformScalar or
                    CompositionOperationKind.AppendVendorFooter => operation.Kind.ToString(),
                _ => operation.Kind.ToString(),
            };
            fields[12] = operation.OverlapPolicy.ToString();
            rows.Add(new(operation.Kind, fields));
        }
    }

    /// <summary>The committed file a rule or step comes from. A build writes some rule files from target files.</summary>
    private static string SourceFile(string? path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string root = RepositoryPaths.FindRepositoryRoot();
        string authored = "profiles/ic-files/" + path;
        if (File.Exists(Path.Combine(root, authored)))
        {
            return authored;
        }

        // A built rules/<workflow>.<family>.yaml: a target names the whole file, or lists the family IC.
        // A file that two targets name is reported under the first of them.
        string stem = Path.GetFileNameWithoutExtension(path);
        string[] targets = [.. Directory.GetFiles(Path.Combine(root, "profiles", "ic-targets"), "*.target.yaml")
            .Select(static file => Path.GetFileName(file)[..^".target.yaml".Length]).Order(StringComparer.Ordinal)];
        string target = targets.FirstOrDefault(name => TargetLine(root, name + ".compat.yaml", "rule-files:")
                .Contains(stem, StringComparison.Ordinal)) ??
            targets.Single(name => TargetLine(root, name + ".target.yaml", "ics:")
                .Split(['[', ',', ']', ' '], StringSplitOptions.RemoveEmptyEntries)
                .Contains(stem.Split('.')[^1].ToUpperInvariant(), StringComparer.Ordinal));
        return $"profiles/ic-targets/{target}.target.yaml";
    }

    private static string TargetLine(string root, string file, string key)
    {
        return File.ReadLines(Path.Combine(root, "profiles", "ic-targets", file))
            .FirstOrDefault(line => line.StartsWith(key, StringComparison.Ordinal)) ?? "";
    }

    private static string SelectionKey(string[] fields)
    {
        return JsonSerializer.Serialize(new[] { fields[2], fields[3], fields[4].Split(" | when=", StringSplitOptions.None)[0] });
    }

    private static string Mode(string workflow)
    {
        return workflow switch
        {
            ExperienceIds.StandardMerge => "Standard Merge",
            ExperienceIds.AbMerge => "AB Merge",
            ExperienceIds.GeneralMerge => "Customized Merge",
            ExperienceIds.CtrlRamReplace => "CtrlRAM Replace",
            _ => workflow,
        };
    }

    private static string FormatWhen(ImmutableArray<WhenCondition<IcFactValue>> conditions)
    {
        return conditions.IsEmpty ? "always" : string.Join(" and ", conditions.Select(FormatCondition));
    }

    private static string FormatCondition(WhenCondition<IcFactValue> condition)
    {
        return condition switch
        {
            WhenCondition<IcFactValue>.Present item => item.FactId + " present",
            WhenCondition<IcFactValue>.Absent item => item.FactId + " absent",
            WhenCondition<IcFactValue>.EqualTo item => $"{item.FactId} = {item.Expected.Kind}:{JsonSerializer.Serialize(item.Expected.Text)}",
            WhenCondition<IcFactValue>.AtLeast item => $"{item.FactId} >= {item.Minimum.Text}",
            WhenCondition<IcFactValue>.AtMost item => $"{item.FactId} <= {item.Maximum.Text}",
            WhenCondition<IcFactValue>.Below item => $"{item.FactId} < {item.Maximum.Text}",
            WhenCondition<IcFactValue>.Interval item => $"{item.FactId} in [{item.MinimumInclusive.Text}, {item.MaximumExclusive.Text})",
            WhenCondition<IcFactValue>.All item => "(" + FormatWhen(item.Conditions) + ")",
            _ => throw new InvalidOperationException($"Unknown condition {condition.GetType().Name}."),
        };
    }

    private static string RenderCsv(IEnumerable<StepRow> rows)
    {
        StringBuilder csv = new();
        Append(Columns);
        foreach (StepRow row in rows)
        {
            Append(row.Fields);
        }
        return csv.ToString();

        void Append(string[] fields)
        {
            _ = csv.AppendJoin(',', fields.Select(static field => "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"")).Append('\n');
        }
    }

    private static string RenderMarkdown(IEnumerable<StepRow> rows)
    {
        StringBuilder markdown = new("# Table B: composition steps\n\n" +
            "The full machine-readable table is [table-b-composition-steps.csv](table-b-composition-steps.csv). " +
            "This reading view contains the same rows, grouped by IC and route.\n\n" +
            "Generated from the compiled plans of the canonical route comparison selections. " +
            "Ranges use half-open byte intervals. Each When cell retains the complete selection identity and declared step condition. " +
            "Runtime mapping rows describe the comparison inputs, not every possible user mapping. " +
            "Step labels contain the operation kind and source-label suffix. Conditions are displayed without expanding unselected branches. " +
            "Conflict records the current overlap policy; Test is reserved for the later evidence index.\n\n" +
            "Update with NFC_UPDATE_CHECK_TABLES=1 and the SupportMatrixChecksReportTests filter, then unset it and rerun.\n");
        foreach (IGrouping<string, StepRow> ic in rows.GroupBy(static row => row.Fields[0]))
        {
            _ = markdown.Append("\n## ").Append(ic.Key).Append('\n');
            foreach (IGrouping<string, StepRow> route in ic.GroupBy(static row => row.Fields[2]))
            {
                _ = markdown.Append("\n### ").Append(route.Key).Append("\n\n");
                Append(Columns);
                Append([.. Columns.Select(static _ => "---")]);
                foreach (StepRow row in route)
                {
                    Append(row.Fields);
                }
            }
        }
        return markdown.ToString();

        void Append(string[] fields)
        {
            _ = markdown.Append("| ").AppendJoin(" | ", fields.Select(static field => field
                .Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal).Replace("|", "&#124;", StringComparison.Ordinal)))
                .Append(" |\n");
        }
    }

    private sealed record StepRow(CompositionOperationKind? Kind, string[] Fields);
    private sealed record TableB(ImmutableArray<(string Identity, int RowCount)> Visited, ImmutableArray<StepRow> Rows);
}
