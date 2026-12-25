// Copyright (c) 2026. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.TestSupport;

// Linked into both report comparison consumers; normalization has one implementation.
internal static class DeliveredReportComparison
{
    internal static JsonObject NormalizeDeliveredReport(JsonObject source, ResolvedCapability publication)
    {
        string compilation = publication.CompiledComposition.CompilationFingerprint;
        Assert.Equal(compilation, source["CompilationFingerprint"]!.GetValue<string>());
        Assert.Equal(publication.CapabilityFingerprint, source["Capability"]!["CapabilityFingerprint"]!.GetValue<string>());
        if (source["OutputNaming"]?["Admission"] is JsonObject admission)
        {
            Assert.Equal(compilation, admission["CompilationFingerprint"]!.GetValue<string>());
            Assert.Equal(publication.ResolutionToken.ToString(), admission["ResolutionToken"]!.GetValue<string>());
        }
        return NormalizeDeliveredReport(source);
    }

    internal static JsonObject NormalizeDeliveredReport(JsonObject source)
    {
        JsonObject report = source.DeepClone().AsObject();
        // The run instant and the random nonce differ on every run. The workflow and action prefix must still match.
        string runId = report["RunId"]!.GetValue<string>();
        int nonceStart = runId.LastIndexOf('-');
        int timestampStart = runId.LastIndexOf('-', nonceStart - 1);
        Assert.Matches("^-[0-9A-Fa-f]+$", runId[nonceStart..]);
        report["RunId"] = runId[..timestampStart] + "-<instant>-<nonce>";
        // Each host captures its own run and naming instants.
        NormalizeRecordedString(report, "StartedAtUtc", "<instant>");
        NormalizeRecordedString(report, "CompletedAtUtc", "<instant>");
        // These fingerprints bind distinct firmware sources, not different output semantics.
        NormalizeRecordedString(report, "CompilationFingerprint", "<source>");
        if (report["AbMergeFormat"] is JsonObject format)
        {
            // This is a host-local publication counter, like ResolutionToken, not a configuration identity.
            // AbMergeFormatRuntimeTests checks the exact captured generation and its reload/save transitions.
            long generation = Assert.IsType<JsonValue>(format["ConfigurationGeneration"], exactMatch: false).GetValue<long>();
            Assert.True(generation > 0, "An admitted AB format must name a published configuration generation.");
            // Keep the numeric report schema so the same projection can be reloaded by the UI consumer.
            format["ConfigurationGeneration"] = 1L;
        }
        if (report["Capability"] is JsonObject capability)
        {
            NormalizeRecordedString(capability, "CapabilityFingerprint", "<source>");
        }
        if (report["OutputNaming"] is JsonObject naming)
        {
            NormalizeRecordedString(naming, "ResolvedAtUtc", "<instant>");
            if (naming["Admission"] is JsonObject admission)
            {
                NormalizeRecordedString(admission, "CompilationFingerprint", "<source>");
                NormalizeRecordedString(admission, "ResolutionToken", "<source-publication>");
                // Each host counts its own authoring steps; the GUI takes more steps than the CLI.
                if (admission.ContainsKey("AuthoringRevision")) { admission["AuthoringRevision"] = "<authoring-step>"; }
            }
        }
        // Only the absolute delivery destination differs; keep every delivered name and receipt field.
        if (report["BundleDelivery"] is JsonObject delivery)
        {
            NormalizeRecordedString(delivery, "ResolvedDirectory", "<delivery>");
        }
        foreach (JsonNode? operation in report["Operations"]!.AsArray())
        {
            foreach (JsonNode? value in operation!["ExecutedCommands"]!.AsArray())
            {
                // Expanded staging paths differ per process; preserve executable, argv order and relative names.
                JsonObject command = value!.AsObject();
                string staging = command["WorkingDirectory"]!.GetValue<string>();
                JsonArray arguments = command["Arguments"]!.AsArray();
                for (int index = 0; index < arguments.Count; index++)
                {
                    arguments[index] = arguments[index]!.GetValue<string>().Replace(staging, "<staging>", StringComparison.Ordinal);
                }
                command["WorkingDirectory"] = "<staging>";
            }
        }
        return report;
    }

    internal static void AssertEqual(JsonNode? expected, JsonNode? actual, string path)
    {
        if (expected is JsonObject left && actual is JsonObject right)
        {
            string[] names = [.. left.Select(static pair => pair.Key).Order(StringComparer.Ordinal)];
            Assert.True(names.SequenceEqual(right.Select(static pair => pair.Key).Order(StringComparer.Ordinal), StringComparer.Ordinal),
                $"{path}.$properties: expected={string.Join(", ", names)}; actual={string.Join(", ", right.Select(static pair => pair.Key))}");
            foreach (string name in names)
            {
                AssertEqual(left[name], right[name], path + "." + name);
            }
            return;
        }
        if (expected is JsonArray leftItems && actual is JsonArray rightItems)
        {
            Assert.True(leftItems.Count == rightItems.Count, $"{path}.Count: expected={leftItems.Count}; actual={rightItems.Count}");
            for (int index = 0; index < leftItems.Count; index++)
            {
                AssertEqual(leftItems[index], rightItems[index], FormattableString.Invariant($"{path}[{index}]"));
            }
            return;
        }
        // Report leaves can hold firmware previews, so a failure names only the path.
        Assert.True(JsonNode.DeepEquals(expected, actual), $"{path}: values differ.");
    }

    internal static void AssertDeliveredBundlesEqual(JsonObject expectedReport, JsonObject actualReport)
    {
        AssertEqual(expectedReport["Issues"], actualReport["Issues"], "Report.Issues");
        JsonObject expected = expectedReport["BundleDelivery"]!.DeepClone().AsObject();
        JsonObject actual = actualReport["BundleDelivery"]!.DeepClone().AsObject();
        string left = expected["ResolvedDirectory"]!.GetValue<string>();
        string right = actual["ResolvedDirectory"]!.GetValue<string>();
        // Different host destinations are the only receipt exclusion; file names and hashes stay exact.
        expected["ResolvedDirectory"] = "<delivery>";
        actual["ResolvedDirectory"] = "<delivery>";
        Assert.True(JsonNode.DeepEquals(expected, actual), $"Expected receipt: {expected}\nActual receipt: {actual}");
        string[] files = [.. new DirectoryInfo(left).EnumerateFiles().Select(static file => file.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(files, new DirectoryInfo(right).EnumerateFiles().Select(static file => file.Name).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.EnumerateDirectories(left));
        Assert.Empty(Directory.EnumerateDirectories(right));
        Assert.Equal(files, expected["Artifacts"]!.AsArray()
            .Select(static artifact => artifact!["DeliveredFileName"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(files, name => GoldenAssert.AssertEqualsGolden(File.ReadAllBytes(Path.Combine(left, name)),
            File.ReadAllBytes(Path.Combine(right, name))));
        Assert.All(expected["Artifacts"]!.AsArray(), artifact =>
        {
            JsonObject delivered = artifact!.AsObject();
            byte[] bytes = File.ReadAllBytes(Path.Combine(left, delivered["DeliveredFileName"]!.GetValue<string>()));
            Assert.Equal(bytes.LongLength, delivered["Size"]!.GetValue<long>());
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), delivered["Sha256"]!.GetValue<string>());
        });
    }

    private static void NormalizeRecordedString(JsonObject parent, string property, string replacement)
    {
        // Preserve absent/null fields and reject changed value types instead of masking schema drift.
        if (parent[property] is JsonValue value)
        {
            _ = value.GetValue<string>();
            parent[property] = replacement;
        }
    }
}
