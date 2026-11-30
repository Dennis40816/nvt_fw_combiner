// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Mutates naming facts independently of the immutable product expectation.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Local date is an exact named refusal, never silently converted into UTC.</summary>
    [Fact]
    public void NamingLocalDateRemainsAnExactOwnerDecisionPin()
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, IcCompiledRulePlan compiled) = NamingCase("standard");

        IcFileError error = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(
            IcContractProjector.ProjectNaming(selection, compiled)).Error;
        PlanDifference[] differences = IcNamingContractComparison.Compare(product, selection);

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal(IcContractProjector.LocalDatePinPath, error.Subject);
        Assert.Equal("owner decision, production still uses the UTC date", error.RelatedSubject);
        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
        Assert.Equal(selection.Naming.Tokens[0].Mark, error.Mark);
        Assert.True(error.Mark.Line > 0);
        Assert.Equal("run-date-local", selection.Naming.Tokens[0].Fact);
        Assert.Equal(2, differences.Length);
        Assert.All(differences, static difference =>
        {
            Assert.Equal("run-date-utc", difference.Expected);
            Assert.Equal("run-date-local", difference.Actual);
        });
    }

    /// <summary>The production UTC declaration can construct exactly the existing Domain requirement.</summary>
    [Fact]
    public void NamingUtcCharacterizationMatchesEveryProductValue()
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, IcCompiledRulePlan compiled) = NamingCase("standard");
        // Test-only characterization of the Domain's current authority. IC data
        // remains local and the production projector never performs this edit.
        IcNaming naming = ChangeToken(selection.Naming, "date", static token => token with { Fact = "run-date-utc" });
        selection = selection with { Naming = naming };
        compiled = compiled with { Naming = naming };

        CompiledOutputNamingRequirement projected = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            IcContractProjector.ProjectNaming(selection, compiled)).Value;

        Assert.Null(IcContractStructuralComparer.FirstDifference(product, projected, "OutputNamingRequirement"));
        Assert.Empty(IcNamingContractComparison.Compare(product, selection));
        Assert.Equal(CompiledOutputNameRendererKind.NormalFlashCodeV1, projected.RendererKind);
    }

    /// <summary>Every existing source kind and both missing policies have a mutation that the comparison rejects.</summary>
    [Theory]
    [InlineData("standard", "compiled-ic", "ic", "Fact")]
    [InlineData("standard", "run-date-utc", "date", "Fact")]
    [InlineData("standard", "run-date-local", "date", "Fact")]
    [InlineData("standard", "dpcmi-version", "dp-version", "Formatter")]
    [InlineData("standard", "firmware-config-tp-version", "tp-version", "Formatter")]
    [InlineData("bank", "unspecified", "dp-a", "Fact")]
    [InlineData("standard", "block", "ic", "MissingPolicy")]
    [InlineData("standard", "use-placeholder", "dp-version", "MissingPolicy")]
    [InlineData("standard", "placeholder", "dp-version", "Placeholder")]
    [InlineData("standard", "from-fields", "dp-version", "FromFields")]
    public void NamingComparisonRejectsOneTokenFactMutation(string kind, string mutation, string tokenId, string field)
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, _) = NamingCase(kind);
        IcNaming baselineNaming = mutation == "run-date-utc"
            ? ChangeToken(selection.Naming, "date", static token => token with { Fact = "run-date-utc" })
            : selection.Naming;
        selection = selection with { Naming = baselineNaming };
        PlanDifference[] baseline = IcNamingContractComparison.Compare(product, selection);
        IcNaming changed = ChangeToken(selection.Naming, tokenId, token => MutateNamingToken(token, mutation));
        IcRuleSelection candidate = selection with { Naming = changed };

        bool rejected = RejectsNamingMutation(product, candidate, baseline, tokenId, field);

        Assert.True(rejected, mutation + " must not be concealed by an existing date pin.");
    }

    /// <summary>Invalid binding mutations fail closed with an exact typed source error.</summary>
    [Theory]
    [InlineData("binding", "DanglingReference", "naming.tokens.metadata-bindings")]
    [InlineData("space", "InvalidField", "naming.tokens.metadata-space")]
    public void NamingComparisonRefusesInvalidMetadataMutation(string mutation, string code, string subject)
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, _) = NamingCase("standard");
        IcNaming changed = ChangeToken(selection.Naming, "dp-version", token => MutateNamingToken(token, mutation));
        IcRuleSelection candidate = selection with { Naming = changed };

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcNamingContractComparison.Compare(product, candidate));

        Assert.Equal(Enum.Parse<IcFileErrorCode>(code), error.Error.Code);
        Assert.Equal(subject, error.Error.Subject);
        Assert.Equal("rules/standard-merge.yaml", error.Error.SourcePath);
        Assert.True(error.Error.Mark.Line > 0);
    }

    /// <summary>Non-token contract mutations also remain visible beside the exact date pin.</summary>
    [Theory]
    [InlineData("order", "TokenOrder")]
    [InlineData("override", "AllowOverride")]
    [InlineData("invalid-characters", "InvalidCharacterPolicy")]
    [InlineData("artifact", "OutputArtifactType")]
    [InlineData("rule", "RuleId")]
    [InlineData("template", "FileNameTemplate")]
    public void NamingComparisonRejectsOneContractFactMutation(string mutation, string field)
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, _) = NamingCase("standard");
        IcNaming naming = selection.Naming;
        IcNaming changed = mutation switch
        {
            "order" => naming with { Tokens = [.. naming.Tokens.Reverse()] },
            "override" => naming with { Locked = !naming.Locked },
            "invalid-characters" => naming with { InvalidCharacters = "replace-underscore" },
            "artifact" => naming with { ArtifactType = "tp-firmware" },
            "rule" => naming with { RuleId = "tp-firmware-v1" },
            "template" => naming with { Template = "changed-" + naming.Template },
            _ => throw new InvalidOperationException("Unknown naming mutation."),
        };

        PlanDifference[] differences = IcNamingContractComparison.Compare(product, selection with { Naming = changed });

        Assert.Contains(differences, difference => difference.Path == "OutputNamingRequirement." + field);
    }

    /// <summary>All BankFields consumers receive the same Domain renderer and complete requirements as production.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void NamingBankFieldsRequirementsMatchTheExistingProduct(string ic)
    {
        (CompiledOutputNamingRequirement product, IcRuleSelection selection, IcCompiledRulePlan compiled) = NamingCase("bank", ic);

        CompiledOutputNamingRequirement projected = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            IcContractProjector.ProjectNaming(selection, compiled)).Value;

        Assert.Null(IcContractStructuralComparer.FirstDifference(product, projected, "OutputNamingRequirement"));
        Assert.Equal(CompiledOutputNameRendererKind.AbCodeV1, projected.RendererKind);
        Assert.Equal<string>(["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"], projected.TokenRequirements.Select(static token => token.TokenId));
        Assert.Equal<string?>([null, "Dxxxx", "Dxxxx", null, "Txxxx", "Txxxx"], projected.TokenRequirements.Select(static token => token.Placeholder));
        Assert.All(projected.TokenRequirements, static token => Assert.Equal(CompiledOutputTokenSourceKind.Unspecified, token.SourceKind));
        PlanDifference difference = Assert.Single(IcNamingContractComparison.Compare(product, selection));
        Assert.Equal("OutputNamingRequirement.TokenRequirements[date].Fact", difference.Path);
        Assert.Equal("run-date-utc", difference.Expected);
        Assert.Equal("run-date-local", difference.Actual);
    }

    private static bool RejectsNamingMutation(CompiledOutputNamingRequirement product, IcRuleSelection candidate,
        PlanDifference[] baseline, string tokenId, string field)
    {
        PlanDifference[] differences = IcNamingContractComparison.Compare(product, candidate);
        return differences.Length != 0 && !differences.SequenceEqual(baseline) && differences.Concat(baseline).Any(difference =>
            difference.Path == "OutputNamingRequirement.TokenRequirements[" + tokenId + "]." + field);
    }

    private static IcNamingToken MutateNamingToken(IcNamingToken token, string mutation)
    {
        return mutation switch
        {
            "compiled-ic" => token with { Fact = "unspecified" },
            "run-date-utc" => token with { Fact = "run-date-local" },
            "run-date-local" => token with { Fact = "compiled-ic" },
            "dpcmi-version" => token with { Formatter = "firmware-config-tp-version" },
            "firmware-config-tp-version" => token with { Formatter = "dpcmi-version" },
            "unspecified" => token with { Fact = "compiled-ic" },
            "block" => token with { MissingText = "blocked-placeholder" },
            "use-placeholder" => token with { MissingText = null },
            "placeholder" => token with { MissingText = "changed" },
            "binding" => token with { MetadataBindings = ["missing-binding"] },
            "space" => token with { MetadataSpace = "tp-input" },
            "from-fields" => token with { FromFields = "fields.version-info.tp" },
            _ => throw new InvalidOperationException("Unknown token mutation."),
        };
    }

    private static IcNaming ChangeToken(IcNaming naming, string id, Func<IcNamingToken, IcNamingToken> change)
    {
        return naming with { Tokens = [.. naming.Tokens.Select(token => token.Id == id ? change(token) : token)] };
    }

    private static (CompiledOutputNamingRequirement Product, IcRuleSelection Selection, IcCompiledRulePlan Compiled) NamingCase(
        string kind, string ic = "NT51950")
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        string workflow = kind == "bank" ? "ab-merge" : "standard-merge";
        IcRuleInventoryRoute route = IcRuleRouteComparisonFixture.LoadRoutes().First(route =>
            route.IcId == ic && route.Workflow.StartsWith(workflow, StringComparison.Ordinal));
        IcRuleInventorySelection inventory = route.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;
        CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
            candidate => candidate.Identity.RouteId == route.RouteId).Identity;
        CompiledComposition product = kind == "bank"
            ? IcRuleRouteComparisonFixture.CompileAb(identity, selection) : CompileSelectedStandard(identity, selection);
        return (product.V2Details.OutputNamingRequirement, selection, new IcCompiledRulePlan(product.Plan, selection.Naming));
    }
}
