using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Verifies local calendar naming independently of the executing computer's time zone.</summary>
public sealed partial class CompositionOutputNameResolverTests
{
    /// <summary>Footer compilation retains the capability pin and rebinds naming to the same captured local instant.</summary>
    [Fact]
    public void FooterCompilationRetainsNamingPublicationAndCapabilityPin()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        ResolvedCapability capability = CreateAdmissionCapability(fixture, CreateRuntimeComposition(fixture),
            CapabilityFingerprint, fixture.Plan.ResolutionToken);
        CompiledComposition composition = capability.CompiledComposition;
        AcceptedOutputNamingInspection inspection = new(capability.Identity.RouteId, composition.CompilationFingerprint,
            fixture.Plan, fixture.Snapshot);
        OutputNamingAdmissionIdentity admission = OutputNamingAdmissionIdentity.Capture(capability, fixture.Snapshot.AuthoringRevision);
        CompositionRunRequest original = new("footer-naming", composition, [CreateInputBinding()],
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template, outputNamingInspection: inspection,
            outputNamingAdmission: admission, resolvedCapability: capability);
        CompositionPlan prefix = composition.Plan;
        CompositionPlan plan = new(ImageInitialization.Blank(prefix.OutputSpaceId, CapacityBytes + 16, 0),
            [.. prefix.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable),
                new AddressSpace(prefix.OutputSpaceId, CapacityBytes + 16, AddressSpaceMutability.Mutable)],
            [.. prefix.OrderedOperations,
                CompositionOperation.AppendVendorFooter("footer", 11, prefix.OutputSpaceId, CapacityBytes, 0, "checksum32", "synthetic footer")]);

        CompositionRunRequest enabled = original.WithVendorFooterCompilation(CompiledComposition.CreateV2RuntimeExecutable(plan, composition.V2Details));
        DateTimeOffset started = new(2026, 7, 28, 23, 59, 59, TimeSpan.FromHours(8));
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal) { [ArtifactBindingId] = fixture.Bytes };
        OutputNameResolution name = CompiledOutputNameResolver.Resolve(enabled, bytes, [fixture.InputSummary], started.ToUniversalTime(), runDateLocal: started);
        CompositionExecutionResult execution = CompositionEngine.Execute(enabled.CompiledComposition.Plan, new CompositionExecutionInput(bytes, started));

        Assert.Equal(CompositionExecutionStatus.Succeeded, execution.Status);
        Assert.Equal("NT51929_FlashCode_D8205T8004_20260728.bin", name.FileName);
        Assert.Equal<byte>([0x20, 0x26, 0x07, 0x28, 0x23, 0x59, 0x59, 0], execution.OutputBytes.Slice(CapacityBytes, 8).ToArray());
        Assert.Equal(CapabilityFingerprint, enabled.CompiledComposition.CapabilityFingerprint);
        Assert.NotEqual(composition.CompilationFingerprint, enabled.CompiledComposition.CompilationFingerprint);
        Assert.Same(fixture.Snapshot, enabled.OutputNamingInspection!.Snapshot);
        Assert.Equal(enabled.CompiledComposition.CompilationFingerprint, enabled.OutputNamingInspection.CompilationFingerprint);
        Assert.Equal(enabled.CompiledComposition.CompilationFingerprint, enabled.OutputNamingAdmission!.CompilationFingerprint);
        Assert.Same(enabled.CompiledComposition, enabled.ResolvedCapability!.CompiledComposition);
    }

    /// <summary>Each run renders the injected local date and retains the captured UTC instant in its report.</summary>
    [Theory]
    [InlineData(8, "2026-07-28T15:59:59Z", "20260728")]
    [InlineData(8, "2026-07-28T16:00:00Z", "20260729")]
    [InlineData(-5, "2026-07-29T04:59:59Z", "20260728")]
    [InlineData(-5, "2026-07-29T05:00:00Z", "20260729")]
    [InlineData(0, "2026-07-28T23:59:59Z", "20260728")]
    [InlineData(0, "2026-07-29T00:00:00Z", "20260729")]
    public async Task LocalCalendarNamesMatchBundleDates(int offsetHours, string timestamp, string expectedDate)
    {
        ArgumentNullException.ThrowIfNull(timestamp);
        DateTimeOffset instant = DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("naming-fixed", TimeSpan.FromHours(offsetHours), "Fixed", "Fixed");
        CompositionRunResult result = await BuildWithLocalCalendarAsync(instant, instant.AddSeconds(2), zone);
        OutputNamingSummary naming = Assert.IsType<OutputNamingSummary>(result.Report.OutputNaming);
        CompositionOutputPreparation preparation = new(new CompositionOutputNamePreview(result.OutputFileName, naming, []), []);

        string folder = CompositionOutputBundleProposer.CreateFolderName(ExperienceIds.StandardMerge, preparation);

        Assert.Equal("NT51929_FlashCode_D8205T8004_" + expectedDate + ".bin", result.OutputFileName);
        Assert.Equal("NT51929_D8205T8004_" + expectedDate, folder);
        Assert.Equal(expectedDate, Assert.Single(naming.Tokens, static token => token.TokenId == "date").Value);
        Assert.Equal("run-date-local", naming.DateSource);
        Assert.Equal(instant, naming.ResolvedAtUtc);
        Assert.Equal(TimeSpan.Zero, naming.ResolvedAtUtc.Offset);
        Assert.Equal(instant, result.Report.StartedAtUtc);
        Assert.Equal(instant.AddSeconds(2), result.Report.CompletedAtUtc);
    }

    /// <summary>One run crossing local midnight keeps its start date for the output and bundle.</summary>
    [Fact]
    public async Task CrossingLocalMidnightReadsOneNamingInstant()
    {
        DateTimeOffset started = new(2026, 7, 28, 15, 59, 59, TimeSpan.Zero);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("naming-midnight", TimeSpan.FromHours(8), "Midnight", "Midnight");
        CompositionRunResult result = await BuildWithLocalCalendarAsync(started, started.AddSeconds(2), zone);
        OutputNamingSummary naming = Assert.IsType<OutputNamingSummary>(result.Report.OutputNaming);
        CompositionOutputPreparation preparation = new(new CompositionOutputNamePreview(result.OutputFileName, naming, []), []);

        string folder = CompositionOutputBundleProposer.CreateFolderName(ExperienceIds.StandardMerge, preparation);

        Assert.Equal("NT51929_FlashCode_D8205T8004_20260728.bin", result.OutputFileName);
        Assert.Equal("NT51929_D8205T8004_20260728", folder);
        Assert.Equal(started, naming.ResolvedAtUtc);
        Assert.Equal(started.AddSeconds(2), result.Report.CompletedAtUtc);
    }

    /// <summary>Calendar dates follow injected daylight rules, including the missing and repeated hours.</summary>
    [Theory]
    [InlineData("2026-03-08T04:30:00Z", "20260307", 23, -5)]
    [InlineData("2026-03-08T06:59:59Z", "20260308", 1, -5)]
    [InlineData("2026-03-08T07:00:00Z", "20260308", 3, -4)]
    [InlineData("2026-03-09T04:30:00Z", "20260309", 0, -4)]
    [InlineData("2026-11-01T05:59:59Z", "20261101", 1, -4)]
    [InlineData("2026-11-01T06:00:00Z", "20261101", 1, -5)]
    public async Task LocalCalendarUsesDaylightRuleAtCapturedInstant(string timestamp, string expectedDate, int expectedHour, int expectedOffset)
    {
        ArgumentNullException.ThrowIfNull(timestamp);
        DateTimeOffset instant = DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);
        TimeZoneInfo zone = DaylightNamingZone();
        FakeClock clock = new([], zone);
        DateTimeOffset local = clock.ToLocalTime(instant);

        CompositionRunResult result = await BuildWithLocalCalendarAsync(instant, instant.AddSeconds(2), zone);

        Assert.Equal(expectedHour, local.Hour);
        Assert.Equal(TimeSpan.FromHours(expectedOffset), local.Offset);
        Assert.Equal("NT51929_FlashCode_D8205T8004_" + expectedDate + ".bin", result.OutputFileName);
        Assert.Equal(instant, result.Report.OutputNaming?.ResolvedAtUtc);
    }

    private static async Task<CompositionRunResult> BuildWithLocalCalendarAsync(
        DateTimeOffset started, DateTimeOffset completed, TimeZoneInfo zone)
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        CompiledComposition composition = CreateRuntimeComposition(fixture);
        AcceptedOutputNamingInspection accepted = new(OutputNamingRouteId, composition.CompilationFingerprint,
            fixture.Plan, fixture.Snapshot);
        RecordingOutputWriter writer = new();
        FakeArtifactReader reader = new(new Dictionary<string, byte[]>
        {
            ["input-artifact"] = fixture.Bytes,
        });
        CompositionRunService service = new(reader, new FakeClock([started, completed], zone), writer);
        CompositionRunRequest request = new("local-calendar-run", composition, [CreateInputBinding()],
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template, outputNamingInspection: accepted,
            outputNamingAdmission: CreateAdmission(composition, fixture));

        CompositionRunResult result = await service.BuildAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(fixture.Bytes, result.OutputBytes.ToArray());
        Assert.Equal(writer.FileName, result.OutputFileName);
        return result;
    }

    private static TimeZoneInfo DaylightNamingZone()
    {
        TimeZoneInfo.TransitionTime spring = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday);
        TimeZoneInfo.TransitionTime autumn = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday);
        TimeZoneInfo.AdjustmentRule rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2020, 1, 1), new DateTime(2030, 12, 31), TimeSpan.FromHours(1), spring, autumn);
        return TimeZoneInfo.CreateCustomTimeZone("naming-daylight", TimeSpan.FromHours(-5), "Daylight test", "Standard", "Daylight", [rule]);
    }

    /// <summary>The renderer accepts the captured local date independently of the UTC start.</summary>
    [Fact]
    public void ExplicitLocalRunDateMatchesOffsetAcrossUtcMidnight()
    {
        InspectionFixture fixture = CreateInspectionFixture(includeDpcmi: true);
        DateTimeOffset local = RunTime.ToOffset(TimeSpan.FromHours(8));

        OutputNameResolution actual = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            NormalFlashCodeOutput().FileNameTemplate, false, fixture.AcceptedInspection, [fixture.InputSummary], RunTime, runDateLocal: local);
        OutputNameResolution current = CompiledOutputNameResolver.ResolveNormal("NT51929", NormalFlashCodeOutput(),
            NormalFlashCodeOutput().FileNameTemplate, false, fixture.AcceptedInspection, [fixture.InputSummary], local);

        Assert.Equal("NT51929_FlashCode_D8205T8004_20260729.bin", actual.FileName);
        Assert.Equal(actual.FileName, current.FileName);
        Assert.Equal(RunTime, current.Summary?.ResolvedAtUtc);
        Assert.Equal("run-date-local", Assert.IsType<OutputNamingSummary>(actual.Summary).DateSource);
    }
}
