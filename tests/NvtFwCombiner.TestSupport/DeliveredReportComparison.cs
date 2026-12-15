// Copyright (c) 2026. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;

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
        Assert.True(JsonNode.DeepEquals(expected, actual), $"{path}: expected={expected}; actual={actual}");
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
        Assert.All(files, name => Assert.Equal(File.ReadAllBytes(Path.Combine(left, name)),
            File.ReadAllBytes(Path.Combine(right, name))));
        Assert.All(expected["Artifacts"]!.AsArray(), artifact =>
        {
            JsonObject delivered = artifact!.AsObject();
            byte[] bytes = File.ReadAllBytes(Path.Combine(left, delivered["DeliveredFileName"]!.GetValue<string>()));
            Assert.Equal(bytes.LongLength, delivered["Size"]!.GetValue<long>());
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), delivered["Sha256"]!.GetValue<string>());
        });
    }

    // Projects the V2 (zero-filled blank) report onto the IC report. The IC plan fills the blank image with 0xFF and,
    // since the owner decision of 2026-12-15, copies the DP and then replaces the TP range as two operations; only the
    // NT51951 256k plan keeps the single exclusive step because a whole-file LDC capture would erase DP bytes.
    internal static void ApplyStandardOverlayReport(JsonObject expected, JsonObject actual, byte[] outputBytes)
    {
        if (actual["Operations"]!.AsArray()[0]!["Kind"]!.GetValue<string>() != nameof(CompositionOperationKind.ExclusiveMerge))
        {
            ApplyStandardReplaceReport(expected, actual, outputBytes);
            return;
        }

        const string id = "overlay-selected-inputs";
        const string reason = "Exclusive merge of all selected immutable inputs at their own addresses.";
        JsonArray operations = expected["Operations"]!.AsArray();
        Assert.Equal(2, operations.Count);
        Assert.Equal("copy-dp-container", operations[0]!["OperationId"]!.GetValue<string>());
        Assert.Equal("overlay-tp", operations[1]!["OperationId"]!.GetValue<string>());
        JsonObject operation = operations[0]!.DeepClone().AsObject();
        operation["OperationId"] = id;
        operation["Kind"] = "ExclusiveMerge";
        operation["SourceSpaceId"] = null;
        operation["SourceRange"] = null;
        operation["Reason"] = reason;
        ExclusiveMergeSlot[] slots =
        [
            new("dp-input", "dp-input", new ByteRange(0, outputBytes.Length), new ByteRange(0, outputBytes.Length)),
            new("tp-input", "tp-input", new ByteRange(0xA000, 0x2D000), new ByteRange(0xA000, 0x2D000)),
        ];
        operation["ExclusiveMergeSlots"] = JsonSerializer.SerializeToNode(slots);
        operation["ExclusiveMergeWriteRanges"] = new JsonArray(operation["TargetRange"]!.DeepClone());
        expected["Operations"] = new JsonArray(operation);
        JsonArray mutations = expected["Mutations"]!.AsArray();
        Assert.Equal(2, mutations.Count);
        JsonObject mutation = mutations[0]!.DeepClone().AsObject();
        byte[] blank = new byte[outputBytes.Length];
        Array.Fill(blank, (byte)0xFF);
        mutation["OperationId"] = id;
        mutation["Kind"] = "ExclusiveMerge";
        mutation["Reason"] = reason;
        mutation["ChangedByteCount"] = outputBytes.LongCount(static value => value != 0xFF);
        mutation["BeforeSha256"] = CanonicalSha256.Compute(blank);
        mutation["AfterSha256"] = CanonicalSha256.Compute(outputBytes);
        expected["Mutations"] = new JsonArray(mutation);
        if (expected["ImageInitialization"] is JsonObject initialization)
        {
            Assert.Equal(0, initialization["FillByte"]!.GetValue<int>());
            initialization["FillByte"] = 255;
        }
    }

    private static void ApplyStandardReplaceReport(JsonObject expected, JsonObject actual, byte[] outputBytes)
    {
        JsonArray operations = expected["Operations"]!.AsArray();
        Assert.Equal(["copy-dp-container", "overlay-tp"], operations.Select(static operation => operation!["OperationId"]!.GetValue<string>()));
        Assert.Equal(operations.Select(static operation => operation!["OperationId"]!.GetValue<string>()),
            actual["Operations"]!.AsArray().Select(static operation => operation!["OperationId"]!.GetValue<string>()));
        JsonArray mutations = expected["Mutations"]!.AsArray();
        JsonArray actualMutations = actual["Mutations"]!.AsArray();
        Assert.Equal(2, mutations.Count);
        Assert.Equal(2, actualMutations.Count);
        // Only the DP copy sees the blank image: its before hash and changed-byte count depend on the fill byte.
        JsonObject copy = mutations[0]!.AsObject();
        JsonObject actualCopy = actualMutations[0]!.AsObject();
        byte[] blank = new byte[outputBytes.Length];
        Assert.Equal(CanonicalSha256.Compute(blank), copy["BeforeSha256"]!.GetValue<string>());
        Array.Fill(blank, (byte)0xFF);
        Assert.Equal(CanonicalSha256.Compute(blank), actualCopy["BeforeSha256"]!.GetValue<string>());
        copy["BeforeSha256"] = actualCopy["BeforeSha256"]!.DeepClone();
        // The DP bytes inside the replaced TP range are not in the final output, so bound the count by the
        // bytes outside that range (equal to the DP) plus the range length, for both fills.
        JsonObject range = mutations[1]!["TargetRange"]!.AsObject();
        long start = range["Start"]!.GetValue<long>();
        long length = range["Length"]!.GetValue<long>();
        Assert.Equal(range.ToJsonString(), actualMutations[1]!["TargetRange"]!.ToJsonString());
        foreach ((JsonObject mutation, byte fill) in new[] { (copy, (byte)0), (actualCopy, (byte)0xFF) })
        {
            long outside = outputBytes.Select((value, index) => (value, index))
                .LongCount(item => item.value != fill && (item.index < start || item.index >= start + length));
            long changed = mutation["ChangedByteCount"]!.GetValue<long>();
            Assert.InRange(changed, outside, outside + length);
        }
        copy["ChangedByteCount"] = actualCopy["ChangedByteCount"]!.DeepClone();
        if (expected["ImageInitialization"] is JsonObject initialization)
        {
            Assert.Equal(0, initialization["FillByte"]!.GetValue<int>());
            initialization["FillByte"] = 255;
        }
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
