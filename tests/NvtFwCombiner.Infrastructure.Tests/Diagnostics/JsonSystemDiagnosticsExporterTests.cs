using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Diagnostics;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Tests.Diagnostics;

/// <summary>Protects the local diagnostic export schema and privacy boundary.</summary>
public sealed class JsonSystemDiagnosticsExporterTests
{
    /// <summary>Export is versioned and contains neither the destination nor raw catalog issue messages.</summary>
    [Fact]
    public async Task ExportWritesPrivacyFilteredVersionedJson()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"nfc-diagnostics-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, "private-user-name-diagnostics.json");
        try
        {
            StubCatalog catalog = new();
            SystemInformationService service = new(
                "0.10.3-test",
                catalog,
                new NoReload(),
                new ExternalProcessorEnvironmentLoader(static (_, _) =>
                    throw new NotSupportedException()),
                new StubRuntimeProbe(),
                new StubClock());

            await new JsonSystemDiagnosticsExporter().ExportAsync(
                service.CreateBundle(),
                destination,
                TestContext.Current.CancellationToken);

            string json = await File.ReadAllTextAsync(
                destination,
                TestContext.Current.CancellationToken);
            using var document = JsonDocument.Parse(json);
            Assert.Equal(
                SystemDiagnosticsBundle.CurrentSchemaVersion,
                document.RootElement.GetProperty("schemaVersion").GetString());
            Assert.Equal(
                "ColdStartBlocked",
                document.RootElement.GetProperty("current").GetProperty("catalogState").GetString());
            Assert.DoesNotContain(destination, json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("C:/private/catalog.json", json, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("catalog.source.invalid", json, StringComparison.Ordinal);
            Assert.Contains("activities", json, StringComparison.Ordinal);
            Assert.DoesNotContain("transitions", json, StringComparison.OrdinalIgnoreCase);
            JsonElement activated = document.RootElement.GetProperty("activities").EnumerateArray()
                .Single(entry => entry.GetProperty("code").GetString() == SystemActivityCodes.DiagnosticActivated);

            catalog.Available = true;
            _ = service.Refresh(reloadCatalog: true, TestContext.Current.CancellationToken);
            await new JsonSystemDiagnosticsExporter().ExportAsync(service.CreateBundle(), destination,
                TestContext.Current.CancellationToken);
            using JsonDocument resolvedDocument = JsonDocument.Parse(await File.ReadAllTextAsync(
                destination, TestContext.Current.CancellationToken));
            JsonElement resolved = resolvedDocument.RootElement.GetProperty("activities").EnumerateArray()
                .Single(entry => entry.GetProperty("code").GetString() == SystemActivityCodes.DiagnosticResolved);

            // The old export writes diagnostic: null for resolution; every original cause field must now survive.
            Assert.True(JsonElement.DeepEquals(activated.GetProperty("diagnostic"), resolved.GetProperty("diagnostic")));
            // These schema/activation guards already pass and prohibit new fields or a schema bump.
            Assert.Equal("system-diagnostics-v2", resolvedDocument.RootElement.GetProperty("schemaVersion").GetString());
            Assert.Equal(activated.EnumerateObject().Select(property => property.Name),
                resolved.EnumerateObject().Select(property => property.Name));
            Assert.True(JsonElement.DeepEquals(activated, resolvedDocument.RootElement.GetProperty("activities")
                .EnumerateArray().Single(entry => entry.GetProperty("code").GetString() == SystemActivityCodes.DiagnosticActivated)));
            Assert.Equal("Success", resolved.GetProperty("severity").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class StubCatalog : ICanonicalSupportMatrixQuery
    {
        internal bool Available { get; set; }

        public CanonicalSupportMatrixQueryResult Query()
        {
            return Available
                ? new CanonicalSupportMatrixQueryResult(CanonicalSupportMatrixCatalogState.Current,
                    new CanonicalSupportMatrixSnapshot("test", "1.0", new string('a', 64),
                        new ResolutionToken("catalog:test"), [], new CapabilityCatalogSummary(0, 0, 0)), [])
                : new CanonicalSupportMatrixQueryResult(
                    CanonicalSupportMatrixCatalogState.ColdStartBlocked,
                    matrix: null,
                    [new CapabilityCatalogIssue(
                        "catalog.source.invalid",
                        "C:/private/catalog.json",
                        null)]);
        }
    }

    private sealed class NoReload : ICanonicalCapabilityCatalogReloader
    {
        public void Reload(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private sealed class StubRuntimeProbe : ISystemRuntimeProbe
    {
        public SystemRuntimeFacts Probe()
        {
            return new SystemRuntimeFacts(".NET test", "Windows test", "x64");
        }
    }

    private sealed class StubClock : ISystemClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;

        public DateTimeOffset ToLocalTime(DateTimeOffset instant)
        {
            return instant.ToUniversalTime();
        }
    }
}
