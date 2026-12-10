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
            IcRuleRouteComparisonFixture.SelectionKey(route, selection)))];

    /// <summary>Gets each selection declaring the unresolved local date.</summary>
    public static TheoryData<string> DateSelections => [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
                route.Workflow.StartsWith("standard-merge", StringComparison.Ordinal) ||
                route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal))
            .SelectMany(route => route.Selections.Select(selection => IcRuleRouteComparisonFixture.SelectionKey(route, selection)))];

    /// <summary>Requires the exact inventory size and disposition of all original naming declarations.</summary>
    [Fact]
    public void EverySelectionHasAnExactNamingConsumerDisposition()
    {
        Assert.Equal(90, fixture.Cases.Keys.Select(static key => key.Split('|')[0]).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(110, fixture.Cases.Count);
        Assert.Equal(71, fixture.Cases.Values.Count(static item => item.Selection.Naming.Tokens.IsEmpty));
        Assert.Equal(14, fixture.Cases.Values.Count(static item => item.Selection.Naming.RuleId == "normal-flashcode-v1"));
        Assert.Equal(15, fixture.Cases.Values.Count(static item => item.Product.V2Details.OutputNamingRequirement.RendererKind ==
            CompiledOutputNameRendererKind.AbCodeV1));
        Assert.Equal(10, fixture.Cases.Values.Count(static item => item.Selection.Plan.Kind == ExperienceIds.GeneralMerge));
    }

    /// <summary>Runs automatic and override naming with one clock and compares every public result leaf.</summary>
    [Theory]
    [MemberData(nameof(Selections))]
    public void SameDateConsumersCompareCompleteResults(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        IcNamingConsumerCase item = fixture.Cases[key];
        ManualTimeProvider clock = ClockAt(new DateTimeOffset(2026, 7, 28, 12, 0, 0, TimeSpan.Zero));
        TimeZoneInfo zone = TestZone();
        IcFileResult<CompiledOutputNamingRequirement> original = IcContractProjector.ProjectNaming(item.Selection, item.Compiled);

        AssertOriginalDisposition(item, original);
        CompareSameDateConsumer(key, item, clock, zone);
    }

    /// <summary>Product and IC names agree when the supplied local calendar has already crossed midnight.</summary>
    [Theory]
    [MemberData(nameof(DateSelections))]
    public void LocalDateConsumersAgreeAcrossUtcDateBoundary(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        IcNamingConsumerCase item = fixture.Cases[key];
        ManualTimeProvider clock = ClockAt(new DateTimeOffset(2026, 7, 28, 20, 0, 0, TimeSpan.Zero));
        TimeZoneInfo zone = TestZone();
        CompiledOutputNamingRequirement naming = ProjectConsumerNaming(item);
        DateTimeOffset instant = clock.GetUtcNow();
        OutputNameResolution product = ResolveDateControl(key, item, naming, instant, TimeZoneInfo.ConvertTime(instant, zone));
        OutputNameTokenValue[] values = LocalTemplateValues(item, product, clock, zone);

        string localName = RenderLocalName(item, values);
        string expectedLocalName = DateNamePin(key);

        Assert.Equal(expectedLocalName, product.FileName);
        Assert.Equal(expectedLocalName, localName);
        Assert.Equal(product.FileName, localName);
        Assert.Equal("20260729", Assert.Single(values, static value => value.TokenId == "date").Summary.Value);
        Assert.Equal("20260729", Assert.Single(product.Summary!.Tokens, static token => token.TokenId == "date").Value);
        Assert.Equal(naming.FileNameTemplate, item.Product.V2Details.OutputNamingRequirement.FileNameTemplate);
        Assert.Equal("run-date-local", Assert.Single(item.Selection.Naming.Tokens, static token => token.Id == "date").Fact);
        output.WriteLine(key + " | EQUAL | product=" + product.FileName + " | IC-local=" + localName);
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

        CompiledOutputNamingRequirement projected = ProjectConsumerNaming(item);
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
        _ = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(result);
    }

    private static CompiledOutputNamingRequirement ProjectConsumerNaming(IcNamingConsumerCase item)
    {
        return Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            IcContractProjector.ProjectNaming(item.Selection, item.Compiled)).Value;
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
