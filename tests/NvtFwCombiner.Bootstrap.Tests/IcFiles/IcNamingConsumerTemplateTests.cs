// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcNamingConsumerTests
{
    private sealed record TemplateObservation(string? Name, OutputNamingTokenSummary[] Tokens, string? ErrorType, string? Error);

    /// <summary>Clock instants are atomic full values, so summary comparisons neither recurse nor miss a changed instant.</summary>
    [Fact]
    public void ConsumerComparisonTreatsClockInstantsAsAtomicValues()
    {
        DateTimeOffset first = new(2026, 7, 28, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset second = first.AddDays(1);

        PlanDifference? equal = IcContractStructuralComparer.FirstDifference(first, first, "Consumer.ResolvedAtUtc");
        PlanDifference? changed = IcContractStructuralComparer.FirstDifference(first, second, "Consumer.ResolvedAtUtc");

        Assert.Null(equal);
        Assert.Equal("Consumer.ResolvedAtUtc", Assert.IsType<PlanDifference>(changed).Path);
    }

    /// <summary>The consumer comparison detects changed text, an absent field and a field supplied for another bank.</summary>
    [Theory]
    [InlineData("template")]
    [InlineData("missing-value")]
    [InlineData("missing-token")]
    [InlineData("wrong-bank")]
    public void ConsumerComparisonFindsEachNegativeControl(string mutation)
    {
        const string Template = CompiledOutputNamingRequirement.AbCodeV1Template;
        OutputNameTokenValue[] tokens = BankControlTokens();
        TemplateObservation product = ObserveTemplate(Template, tokens);
        string candidateTemplate = mutation == "template" ? "changed-" + Template : Template;
        OutputNameTokenValue[] candidateTokens = mutation switch
        {
            "template" => tokens,
            "missing-value" => [.. tokens.Select(static token => token.TokenId == "dp-a"
                ? token with { Value = null, MissingValue = "Dxxxx" } : token)],
            "missing-token" => [.. tokens.Where(static token => token.TokenId != "dp-a")],
            "wrong-bank" => [.. tokens.Select(static token => token.TokenId == "dp-a" ? token with { BankId = "c" } : token)],
            _ => throw new ArgumentException("Unknown negative control.", nameof(mutation)),
        };

        TemplateObservation candidate = ObserveTemplate(candidateTemplate, candidateTokens);
        PlanDifference? difference = IcContractStructuralComparer.FirstDifference(product, candidate, "Consumer");

        Assert.Equal("NT51929_FlashCode_A_D8205T8004_B_D9306T9105_20260728.bin", product.Name);
        Assert.Null(product.Error);
        Assert.NotNull(difference);
        AssertNegativeControl(mutation, candidate);
    }

    /// <summary>Both banks may be present yet swapping their values must still change the complete name.</summary>
    [Fact]
    public void ConsumerComparisonDetectsSwappedBanksWithAllTokensPresent()
    {
        OutputNameTokenValue[] tokens = BankControlTokens();
        OutputNameTokenValue[] swapped = [.. tokens.Select(static token => token.BankId switch
        {
            "a" => token with { BankId = "b" },
            "b" => token with { BankId = "a" },
            _ => token,
        })];

        TemplateObservation product = ObserveTemplate(CompiledOutputNamingRequirement.AbCodeV1Template, tokens);
        TemplateObservation candidate = ObserveTemplate(CompiledOutputNamingRequirement.AbCodeV1Template, swapped);

        Assert.Equal("NT51929_FlashCode_A_D8205T8004_B_D9306T9105_20260728.bin", product.Name);
        Assert.Equal("NT51929_FlashCode_A_D9306T9105_B_D8205T8004_20260728.bin", candidate.Name);
        Assert.Null(candidate.Error);
        Assert.NotNull(IcContractStructuralComparer.FirstDifference(product, candidate, "Consumer"));
    }

    private static void AssertNegativeControl(string mutation, TemplateObservation candidate)
    {
        if (mutation == "template")
        {
            Assert.Equal("changed-NT51929_FlashCode_A_D8205T8004_B_D9306T9105_20260728.bin", candidate.Name);
            Assert.Null(candidate.Error);
            return;
        }
        if (mutation == "missing-value")
        {
            Assert.Equal("NT51929_FlashCode_A_DxxxxT8004_B_D9306T9105_20260728.bin", candidate.Name);
            Assert.False(Assert.Single(candidate.Tokens, static token => token.TokenId == "dp-a").IsKnown);
            Assert.Null(candidate.Error);
            return;
        }
        Assert.Null(candidate.Name);
        Assert.Equal(typeof(ArgumentException).FullName, candidate.ErrorType);
        Assert.StartsWith("Output template tokens require one supplied field value.", Assert.IsType<string>(candidate.Error), StringComparison.Ordinal);
    }

    private static TemplateObservation ObserveTemplate(string template, OutputNameTokenValue[] tokens)
    {
        try
        {
            return new TemplateObservation(CompiledOutputNameResolver.ResolveTemplate(template, tokens),
                [.. tokens.Select(static token => token.Summary)], null, null);
        }
        catch (ArgumentException error)
        {
            return new TemplateObservation(null, [.. tokens.Select(static token => token.Summary)], error.GetType().FullName, error.Message);
        }
    }

    private static OutputNameTokenValue[] BankControlTokens()
    {
        return
        [
            OutputNameTokenValue.ForIc("NT51929", numberOnly: true),
            new("dp", "D8205", "dp-ab-input", ConsumerFingerprint, "synthetic-field", BankId: "a"),
            new("tp", "T8004", "tp-a-input", ConsumerFingerprint, "synthetic-field", BankId: "a"),
            new("dp", "D9306", "dp-ab-input", ConsumerFingerprint, "synthetic-field", BankId: "b"),
            new("tp", "T9105", "tp-b-input", ConsumerFingerprint, "synthetic-field", BankId: "b"),
            OutputNameTokenValue.ForDate(new DateTimeOffset(2026, 7, 28, 12, 0, 0, TimeSpan.Zero)),
        ];
    }

    private static OutputNameTokenValue[] LocalTemplateValues(IcNamingConsumerCase item, OutputNameResolution product,
        TimeProvider clock, TimeZoneInfo zone)
    {
        return [.. item.Selection.Naming.Tokens.Select(token =>
        {
            OutputNamingTokenSummary source = Assert.Single(product.Summary!.Tokens, candidate => candidate.TokenId == token.Id);
            string value = token.Fact == "run-date-local"
                ? TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).ToString("yyyyMMdd", CultureInfo.InvariantCulture) : source.Value;
            return new OutputNameTokenValue(token.Id, value, source.SourceAddressSpaceId,
                source.AcceptedSnapshotSha256, source.ParserId);
        })];
    }

    private void AssertGeneralName(string key, IcNamingConsumerCase item, OutputNameResolution product)
    {
        string ic = item.Product.V2Details.Provenance.Context.MemberId;
        string expected = GeneralNamePins()[ic];
        IcNamingToken declaration = Assert.Single(item.Selection.Naming.Tokens);
        Assert.Equal("ic", declaration.Id);
        Assert.Equal("compiled-ic", declaration.Fact);
        Assert.Equal("lowercase", declaration.Formatter);
        OutputNameTokenValue value = OutputNameTokenValue.ForIc(ic) with { Value = ic.ToLowerInvariant() };

        string candidate = CompiledOutputNameResolver.ResolveTemplate(item.Selection.Naming.Template, [value]);

        Assert.Equal(expected, product.FileName);
        Assert.Equal(expected, candidate);
        Assert.Null(product.Summary);
        Assert.Empty(product.Issues);
        Assert.Empty(item.Product.V2Details.OutputNamingRequirement.TokenRequirements);
        Assert.Equal(item.Product.V2Details.OutputNamingRequirement.AllowOverride, !item.Selection.Naming.Locked);
        output.WriteLine(key + " | EQUAL | product=" + product.FileName + " | IC=" + candidate +
            " | product tokens=[]; IC tokens=[ic]; original projection remains blocked");
    }

    private static Dictionary<string, string> GeneralNamePins()
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["NT51917"] = "nt51917-customized-merge.bin",
            ["NT51919"] = "nt51919-customized-merge.bin",
            ["NT51923"] = "nt51923-customized-merge.bin",
            ["NT51926"] = "nt51926-customized-merge.bin",
            ["NT51927"] = "nt51927-customized-merge.bin",
            ["NT51928"] = "nt51928-customized-merge.bin",
            ["NT51929"] = "nt51929-customized-merge.bin",
            ["NT51932"] = "nt51932-customized-merge.bin",
            ["NT51950"] = "nt51950-customized-merge.bin",
            ["NT51951"] = "nt51951-customized-merge.bin",
        };
    }
}
