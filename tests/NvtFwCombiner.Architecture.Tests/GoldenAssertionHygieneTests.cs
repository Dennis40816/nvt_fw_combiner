// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>A failing firmware comparison must not print firmware: this repository and its CI logs are public.</summary>
public sealed partial class GoldenAssertionHygieneTests
{
    /// <summary>No fixture-loading test compares bytes or dumps a report through xUnit.</summary>
    [Fact]
    public void TestsThatLoadFirmwareFixturesDoNotPrintFirmwareOnFailure()
    {
        Assert.Matches(PrintsFirmware(), "Assert.Equal(expected, result.OutputBytes.ToArray());");
        Assert.Matches(PrintsFirmware(), "Assert.Equal(File.ReadAllBytes(path), actual);");
        Assert.Matches(PrintsFirmware(), "Assert.Equal(expected.AsSpan(0, 4).ToArray(),\n actual);");
        Assert.Matches(PrintsFirmware(), "Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(4, result.OutputBytes.Length);");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(stamp, FileStamp.FromBytes(File.ReadAllBytes(path)));");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(9, Count(a.AsSpan(0, 4), b.AsSpan(0, 4)));");
        Assert.Matches(PrintsFirmware(), "Assert.Equal<byte>(expected, actual);");
        Assert.True(ComparesByteArrayVariables("byte[] expected = Read();\nAssert.Equal(expected, actual);"));
        Assert.True(ComparesByteArrayVariables("byte[] actual = Read();\nAssert.Equal(Load(path), actual);"));
        Assert.False(ComparesByteArrayVariables("byte[] data = Read();\nAssert.Equal(data.Length, Count(data));"));

        Assert.Matches(LoadsFirmwareFixtures(), "CanonicalFormalRouteRuntimeFixtureCatalog.Create()");
        Assert.Matches(LoadsFirmwareFixtures(), "File.ReadAllBytes(RepositoryPaths.FromTestData(name))");
        Assert.Matches(LoadsFirmwareFixtures(), "Path.Combine(root, \"testdata\", name)");
        Assert.Matches(LoadsFirmwareFixtures(), "Path.Combine(root, \"testdata/golden\")");
        Assert.Equal(
            ["tests/P/Base.cs", "tests/P/Caller.cs", "tests/P/Derived.cs", "tests/P/Import.cs", "tests/P/Part.cs"],
            FilesThatLoadFirmwareFixtures(new Dictionary<string, string>
            {
                ["tests/P/Base.cs"] = "class Host\n{\n    private static byte[] Read() => CanonicalGoldenTestData.Load();\n" +
                    "    internal static byte[] Twice() => Read();\n}",
                ["tests/P/Part.cs"] = "partial class Host\n{\n    void Run() => Read();\n}",
                ["tests/P/Derived.cs"] = "class Derived : Host\n{\n    void Run() => Twice();\n}",
                ["tests/P/Caller.cs"] = "class Caller\n{\n    void Run() => Host.Twice();\n}",
                ["tests/P/Import.cs"] = "using static N.Host;\nclass Import\n{\n    void Run() => Twice();\n}",
                ["tests/P/Other.cs"] = "class Other\n{\n    void Run() => Read();\n}",
                ["tests/P/Unused.cs"] = "partial class Host\n{\n    void Skip() => Count();\n}",
                ["tests/Q/Caller.cs"] = "class Caller\n{\n    void Run() => Host.Twice();\n}",
            }).Order(StringComparer.Ordinal));

        string root = RepositoryPaths.FindRepositoryRoot();
        Dictionary<string, string> sources = Directory
            .EnumerateFiles(Path.Combine(root, "tests"), "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(static path => !path.Split('/').Any(static part => part is "bin" or "obj") &&
                !path.EndsWith("/GoldenAssertionHygieneTests.cs", StringComparison.Ordinal))
            .ToDictionary(static path => path, path => File.ReadAllText(Path.Combine(root, path)));
        string[] violations =
        [
            .. FilesThatLoadFirmwareFixtures(sources)
                .Where(path => PrintsFirmware().IsMatch(sources[path]) || ComparesByteArrayVariables(sources[path]))
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            violations.Length == 0,
            "Use GoldenAssert (bytes) or CompositionExecutionTestSupport.FormatIssues (reports) in:\n" +
            string.Join('\n', violations));
    }

    // A file loads fixtures when it names a fixture source, or when it uses a helper of its own project that does:
    // from another part of a partial class, from a derived or importing class, or as Type.Helper.
    private static HashSet<string> FilesThatLoadFirmwareFixtures(IReadOnlyDictionary<string, string> sources)
    {
        HashSet<string> loading = new(StringComparer.Ordinal);
        foreach (IGrouping<string, KeyValuePair<string, string>> project in
            sources.GroupBy(static file => file.Key.Split('/')[1], StringComparer.Ordinal))
        {
            ILookup<string, string> bases = project.SelectMany(static file => DerivedTypes().Matches(file.Value))
                .ToLookup(static match => match.Groups["name"].Value, static match => match.Groups["base"].Value);
            Dictionary<string, HashSet<string>> scopes = project.ToDictionary(
                static file => file.Key, file => TypesInScope(file.Value, bases));
            (string Helper, string Body, HashSet<string> Uses)[] members =
                [.. project.SelectMany(file => Members(file.Value, scopes[file.Key]))];
            HashSet<string> helpers = new(
                members.Where(static member => LoadsFirmwareFixtures().IsMatch(member.Body))
                    .Select(static member => member.Helper),
                StringComparer.Ordinal);
            int known;
            do
            {
                known = helpers.Count;
                helpers.UnionWith(members.Where(member => member.Uses.Overlaps(helpers))
                    .Select(static member => member.Helper));
            }
            while (helpers.Count > known);

            loading.UnionWith(project
                .Where(file => file.Key.StartsWith("tests/NvtFwCombiner.TestSupport/", StringComparison.Ordinal) ||
                    LoadsFirmwareFixtures().IsMatch(file.Value) ||
                    Uses(file.Value, scopes[file.Key]).Overlaps(helpers))
                .Select(static file => file.Key));
        }

        return loading;
    }

    // The types whose members the file can name without a qualifier.
    private static HashSet<string> TypesInScope(string source, ILookup<string, string> bases)
    {
        HashSet<string> types = new(
            TypesNamed().Matches(source).Select(static match => match.Groups["name"].Value), StringComparer.Ordinal);
        Queue<string> pending = new(types);
        while (pending.TryDequeue(out string? type))
        {
            foreach (string parent in bases[type].Where(types.Add))
            {
                pending.Enqueue(parent);
            }
        }

        return types;
    }

    // Each member of a top-level type, from its declaration to the next one.
    private static IEnumerable<(string Helper, string Body, HashSet<string> Uses)> Members(
        string source, HashSet<string> scope)
    {
        Match[] types = [.. TopLevelTypes().Matches(source).Cast<Match>()];
        Match[] members = [.. MemberDeclarations().Matches(source).Cast<Match>()];
        for (int index = 0; index < members.Length; index++)
        {
            int start = members[index].Index;
            Match? owner = types.LastOrDefault(type => type.Index < start);
            if (owner is not null)
            {
                string body = source[start..(index + 1 < members.Length ? members[index + 1].Index : source.Length)];
                yield return ($"{owner.Groups["name"].Value}.{members[index].Groups["name"].Value}", body,
                    Uses(body, scope));
            }
        }
    }

    // Every "Type.Member" the text may refer to.
    private static HashSet<string> Uses(string text, HashSet<string> scope)
    {
        return new(
            References().Matches(text).SelectMany(match => match.Groups["owner"].Success
                ? [$"{match.Groups["owner"].Value}.{match.Groups["name"].Value}"]
                : scope.Select(type => $"{type}.{match.Groups["name"].Value}")),
            StringComparer.Ordinal);
    }

    // Byte arrays held in variables print their content too. The text carries no types, so this takes the byte[]
    // declarations of the same file and looks for one of those names as an argument of Assert.Equal or NotEqual.
    private static bool ComparesByteArrayVariables(string source)
    {
        string[] names =
        [
            .. DeclaredByteArrays().Matches(source)
                .Select(static match => match.Groups["name"].Value)
                .Distinct(StringComparer.Ordinal),
        ];
        if (names.Length == 0)
        {
            return false;
        }

        string name = $@"\s*(?:{string.Join('|', names)})\s*";
        return Regex.IsMatch(source,
            @"Assert\.(?:Equal|NotEqual)\((?:" + name + "," +
            @"|(?:[^();]|\((?<depth>)|\)(?<-depth>))*?(?(depth)(?!))," + name + @"(?:,|\)\s*;))");
    }

    [GeneratedRegex(@"\bbyte\[\]\??\s+(?<name>\w+)\b(?!\s*[(<])")]
    private static partial Regex DeclaredByteArrays();

    [GeneratedRegex(
        """
        CanonicalGoldenTestData|ConfidentialReferenceTestData|GoldenTestSupport|StandardMergeGoldenManifest
        |CanonicalFormalRouteRuntimeFixtureCatalog|\bFromTestData\(|"testdata"|testdata/golden
        """,
        RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex LoadsFirmwareFixtures();

    [GeneratedRegex(@"\b(?:record\s+struct|class|record)\s+(?<name>\w+)|\busing\s+static\s+[\w.]*?(?<name>\w+);")]
    private static partial Regex TypesNamed();

    [GeneratedRegex(@"\b(?:class|record)\s+(?<name>\w+)(?:<[^>]*>)?(?:\([^)]*\))?\s*:\s*(?<base>\w+)")]
    private static partial Regex DerivedTypes();

    [GeneratedRegex(@"^(?:\S[^\n]*?)?\b(?:record\s+struct|class|record)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelTypes();

    [GeneratedRegex(
        @"^    (?:private|internal|protected|public)\b[^\n=]*?\b(?!static\b|readonly\b|async\b)(?<name>\w+)\s*(?:\(|=>|=[^=]|\r?$)",
        RegexOptions.Multiline)]
    private static partial Regex MemberDeclarations();

    [GeneratedRegex(@"(?:\b(?<owner>\w+)\.)?\b(?<name>\w+)\b")]
    private static partial Regex References();

    // Either a byte expression that is itself an argument of Assert.Equal or NotEqual (the balancing group rejects
    // one nested in another call), or a report, with its byte previews, used as an assertion message.
    [GeneratedRegex(
        """
        Assert\.(?:Equal|NotEqual)\((?:[^();]|\((?<depth>)|\)(?<-depth>))*?(?(depth)(?!))
        (?:ReadAllBytes\((?:[^()]|\([^()]*\))*\)
          |OutputBytes(?:\.Span)?(?:\[[^\]]*\])?(?:\.ToArray\(\))?
          |\.(?:AsSpan|Slice)\((?:[^()]|\([^()]*\))*\)(?:\.ToArray\(\))?)
        \s*(?:,|\)\s*;)
        |Assert\.(?:Equal|NotEqual)<byte>\(
        |Assert\.(?:True|False)\([^;]*?(?:CompositionRunReportJson\.Serialize\(|LoadedReportJson\b)
        """,
        RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PrintsFirmware();
}
