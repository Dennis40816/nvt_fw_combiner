using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>
/// Pins the issue-code strings of src by reading source text, so a code written only as a literal counts like a
/// constant in a <c>*Codes</c> class. The scan keeps every code-shaped literal, including ones that are not issue
/// codes, so that no exclusion rule can hide a code. The snapshot holds values, not places: moving a code, or
/// replacing a literal with an existing constant, leaves it unchanged.
/// </summary>
public sealed partial class IssueCodeSnapshotTests
{
    private const string SnapshotPath = "tests/NvtFwCombiner.Architecture.Tests/IssueCodes.snapshot.txt";
    private const string UiDirectory = "src/NvtFwCombiner.Presentation.Avalonia/";

    /// <summary>
    /// No code string was added, removed or renamed since the reviewed snapshot. A value that stays only in the UI
    /// moves from <c>src</c> to <c>ui-only</c>, so removing its last other use also fails.
    /// </summary>
    [Fact]
    public void CodeStringsMatchTheReviewedSnapshot()
    {
        string[] expected = File.ReadAllLines(Path.Combine(Root.FullName, SnapshotPath));
        string[] actual = ReadRepositoryCodes();
        string[] added = [.. actual.Except(expected, StringComparer.Ordinal)];
        string[] removed = [.. expected.Except(actual, StringComparer.Ordinal)];

        Assert.True(
            added.Length == 0 && removed.Length == 0,
            $"Issue-code strings changed. If intended, edit {SnapshotPath} (ordinal order); list a new value even " +
            $"if it is not an issue code.\nAdded:\n{string.Join('\n', added)}\nRemoved:\n{string.Join('\n', removed)}");
        Assert.Equal(expected, actual);
    }

    /// <summary>The scan reads each way src writes a code and skips comment lines and file names.</summary>
    [Theory]
    [InlineData("internal const string Missing = \"tool.missing\";", "tool.missing")]
    [InlineData("return Refuse(\"AB_TOOL_MISSING\", message);", "AB_TOOL_MISSING")]
    [InlineData("Log($\"{(ready ? \"tool.ready\" : \"tool.missing\")}\");", "tool.missing|tool.ready")]
    [InlineData("new($\"delivery.{delivery.Kind}.failed\")", "delivery.{}.failed")]
    [InlineData("new(\"toolchain-runtime.\" + suffix)", "toolchain-runtime.")]
    [InlineData("class ToolIssueCodes { const string Odd = \"ToolMissing\"; }", "ToolMissing")]
    [InlineData("    /// <c>\"tool.missing\"</c>\nLoad(\"catalog.json\");", "")]
    public void ScanReadsEachWayACodeIsWritten(string source, string expected)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(expected);

        Assert.Equal(
            expected.Split('|', StringSplitOptions.RemoveEmptyEntries),
            ScanLiterals(DropCommentLines(source.Split('\n'))).Order(StringComparer.Ordinal));
    }

    /// <summary>Code enum members are pinned because src writes some of their names into refusals.</summary>
    [Fact]
    public void ScanReadsCodeEnumMembers()
    {
        Assert.Equal(
            ["ToolErrorCode.Missing", "ToolErrorCode.Busy"],
            ScanEnumMembers("enum ToolErrorCode\n{\n    Missing, // old, name\n    [Obsolete] Busy = 4,\n}"));
    }

    private static string[] ReadRepositoryCodes()
    {
        Dictionary<string, bool> usedOutsideUi = new(StringComparer.Ordinal);
        SortedSet<string> lines = new(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(
            Path.Combine(Root.FullName, "src"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root.FullName, path).Replace('\\', '/');
            if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            string source = DropCommentLines(File.ReadLines(path));
            bool outsideUi = !relative.StartsWith(UiDirectory, StringComparison.Ordinal);
            foreach (string value in ScanLiterals(source))
            {
                usedOutsideUi[value] = outsideUi || usedOutsideUi.GetValueOrDefault(value);
            }

            lines.UnionWith(ScanEnumMembers(source).Select(static member => "enum " + member));
        }

        lines.UnionWith(usedOutsideUi.Select(static pair => (pair.Value ? "src " : "ui-only ") + pair.Key));

        // Codes that an IC rule file declares and src emits.
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Root.FullName, "profiles/ic-files/rules"), "*.yaml"))
        {
            lines.UnionWith(DataCode().Matches(File.ReadAllText(path))
                .Select(static match => "data " + match.Groups["value"].Value));
        }

        return [.. lines];
    }

    private static string DropCommentLines(IEnumerable<string> lines)
    {
        return string.Join('\n', lines.Where(static line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
    }

    private static IEnumerable<string> ScanLiterals(string source)
    {
        IEnumerable<string> values = CodeLiteral().Matches(source).Concat(CodePrefix().Matches(source))
            .Select(static match => match.Groups["value"].Value)
            .Concat(CodeTemplate().Matches(source)
                .Select(static match => Hole().Replace(match.Groups["value"].Value, "{}")));
        if (CodeHolder().IsMatch(source))
        {
            // A holder constant counts even if its value does not look like a code.
            values = values.Concat(Constant().Matches(source).Select(static match => match.Groups["value"].Value));
        }

        return values.Where(static value => !FileName().IsMatch(value)).Distinct(StringComparer.Ordinal);
    }

    private static IEnumerable<string> ScanEnumMembers(string source)
    {
        return CodeEnum().Matches(source).SelectMany(static match => EnumNoise().Replace(match.Groups["body"].Value, "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(member => $"{match.Groups["type"].Value}.{member.Split('=')[0].Trim()}"));
    }

    // "area.some-code" or "AREA_SOME_CODE".
    [GeneratedRegex("""
        "(?<value>[a-z][a-z0-9]*(?:-[a-z0-9]+)*(?:\.[a-z0-9]+(?:-[a-z0-9]+)*)+|[A-Z][A-Z0-9]*(?:_[A-Z0-9]+)+)"
        """, RegexOptions.CultureInvariant)]
    private static partial Regex CodeLiteral();

    // The fixed start of a code that is completed at run time, for example "toolchain-runtime.".
    [GeneratedRegex("""
        "(?<value>[a-z][a-z0-9-]*(?:\.[a-z0-9-]+)*\.)"
        """, RegexOptions.CultureInvariant)]
    private static partial Regex CodePrefix();

    // An interpolated code with a hole as one of its later segments, for example $"delivery.{kind}.failed".
    [GeneratedRegex("""
        \$@?"(?<value>[a-z][a-z0-9-]*(?:\.[a-z0-9-]+)*\.\{[^{}"]*\}(?:\.(?:[a-z0-9-]+|\{[^{}"]*\}))*)"
        """, RegexOptions.CultureInvariant)]
    private static partial Regex CodeTemplate();

    [GeneratedRegex(@"\{[^{}]*\}", RegexOptions.CultureInvariant)]
    private static partial Regex Hole();

    [GeneratedRegex(@"\bclass\s+\w*Codes\b", RegexOptions.CultureInvariant)]
    private static partial Regex CodeHolder();

    [GeneratedRegex("""\bconst\s+string\s+\w+\s*=\s*"(?<value>[^"\r\n]*)"\s*;""", RegexOptions.CultureInvariant)]
    private static partial Regex Constant();

    [GeneratedRegex(@"\.(?:json|yaml|yml|exe|dll|bin|txt|tmp)$", RegexOptions.CultureInvariant)]
    private static partial Regex FileName();

    [GeneratedRegex(@"\benum\s+(?<type>\w*(?:Code|RefusalKind))\b[^{]*\{(?<body>[^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex CodeEnum();

    [GeneratedRegex(@"//[^\n]*|\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex EnumNoise();

    [GeneratedRegex(@"\bdiagnostic:\s*""(?<value>[^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex DataCode();
}
