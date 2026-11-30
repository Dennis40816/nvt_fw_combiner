// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares production naming consumers while retaining unresolved projection decisions explicitly.</summary>
public sealed partial class IcNamingConsumerTests(
    IcNamingConsumerFixture fixture, ITestOutputHelper output) : IClassFixture<IcNamingConsumerFixture>
{
    /// <summary>Gets every exact route, binding, layout and plan selection.</summary>
    public static TheoryData<string> Selections => [.. IcRuleRouteComparisonFixture.LoadRoutes().SelectMany(route => route.Selections.Select(selection =>
            IcNamingConsumerFixture.Key(route, selection)))];

    /// <summary>Gets each selection declaring the unresolved local date.</summary>
    public static TheoryData<string> DateSelections => [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
                route.Workflow.StartsWith("standard-merge", StringComparison.Ordinal) ||
                route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal))
            .SelectMany(route => route.Selections.Select(selection => IcNamingConsumerFixture.Key(route, selection)))];

    /// <summary>Requires the exact inventory size and disposition of all original naming declarations.</summary>
    [Fact]
    public void EverySelectionHasAnExactNamingConsumerDisposition()
    {
        Assert.Equal(94, fixture.Cases.Keys.Select(static key => key.Split('|')[0]).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(99, fixture.Cases.Count);
        Assert.Equal(63, fixture.Cases.Values.Count(static item => item.Selection.Naming.Tokens.IsEmpty));
        Assert.Equal(17, fixture.Cases.Values.Count(static item => item.Selection.Naming.RuleId == "normal-flashcode-v1"));
        Assert.Equal(9, fixture.Cases.Values.Count(static item => item.Product.V2Details.OutputNamingRequirement.RendererKind ==
            CompiledOutputNameRendererKind.AbCodeV1));
        Assert.Equal(10, fixture.Cases.Values.Count(static item => item.Selection.Plan.Kind == ExperienceIds.GeneralMerge));
    }

    /// <summary>Runs automatic and override naming with one clock and compares every public result leaf.</summary>
    [Theory]
    [MemberData(nameof(Selections))]
    public void SameDateConsumersCompareCompleteResultsAndRetainProjectionBlockers(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        IcNamingConsumerCase item = fixture.Cases[key];
        ManualTimeProvider clock = ClockAt(new DateTimeOffset(2026, 7, 28, 12, 0, 0, TimeSpan.Zero));
        TimeZoneInfo zone = TestZone();
        IcFileResult<CompiledOutputNamingRequirement> original = IcContractProjector.ProjectNaming(item.Selection, item.Compiled);

        AssertOriginalDisposition(item, original);
        CompareSameDateConsumer(key, item, clock, zone);
    }

    /// <summary>Both exact names remain pinned when the supplied zone has already crossed midnight.</summary>
    [Theory]
    [MemberData(nameof(DateSelections))]
    public void DifferentDatesPinBothNamesWithoutChangingTheProjection(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        IcNamingConsumerCase item = fixture.Cases[key];
        ManualTimeProvider clock = ClockAt(new DateTimeOffset(2026, 7, 28, 20, 0, 0, TimeSpan.Zero));
        TimeZoneInfo zone = TestZone();
        CompiledOutputNamingRequirement naming = CharacterizeSameDateRequirement(item);
        OutputNameResolution product = ResolveDateControl(item, naming, clock.GetUtcNow());
        OutputNameTokenValue[] values = LocalTemplateValues(item, product, clock, zone);

        string localName = RenderLocalName(item, values);
        (string utcName, string expectedLocalName) = DateNamePin(key);

        Assert.Equal(utcName, product.FileName);
        Assert.Equal(expectedLocalName, localName);
        Assert.NotEqual(utcName, localName);
        Assert.Equal("20260729", Assert.Single(values, static value => value.TokenId == "date").Summary.Value);
        Assert.Equal("20260728", Assert.Single(product.Summary!.Tokens, static token => token.TokenId == "date").Value);
        Assert.Equal(naming.FileNameTemplate, item.Product.V2Details.OutputNamingRequirement.FileNameTemplate);
        Assert.Equal("run-date-local", Assert.Single(item.Selection.Naming.Tokens, static token => token.Id == "date").Fact);
        output.WriteLine(key + " | product=" + utcName + " | IC-local=" + localName + " | known difference: local date is unresolved");
    }

    private void CompareSameDateConsumer(string key, IcNamingConsumerCase item, TimeProvider clock, TimeZoneInfo zone)
    {
        DateTimeOffset instant = clock.GetUtcNow();
        Assert.Equal(instant.UtcDateTime.Date, TimeZoneInfo.ConvertTime(instant, zone).Date);
        NamingExecution product = ExecuteConsumer(item, item.Product.V2Details.OutputNamingRequirement, instant);
        if (item.Selection.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            AssertGeneralName(key, item, product.Resolution);
            return;
        }

        // This conditional characterization is NOT an executable projection
        // claim: the original local-date refusal is asserted separately above.
        CompiledOutputNamingRequirement projected = CharacterizeSameDateRequirement(item);
        NamingExecution candidate = ExecuteConsumer(item, projected, instant);
        AssertCompleteConsumerEquality(item.Product.V2Details.OutputNamingRequirement, projected, product, candidate);
        AssertOverrideEquality(product, candidate);
        OutputNameTokenValue[] values = LocalTemplateValues(item, product.Resolution, clock, zone);
        Assert.Equal(product.Resolution.FileName, RenderLocalName(item, values));
        output.WriteLine(key + " | product=" + product.Resolution.FileName + " | IC=" + candidate.Resolution.FileName);
    }

    private static void AssertOriginalDisposition(IcNamingConsumerCase item, IcFileResult<CompiledOutputNamingRequirement> result)
    {
        if (item.Selection.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            IcFileError error = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(result).Error;
            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("OutputNamingRequirement.TokenRequirements[ic].SourceKind", error.Subject);
            return;
        }
        if (item.Selection.Naming.RuleId == "normal-flashcode-v1")
        {
            IcFileError error = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(result).Error;
            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal(IcContractProjector.LocalDatePinPath, error.Subject);
            Assert.Equal(IcContractProjector.LocalDatePinReason, error.RelatedSubject);
            return;
        }
        _ = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(result);
    }

    private static CompiledOutputNamingRequirement CharacterizeSameDateRequirement(IcNamingConsumerCase item)
    {
        IcNaming naming = item.Selection.Naming;
        IcNaming characterization = naming.RuleId == "normal-flashcode-v1"
            ? naming with
            {
                Tokens = [.. naming.Tokens.Select(static token => token.Id == "date"
                ? token with { Fact = "run-date-utc" } : token)]
            }
            : naming;
        return Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(IcContractProjector.ProjectNaming(
            item.Selection with { Naming = characterization }, item.Compiled with { Naming = characterization })).Value;
    }

    private static void AssertCompleteConsumerEquality(CompiledOutputNamingRequirement productNaming,
        CompiledOutputNamingRequirement candidateNaming, NamingExecution product, NamingExecution candidate)
    {
        Assert.Equal(!productNaming.AllowOverride, !candidateNaming.AllowOverride);
        Assert.Equal(productNaming.AllowOverride, candidateNaming.AllowOverride);
        Assert.Equal(productNaming.InvalidCharacterPolicy, candidateNaming.InvalidCharacterPolicy);
        Assert.Null(IcContractStructuralComparer.FirstDifference(productNaming, candidateNaming, "NamingContract"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(product.Resolution, candidate.Resolution, "Resolution"));
        Assert.Null(IcContractStructuralComparer.FirstDifference(product.Preparation, candidate.Preparation, "AcceptedSession"));
    }

    private static ManualTimeProvider ClockAt(DateTimeOffset instant)
    {
        ManualTimeProvider clock = new();
        clock.Advance(instant - DateTimeOffset.UnixEpoch);
        return clock;
    }

    private static TimeZoneInfo TestZone()
    {
        return TimeZoneInfo.CreateCustomTimeZone("naming-test-plus-eight", TimeSpan.FromHours(8), "Test +08", "Test +08");
    }
}
