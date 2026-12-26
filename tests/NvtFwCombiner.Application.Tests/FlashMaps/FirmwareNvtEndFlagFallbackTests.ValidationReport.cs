// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.FlashMaps;

public sealed partial class FirmwareNvtEndFlagFallbackTests
{
    /// <summary>Build preserves the complete ordered validation report and commits only accepted images.</summary>
    [Fact]
    public async Task BuildReportsEveryValidationOutcomeInRuleOrder()
    {
        CompiledComposition template = Composition();
        CompiledValidationRequirement prefix = CompiledValidationRequirements.RejectUniformInputRanges("prefix", CompiledValidationSeverity.Warning,
            "input.prefix", "tp-input", [new ByteRange(0, 2)]);
        CompiledValidationRequirement payload = CompiledValidationRequirements.RejectUniformInputRanges("payload", CompiledValidationSeverity.Error,
            "input.payload", "tp-input", [new ByteRange(2, 2)]);
        CompiledValidationRequirement version = CompiledValidationRequirements.FirmwareConfigBackupVersion("version", "output.invalid", "output.mismatch", 0x27, 0);
        CompiledValidationRequirement address = CompiledValidationRequirements.FirmwareConfigBackupExpectedAddress("address", "output.address", 0x3000);
        CompiledValidationRequirement[] rules = [version, prefix, address, payload];

        const string payloadPassed = """{"RuleId":"payload","Stage":"InputLoad","Status":"Passed","Severity":"Error","IssueCode":"input.payload"}""";
        const string prefixPassed = """{"RuleId":"prefix","Stage":"InputLoad","Status":"Passed","Severity":"Warning","IssueCode":"input.prefix"}""";
        const string addressPassed = """{"RuleId":"address","Stage":"FinalOutput","Status":"Passed","Severity":"Warning","IssueCode":"output.address"}""";
        const string versionPassed = """{"RuleId":"version","Stage":"FinalOutput","Status":"Passed","Severity":"Error","IssueCode":"output.mismatch"}""";
        const string addressSkipped = """{"RuleId":"address","Stage":"FinalOutput","Status":"Skipped","Severity":"Warning","IssueCode":"output.address"}""";
        const string versionSkipped = """{"RuleId":"version","Stage":"FinalOutput","Status":"Skipped","Severity":"Error","IssueCode":"output.mismatch"}""";

        byte[] valid = NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker);
        valid[0] = 1;
        valid[2] = 2;
        await CheckAsync(valid, rules, true, payloadPassed, prefixPassed, addressPassed, versionPassed);

        byte[] warning = (byte[])valid.Clone();
        warning[0] = 0;
        CompiledValidationRequirement otherAddress = CompiledValidationRequirements.FirmwareConfigBackupExpectedAddress("address", "output.address", 0x2000);
        await CheckAsync(warning, [version, prefix, otherAddress, payload], true, payloadPassed,
            """{"RuleId":"prefix","Stage":"InputLoad","Status":"Failed","Severity":"Warning","IssueCode":"input.prefix"}""",
            """{"RuleId":"address","Stage":"FinalOutput","Status":"Failed","Severity":"Warning","IssueCode":"output.address"}""",
            versionPassed);

        byte[] invalidOutput = (byte[])valid.Clone();
        invalidOutput[0x3001] = 0;
        await CheckAsync(invalidOutput, rules, false, payloadPassed, prefixPassed, addressPassed,
            """{"RuleId":"version","Stage":"FinalOutput","Status":"Failed","Severity":"Error","IssueCode":"output.invalid"}""");

        byte[] invalidInput = (byte[])valid.Clone();
        invalidInput[2] = 0;
        await CheckAsync(invalidInput, rules, false,
            """{"RuleId":"payload","Stage":"InputLoad","Status":"Failed","Severity":"Error","IssueCode":"input.payload"}""",
            prefixPassed, addressSkipped, versionSkipped);
        await CheckAsync(valid[..^1], rules, false,
            """{"RuleId":"payload","Stage":"InputLoad","Status":"Skipped","Severity":"Error","IssueCode":"input.payload"}""",
            """{"RuleId":"prefix","Stage":"InputLoad","Status":"Skipped","Severity":"Warning","IssueCode":"input.prefix"}""",
            addressSkipped, versionSkipped);

        // The address warning alone must block commitment when the marker was found by fallback.
        await CheckAsync(NvtEndFlagTestData.Image(), [address], false,
            """{"RuleId":"address","Stage":"FinalOutput","Status":"Failed","Severity":"Error","IssueCode":"firmware-config.end-flag-fallback-write-unavailable"}""");

        async Task CheckAsync(byte[] image, CompiledValidationRequirement[] requirements, bool committed, params string[] expected)
        {
            // Auxiliary input lets a bad version complement reach final validation before any TP admission check.
            CompiledComposition composition = CompiledCompositionTestFactory.Create(template.Plan,
                new TestCompiledCompositionIdentity("validation-report", "1.0.0", "NT-SYNTHETIC",
                    ExperienceIds.StandardMerge, ExperienceIds.StandardMerge, CompositionKind.Merge),
                "output.bin", validationRequirements: requirements, nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary,
                resolvedMapOverride: template.V2Details.Provenance.ResolvedMap);
            CompositionRunRequest request = new("validation-report", composition,
                [new InputArtifactBinding("tp-input", "tp-input", "tp", "tp.bin", CompiledInputArtifactClass.Auxiliary)], "output.bin");
            RecordingOutputWriter writer = new();
            CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]> { ["tp"] = image }),
                new StubClock(), writer);

            CompositionRunResult result = Assert.IsType<CompositionRunResult>(
                await service.PreviewOrBuildAsync(request, build: true, TestContext.Current.CancellationToken));

            Assert.Equal(committed, result.Succeeded);
            Assert.Equal(committed, writer.WasCalled);
            Assert.Equal(committed, result.Report.Output.Committed);
            using JsonDocument report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
            Assert.Equal(expected, report.RootElement.GetProperty("Validations").EnumerateArray()
                .Select(static row => JsonSerializer.Serialize(row)));
        }
    }
}
