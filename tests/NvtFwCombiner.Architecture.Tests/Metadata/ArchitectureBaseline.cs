using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests.Metadata;

internal sealed record ArchitectureFinding(string Rule, string Project, string Symbol, string Fingerprint,
    int Count, string Owner, string RemovalDate, string Reason);

// Policy belongs to this test suite. Core's syntax-only schema does not validate this measurement.
internal static partial class ArchitectureBaseline
{
    internal const string RelativePath = "eng/code-health/architecture-baseline.json";

    [GeneratedRegex(@"<[^>]+>F[0-9a-fA-F]+__", RegexOptions.CultureInvariant)]
    private static partial Regex FileLocalPrefixRegex();

    [GeneratedRegex(@"<>9__\d|<\d+>__|>[bd]__\d|DisplayClass\d", RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedOrdinalRegex();

    internal static string ReadData(string name)
    {
        return File.ReadAllText(RepositoryPaths.FromRepositoryRoot("eng", "code-health", name));
    }
    internal static ArchitectureFinding Finding(string rule, string project, string symbol, int count, string reason)
    {
        symbol = LogicalSymbol(symbol);
        (string owner, string date) = Proposal(rule, symbol);
        return new(rule, project, symbol, Fingerprint(rule, project, symbol), count, owner, date, reason);
    }
    internal static (string Owner, string Date) Proposal(string rule, string symbol)
    {
        if (rule.StartsWith("A8.", StringComparison.Ordinal) && (symbol.Contains("::OnClosing(", StringComparison.Ordinal) ||
            symbol.Contains("::OnClosed(", StringComparison.Ordinal) || symbol.Contains("::Close(", StringComparison.Ordinal)))
        {
            return ("NFC/N1 window-close session", "2026-10-13");
        }
        if (rule == "A2.ControlViewModels") { return ("NFC/N8c coverage-publication", "2026-12-01"); }
        if (rule == "A2.ServiceViewModels" || symbol.Contains("LocalJsonDocument", StringComparison.Ordinal))
        {
            return ("NFC/N3a window-persistence", "2026-10-26");
        }
        if (rule.StartsWith("A8.", StringComparison.Ordinal) &&
            (symbol.Contains(".App::", StringComparison.Ordinal) || symbol.Contains("ShellPreloadSession::", StringComparison.Ordinal)))
        {
            return ("NFC/N3 lifecycle session", "2026-10-26");
        }
        return (rule == "A2.PresentationRawJson" ? "NFC/report-review session" : "NFC/architecture-debt session", "2026-10-31");
    }
    internal static string Fingerprint(string rule, string project, string symbol)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rule + "\n" + project + "\n" + symbol)));
    }
    internal static string LogicalSymbol(string symbol)
    {
        return FileLocalPrefixRegex().Replace(symbol, "");
    }
    internal static string Key(ArchitectureFinding finding)
    {
        return finding.Rule + "\n" + finding.Project + "\n" + finding.Symbol;
    }
    internal static ImmutableArray<ArchitectureFinding> Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        string[] fields = ["entities", "findings", "limits", "measurementVersion", "schemaVersion", "snapshotCommit"];
        if (!root.EnumerateObject().Select(item => item.Name).Order(StringComparer.Ordinal).SequenceEqual(fields) ||
            root.GetProperty("schemaVersion").GetInt32() != 1 || root.GetProperty("measurementVersion").GetString() != "compiled-metadata-v1" ||
            root.GetProperty("limits").EnumerateObject().Any() || root.GetProperty("entities").GetArrayLength() != 0)
        {
            throw new InvalidDataException("Baseline.Envelope: architecture-baseline");
        }
        string? commit = root.GetProperty("snapshotCommit").GetString();
        if (commit is null || commit.Length != 40 || !commit.All(Uri.IsHexDigit)) { throw new InvalidDataException("Baseline.Envelope: snapshotCommit"); }
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        ImmutableArray<ArchitectureFinding> findings = [.. root.GetProperty("findings").EnumerateArray().Select(item => item.Deserialize<ArchitectureFinding>(options)
            ?? throw new InvalidDataException("Baseline.InvalidFinding: null"))];
        Validate(findings);
        return findings;
    }
    private static void Validate(IEnumerable<ArchitectureFinding> findings)
    {
        HashSet<string> identities = new(StringComparer.Ordinal);
        HashSet<string> fingerprints = new(StringComparer.Ordinal);
        foreach (ArchitectureFinding finding in findings)
        {
            if (!identities.Add(Key(finding)) || !fingerprints.Add(finding.Fingerprint))
            {
                throw new InvalidDataException($"Baseline.AmbiguousIdentity: {finding.Rule} {finding.Symbol}");
            }
            if (string.IsNullOrWhiteSpace(finding.Rule) || string.IsNullOrWhiteSpace(finding.Project) || string.IsNullOrWhiteSpace(finding.Symbol) ||
                finding.Rule is not ("A1.CoreForkFamily" or "A2.ControlViewModels" or "A2.ServiceViewModels" or "A2.ViewModelControls" or "A2.PresentationRawJson" or "A8.StaticMutableState" or "A8.IdentityLifecycleStatic") ||
                finding.Count < 1 || string.IsNullOrWhiteSpace(finding.Owner) || string.IsNullOrWhiteSpace(finding.Reason) || finding.Symbol != LogicalSymbol(finding.Symbol) ||
                !DateOnly.TryParseExact(finding.RemovalDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out _) || finding.Fingerprint != Fingerprint(finding.Rule, finding.Project, finding.Symbol) ||
                GeneratedOrdinalRegex().IsMatch(finding.Symbol))
            {
                throw new InvalidDataException($"Baseline.InvalidFinding: {finding.Rule} {finding.Symbol}");
            }
        }
    }
    internal static void Ratchet(IEnumerable<ArchitectureFinding> current, string baseRef, Func<string, string?> provider)
    {
        if (string.IsNullOrWhiteSpace(baseRef)) { throw new InvalidDataException($"Baseline.MissingBase: {RelativePath} empty base ref"); }
        string json = provider(baseRef) ?? throw new InvalidDataException($"Baseline.MissingBase: {baseRef} {RelativePath}");
        ImmutableArray<ArchitectureFinding> previous = Read(json);
        Validate(current);
        Dictionary<string, ArchitectureFinding> byIdentity = previous.ToDictionary(Key, StringComparer.Ordinal);
        foreach (ArchitectureFinding finding in current)
        {
            if (!byIdentity.TryGetValue(Key(finding), out ArchitectureFinding? old))
            {
                throw new InvalidDataException($"Baseline.NewFinding: {finding.Rule} {finding.Symbol}");
            }
            if (finding.Fingerprint != old.Fingerprint || finding.Count > old.Count)
            {
                throw new InvalidDataException($"Baseline.IncreasedFinding: {finding.Rule} {finding.Symbol}");
            }
        }
    }
    internal static void RequireCurrent(IEnumerable<ArchitectureFinding> measured, string rulePrefix)
    {
        ArchitectureFinding[] actual = [.. measured.OrderBy(Key, StringComparer.Ordinal)];
        string census = Render(actual, new string('0', 40));
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "architecture-" + rulePrefix.TrimEnd('.') + ".findings.json"), census);
        string[] differences;
        try
        {
            IEnumerable<ArchitectureFinding> expected = Read(ReadData("architecture-baseline.json")).Where(item => item.Rule.StartsWith(rulePrefix, StringComparison.Ordinal));
            differences = [.. Differences(actual, expected)];
        }
        catch (InvalidDataException error) { differences = [error.Message]; }
        Assert.True(differences.Length == 0, string.Join("\n", differences) + "\nReady-to-paste finding JSON:\n" +
            Render(actual, new string('0', 40)) + "\nCensus by rule/project:\n" + string.Join("\n", actual.GroupBy(item => (item.Rule, item.Project))
                .Select(group => $"{group.Key.Rule} {group.Key.Project}: {group.Count()} findings, {group.Sum(item => item.Count)} references")));
    }
    internal static IEnumerable<string> Differences(IEnumerable<ArchitectureFinding> measured, IEnumerable<ArchitectureFinding> baseline)
    {
        Validate(measured);
        Validate(baseline);
        Dictionary<string, ArchitectureFinding> actual = measured.ToDictionary(Key, StringComparer.Ordinal);
        Dictionary<string, ArchitectureFinding> expected = baseline.ToDictionary(Key, StringComparer.Ordinal);
        foreach (ArchitectureFinding finding in actual.Values)
        {
            if (!expected.TryGetValue(Key(finding), out ArchitectureFinding? old) || old.Count != finding.Count)
            {
                yield return $"Baseline.Census: {finding.Rule} {finding.Symbol} count {finding.Count}";
            }
        }
        foreach (ArchitectureFinding finding in expected.Values.Where(item => !actual.ContainsKey(Key(item))))
        {
            yield return $"Baseline.StaleFinding: {finding.Rule} {finding.Symbol}";
        }
    }
    internal static string Render(IEnumerable<ArchitectureFinding> findings, string commit)
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        return "{\n  \"schemaVersion\": 1,\n  \"measurementVersion\": \"compiled-metadata-v1\",\n  \"snapshotCommit\": \"" + commit +
            "\",\n  \"limits\": {},\n  \"entities\": [],\n  \"findings\": [\n" + string.Join(",\n", findings.OrderBy(Key, StringComparer.Ordinal)
                .Select(item => "    " + JsonSerializer.Serialize(item, options))) + "\n  ]\n}\n";
    }
    internal static void EqualText(string expected, string actual, string symbol)
    {
        string[] left = expected.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        string[] right = actual.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        for (int index = 0; index < Math.Max(left.Length, right.Length); index++)
        {
            string before = index < left.Length ? left[index] : "<EOF>";
            string after = index < right.Length ? right[index] : "<EOF>";
            Assert.True(before == after, $"Baseline.DataOrder: {symbol}, first differing line {index + 1}\nExpected: {before}\nActual: {after}");
        }
    }
    internal static string? GitBaseline(string baseRef)
    {
        ProcessStartInfo info = new("git")
        {
            WorkingDirectory = RepositoryPaths.FindRepositoryRoot(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("show");
        info.ArgumentList.Add(baseRef + ":" + RelativePath);
        using Process process = Process.Start(info) ?? throw new InvalidDataException($"Baseline.MissingBase: {baseRef}");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        string failure = error.GetAwaiter().GetResult();
        return process.ExitCode == 0 ? output.GetAwaiter().GetResult() : throw new InvalidDataException($"Baseline.MissingBase: {baseRef} {RelativePath}: {failure}");
    }
}
