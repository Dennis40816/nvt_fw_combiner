using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

internal static partial class RepositoryBoundaryTestSupport
{
    internal static string[] ReadStandardMergeIcIds()
    {
        return ReadPackageRegistrationIcIds("standard-merge");
    }

    internal static string[] ReadCtrlRamPostbuildIcIds()
    {
        string source = ReadPostbuildCatalog();
        return
        [
            .. CtrlRamPostbuildProfileRegex().Matches(source)
                .Cast<Match>()
                .Select(match => $"NT{match.Groups["ic"].Value}")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    internal static string[] ReadAbMergeIcIds()
    {
        return ReadPackageRegistrationIcIds("ab-merge");
    }

    internal static string[] ReadPackageRegistrationIcIds(string workflowId)
    {
        using JsonDocument index = JsonDocument.Parse(
            ReadText("docs/contracts/canonical-capability-policy-v1.json"));
        return
        [
            .. index.RootElement.GetProperty("routes").EnumerateArray()
                .Where(registration => StringComparer.Ordinal.Equals(
                    registration.GetProperty("workflowId").GetString(),
                    workflowId))
                .Select(static registration => registration.GetProperty("icId").GetString()!)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    [GeneratedRegex(@"""icId""\s*:\s*""NT(?<ic>\d{5}(?:[A-Z]{2})?)""")]
    internal static partial Regex CtrlRamPostbuildProfileRegex();

    internal static string ReadText(string relativePath)
    {
        string fullPath = Path.Combine(Root.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllText(fullPath);
    }

    internal static string ReadViewModelPartials()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Presentation.Avalonia",
            "ViewModels");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "MainWindowViewModel*.cs")
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadPresentationSources(params string[] excludedFileNames)
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Presentation.Avalonia");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) ||
                               path.EndsWith(".axaml", StringComparison.Ordinal))
                .Where(path => !excludedFileNames.Contains(Path.GetFileName(path), StringComparer.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadBootstrapSources()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadInfrastructureCompositionSources()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Infrastructure",
            "Composition");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadBootstrapTestSources()
    {
        string directory = Path.Combine(
            Root.FullName,
            "tests",
            "NvtFwCombiner.Bootstrap.Tests");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadProductionSources(string project = "")
    {
        string directory = Path.Combine(Root.FullName, "src", project);
        string binSegment = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        string objSegment = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains(binSegment, StringComparison.OrdinalIgnoreCase))
                .Where(path => !path.Contains(objSegment, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadProjectCode(string project)
    {
        return StripCommentsAndLiterals(ReadProductionSources($"NvtFwCombiner.{project}"));
    }

    internal static string ReadTypeBody(string source, string typeName)
    {
        List<string> bodies = [];
        foreach (Match match in Regex.Matches(source, $@"\b(?:class|record)\s+{Regex.Escape(typeName)}\b"))
        {
            int start = source.IndexOf('{', match.Index);
            int depth = 1;
            int end = start + 1;
            for (; end < source.Length && depth > 0; end++)
            {
                depth += source[end] == '{' ? 1 : source[end] == '}' ? -1 : 0;
            }
            bodies.Add(source[(start + 1)..(end - 1)]);
        }
        Assert.NotEmpty(bodies);
        return string.Join("\n", bodies);
    }

    internal static string ReadNonApplicationProductionSources()
    {
        string directory = Path.Combine(Root.FullName, "src");
        string applicationDirectory = Path.Combine(directory, "NvtFwCombiner.Application") +
            Path.DirectorySeparatorChar;
        string binSegment = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        string objSegment = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.StartsWith(applicationDirectory, StringComparison.OrdinalIgnoreCase))
                .Where(path => !path.Contains(binSegment, StringComparison.OrdinalIgnoreCase))
                .Where(path => !path.Contains(objSegment, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadProfileSources()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Profiles");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadDomainSources()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Domain");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    internal static string ReadShellTextResourcesPartials()
    {
        string directory = Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Presentation.Avalonia",
            "ViewModels");
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "ShellTextResources*.cs")
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    internal static string ReadPostbuildCatalog()
    {
        return ReadText("profiles/ic-targets/documents/nt51950-diffdlm-policies.json");
    }

    internal static string ReadFlashMapCatalogPartials()
    {
        // The build generates the flash maps from these blocks. Other text in the target files does not count.
        string directory = Path.Combine(Root.FullName, "profiles", "ic-targets");
        return string.Join(Environment.NewLine, Directory.EnumerateFiles(directory, "*.yaml")
            .Order(StringComparer.Ordinal)
            .SelectMany(static path => ReadYamlBlocks(path, "map:", "flash-maps:", "flash-map-proof:")));
    }

    /// <summary>The lines indented under each of the keys, without comments.</summary>
    private static IEnumerable<string> ReadYamlBlocks(string path, params string[] keys)
    {
        int? blockIndent = null;
        foreach (string line in File.ReadLines(path))
        {
            string text = line.Split('#')[0].TrimEnd();
            if (text.Length == 0)
            {
                continue;
            }

            int indent = text.Length - text.TrimStart().Length;
            if (indent > blockIndent)
            {
                yield return text;
                continue;
            }

            blockIndent = keys.Contains(text.TrimStart()) ? indent : null;
        }
    }

    internal static (int Line, string[] Cells) FindMarkdownTableRow(string relativePath, string firstCell)
    {
        string[] lines = ReadLines(relativePath);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!IsMarkdownTableLine(lines[i]))
            {
                continue;
            }

            string[] cells = SplitMarkdownTableRow(lines[i]);
            if (cells.Length > 0 && string.Equals(cells[0], firstCell, StringComparison.Ordinal))
            {
                return (i, cells);
            }
        }

        throw new InvalidOperationException($"Could not find markdown row starting with '{firstCell}'.");
    }

    internal static string[] ReadLines(string relativePath)
    {
        string fullPath = Path.Combine(Root.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllLines(fullPath);
    }

    internal static bool IsMarkdownTableLine(string line)
    {
        string trimmed = line.Trim();
        return trimmed.StartsWith('|') && trimmed.EndsWith('|');
    }

    internal static string[] SplitMarkdownTableRow(string line)
    {
        return line.Trim().Trim('|').Split('|', StringSplitOptions.TrimEntries);
    }

    internal static DirectoryInfo LocateRepositoryRoot()
    {
        return new DirectoryInfo(RepositoryPaths.FindRepositoryRoot());
    }

    internal static readonly DirectoryInfo Root = LocateRepositoryRoot();

    internal static void AssertContainsAll(string source, params string[] expected)
    {
        foreach (string value in expected)
        {
            Assert.Contains(value, source, StringComparison.Ordinal);
        }
    }

    internal static void AssertDoesNotContainAny(string source, params string[] forbidden)
    {
        foreach (string value in forbidden)
        {
            Assert.DoesNotContain(value, source, StringComparison.Ordinal);
        }
    }

    internal static void AssertNoProductionText(string token)
    {
        Assert.DoesNotContain(
            Directory.EnumerateFiles(Path.Combine(Root.FullName, "src"), "*.cs", SearchOption.AllDirectories),
            path => File.ReadAllText(path).Contains(token, StringComparison.Ordinal));
    }

    internal static bool HasPathSegment(string path, string segment)
    {
        return path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => string.Equals(part, segment, StringComparison.OrdinalIgnoreCase));
    }

    internal static void AssertStartupStageOrder(string source, params string[] stages)
    {
        int previous = -1;
        foreach (string stage in stages)
        {
            int current = source.IndexOf(stage, StringComparison.Ordinal);
            Assert.True(current > previous, $"Startup stage '{stage}' is missing or out of order.");
            previous = current;
        }
    }
}
