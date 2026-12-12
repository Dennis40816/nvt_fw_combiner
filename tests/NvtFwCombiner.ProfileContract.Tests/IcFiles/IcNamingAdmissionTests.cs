// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Admits explicit naming declarations and rejects malformed token authority at its source.</summary>
public sealed class IcNamingAdmissionTests
{
    /// <summary>Preserves the complete Standard contract, token order and explicit metadata alternatives.</summary>
    [Fact]
    public void StandardNamingRetainsEveryDeclaredFact()
    {
        IcRuleCatalog catalog = Load();

        IcNaming naming = Assert.Single(catalog.Rules["standard-merge"].Naming.Values);

        Assert.Equal("{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin", naming.Template);
        Assert.False(naming.Locked);
        Assert.Equal("normal-flashcode-v1", naming.RuleId);
        Assert.Equal("flash-code", naming.ArtifactType);
        Assert.Equal("reject", naming.InvalidCharacters);
        Assert.Equal<string>(["date", "dp-version", "ic", "tp-version"], naming.Tokens.Select(static token => token.Id));
        Assert.Equal("run-date-local", naming.Tokens[0].Fact);
        Assert.Equal("yyyyMMdd", naming.Tokens[0].Formatter);
        Assert.Null(naming.Tokens[0].MissingText);
        Assert.Equal("compiled-ic", naming.Tokens[2].Fact);
        Assert.Null(naming.Tokens[2].MissingText);
        Assert.Equal("fields.version-info.dp", naming.Tokens[1].FromFields);
        Assert.Equal("dpcmi-version", naming.Tokens[1].Formatter);
        Assert.Equal("dp-input", naming.Tokens[1].MetadataSpace);
        Assert.Equal<string>(["dpcmi-inspection", "nt51950-dpcmi-standard-merge-inspection", "nt51951-dpcmi-standard-merge-inspection"],
            naming.Tokens[1].MetadataBindings);
        Assert.Equal("xxxx", naming.Tokens[1].MissingText);
        Assert.Equal("fields.version-info.tp", naming.Tokens[3].FromFields);
        Assert.Equal("firmware-config-tp-version", naming.Tokens[3].Formatter);
        Assert.Equal("tp-input", naming.Tokens[3].MetadataSpace);
        Assert.Equal<string>(["firmware-config-general-parameters-inspection", "firmware-config-standard-merge-inspection"],
            naming.Tokens[3].MetadataBindings);
        Assert.Equal("xxxx", naming.Tokens[3].MissingText);
    }

    /// <summary>Retains legacy bank authority and exact placeholders without introducing metadata bindings.</summary>
    [Theory]
    [InlineData("ab-merge.nt51929", "NT51929", "nt51929-ab-merge@nt51929-ab-merge-512k")]
    [InlineData("ab-merge.nt51950", "NT51950", "nt51950-ab-merge@nt51950-ab-merge-512k")]
    [InlineData("ab-merge.nt51951", "NT51951", "nt51951-ab-merge@nt51951-ab-merge-1024k")]
    public void BankNamingExplicitlyRetainsLegacySources(string rule, string ic, string binding)
    {
        // The rule also declares the delivery-only TPFW naming. Production selects the primary FlashCode naming
        // through the binding's naming reference and the TPFW naming through its own projector.
        IcRuleCatalog catalog = Load();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding);
        Assert.Equal(rule, selection.Binding.RuleId);
        IcNaming naming = selection.Naming;
        // The rule holds one naming besides the primary one. The projector accepts exactly one TPFW naming.
        _ = Assert.Single(catalog.Rules[rule].Naming.Values, value => value != naming);
        _ = IcFileAssertions.Success(IcContractProjector.ProjectAbTpFirmwareNaming(catalog, selection));

        Assert.Null(naming.RuleId);
        Assert.Equal("unspecified", naming.ArtifactType);
        Assert.Equal("reject", naming.InvalidCharacters);
        Assert.Equal<string>(["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"], naming.Tokens.Select(static token => token.Id));
        Assert.Equal<string?>([null, "Dxxxx", "Dxxxx", null, "Txxxx", "Txxxx"], naming.Tokens.Select(static token => token.MissingText));
        Assert.All(naming.Tokens, static token => Assert.Equal("unspecified", IcNamingAdmission.Source(token)));
        Assert.All(naming.Tokens, static token => Assert.Empty(token.MetadataBindings));
        Assert.All(naming.Tokens, static token => Assert.Null(token.MetadataSpace));
        Assert.Equal("run-date-local", naming.Tokens[0].Fact);
        Assert.Equal("unspecified", naming.Tokens[0].SourceKind);
        Assert.Equal("compiled-ic", naming.Tokens[3].Fact);
        Assert.Equal("unspecified", naming.Tokens[3].SourceKind);
    }

    /// <summary>Resolves binding alternatives exclusively through the selected layout metadata declarations.</summary>
    [Theory]
    [InlineData("ic/nt51917.yaml", "nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias", "dpcmi-inspection", "firmware-config-general-parameters-inspection")]
    [InlineData("ic/nt51950.yaml", "nt51950-standard-merge-256k", "nt51950-dpcmi-standard-merge-inspection", "firmware-config-standard-merge-inspection")]
    [InlineData("ic/nt51951.yaml", "nt51951-standard-merge-256k", "nt51951-dpcmi-standard-merge-inspection", "firmware-config-standard-merge-inspection")]
    public void SelectedLayoutOwnsNamingMetadata(string icFile, string layoutId, string dpBinding, string tpBinding)
    {
        IcRuleCatalog catalog = Load();
        IcNaming naming = Assert.Single(catalog.Rules["standard-merge"].Naming.Values);
        IcLayout layout = catalog.Ics[icFile].Layouts[layoutId];

        string? actualDp = IcNamingAdmission.ResolveBinding(naming.Tokens[1], layout);
        string? actualTp = IcNamingAdmission.ResolveBinding(naming.Tokens[3], layout);

        Assert.Equal(dpBinding, actualDp);
        Assert.Equal(tpBinding, actualTp);
    }

    /// <summary>Each malformed naming fact is rejected with the original rule path and line.</summary>
    [Theory]
    [InlineData("standard-merge", "id: \"date\"", "id: \"unknown-token\"", "InvalidField", "naming.tokens.id")]
    [InlineData("standard-merge", "_{date}.bin", "_{undeclared}.bin", "MissingFact", "naming.tokens.undeclared:undeclared")]
    [InlineData("standard-merge", "_{date}.bin", ".bin", "InvalidField", "naming.tokens.unused:date")]
    [InlineData("standard-merge", "id: \"dp-version\"", "id: \"date\"", "DuplicateId", "date")]
    [InlineData("standard-merge", "fact: \"run-date-local\"", "fact: \"unknown-fact\"", "InvalidField", "naming.tokens.fact")]
    [InlineData("standard-merge", "formatter: \"yyyyMMdd\"", "formatter: \"unknown-formatter\"", "InvalidField", "naming.tokens.formatter")]
    [InlineData("standard-merge", "missing: \"reject\"", "missing:\n          text: \"placeholder\"", "InvalidField", "naming.tokens.missing")]
    [InlineData("standard-merge", "        metadata-space: \"dp-input\"\n", "", "MissingFact", "naming.tokens.metadata-space")]
    [InlineData("standard-merge", "        metadata-bindings: [\"dpcmi-inspection\", \"nt51950-dpcmi-standard-merge-inspection\", \"nt51951-dpcmi-standard-merge-inspection\"]\n", "", "MissingFact", "naming.tokens.metadata-bindings")]
    [InlineData("standard-merge", "[\"dpcmi-inspection\", \"nt51950-dpcmi-standard-merge-inspection\", \"nt51951-dpcmi-standard-merge-inspection\"]", "[\"missing-binding\"]", "DanglingReference", "naming.tokens.metadata-bindings")]
    [InlineData("standard-merge", "[\"dpcmi-inspection\", \"nt51950-dpcmi-standard-merge-inspection\", \"nt51951-dpcmi-standard-merge-inspection\"]", "[\"dpcmi-inspection\", \"dpcmi-inspection\"]", "InvalidField", "metadata-bindings")]
    [InlineData("standard-merge", "metadata-space: \"dp-input\"", "metadata-space: \"tp-input\"", "InvalidField", "naming.tokens.metadata-space")]
    [InlineData("standard-merge", "artifact-type: \"flash-code\"", "artifact-type: \"unknown-artifact\"", "InvalidField", "artifact-type")]
    [InlineData("standard-merge", "invalid-characters: \"reject\"", "invalid-characters: \"unknown-policy\"", "InvalidField", "invalid-characters")]
    [InlineData("standard-merge", "rule-id: \"normal-flashcode-v1\"", "rule-id: \"unknown-rule\"", "InvalidField", "rule-id")]
    [InlineData("ab-merge.nt51950", "source-kind: \"unspecified\"", "source-kind: \"unknown-source\"", "InvalidField", "source-kind")]
    public void InvalidNamingFactRetainsSourceMark(string rule, string before, string after, string code, string subject)
    {
        ArgumentNullException.ThrowIfNull(before);
        string path = "rules/" + rule + ".yaml";
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce(path, before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), Enum.Parse<IcFileErrorCode>(code));

        Assert.Equal(path, error.SourcePath);
        Assert.True(error.Mark.Line > 0);
        Assert.True(error.Mark.Column > 0);
        Assert.Contains(subject, error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A binding with a matching id must still explicitly admit output naming.</summary>
    [Fact]
    public void BindingWithoutOutputNamingPurposeIsRejected()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51950.facts.yaml",
            "uses: [\"validation\", \"output-naming\", \"display\", \"version\"]",
            "uses: [\"validation\", \"display\", \"version\"]");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
        Assert.Equal("naming.tokens.metadata-space", error.Subject);
    }

    /// <summary>Empty token declarations on a bank template never acquire inferred legacy requirements.</summary>
    [Fact]
    public void BankTemplateWithEmptyTokensIsRejectedAtTheRule()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcFileSource source = Assert.Single(sources, static source => source.Path == "rules/ab-merge.nt51950.yaml");
        int start = source.Text.IndexOf("    tokens:", StringComparison.Ordinal);
        int end = source.Text.IndexOf("\n    id:", start, StringComparison.Ordinal);
        string changed = source.Text[..start] + "    tokens: []" + source.Text[end..];
        IcFileSource[] candidate = [.. sources.Select(item => item.Path == source.Path ? item with { Text = changed } : item)];

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(candidate), IcFileErrorCode.MissingFact);

        Assert.Equal(source.Path, error.SourcePath);
        Assert.StartsWith("naming.tokens.undeclared:", error.Subject ?? string.Empty, StringComparison.Ordinal);
        Assert.True(error.Mark.Line > 0);
    }

    /// <summary>The projector rejects a declaration that changes Domain's canonical token order.</summary>
    [Fact]
    public void ProjectorRejectsNonCanonicalRequiredTokenOrder()
    {
        IcRuleSelection selection = LocalStandard();
        IcNaming changed = selection.Naming with { Tokens = [.. selection.Naming.Tokens.Reverse()] };
        selection = selection with { Naming = changed };

        IcFileError error = IcFileAssertions.Failure(
            IcContractProjector.ProjectNaming(selection, NamingPlan(changed)), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
        Assert.Equal(changed.Mark, error.Mark);
        Assert.Equal("OutputNamingRequirement.TokenOrder", error.Subject);
    }

    /// <summary>Domain validates the renderer's template, rule, artifact and invalid-character authority.</summary>
    [Theory]
    [InlineData("rule")]
    [InlineData("artifact")]
    [InlineData("invalid-characters")]
    public void DomainRejectsIncoherentTypedNamingFacts(string fact)
    {
        IcRuleSelection selection = LocalStandard();
        IcNaming naming = selection.Naming;
        IcNaming changed = fact switch
        {
            "rule" => naming with { RuleId = "tp-firmware-v1" },
            "artifact" => naming with { ArtifactType = "tp-firmware" },
            "invalid-characters" => naming with { InvalidCharacters = "replace-underscore" },
            _ => throw new InvalidOperationException("Unknown naming fact."),
        };
        selection = selection with { Naming = changed };

        IcFileError error = IcFileAssertions.Failure(
            IcContractProjector.ProjectNaming(selection, NamingPlan(changed)), IcFileErrorCode.InvalidCompilation);

        Assert.Equal(changed.Mark, error.Mark);
        Assert.Equal("OutputNamingRequirement", error.Subject);
    }

    /// <summary>A FlashCode template paired with a TP firmware artifact retains the renderer's exact diagnosis.</summary>
    [Fact]
    public void StandardNamingReportsTheIncompatibleArtifact()
    {
        IcRuleSelection selection = LocalStandard();
        IcNaming naming = selection.Naming with { ArtifactType = "tp-firmware" };

        IcFileError error = IcFileAssertions.Failure(
            IcContractProjector.ProjectNaming(selection with { Naming = naming }), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("OutputNamingRequirement", error.Subject);
        Assert.Equal("Typed output naming must match one canonical rule, artifact, template, and token contract. (Parameter 'ruleId')",
            error.RelatedSubject);
    }

    private static IcRuleSelection LocalStandard()
    {
        IcRuleCatalog catalog = Load();
        IcRuleSelection general = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51950", "general-merge",
            new Dictionary<string, IcFactValue>(StringComparer.Ordinal)
            {
                ["setting.requested-output-length"] = IcFactValue.String("0x1"),
                ["ic-count"] = IcFactValue.Integer(1),
            }));
        IcNaming naming = Assert.Single(catalog.Rules["standard-merge"].Naming.Values);
        IcLayout layout = catalog.Ics["ic/nt51950.yaml"].Layouts["nt51950-standard-merge-256k"];
        return general with { Naming = naming, Layout = layout };
    }

    private static IcCompiledRulePlan NamingPlan(IcNaming naming)
    {
        CompositionPlan plan = new(ImageInitialization.Blank(CompositionAddressSpaceIds.OutputImage, 1, 0),
            [new AddressSpace(CompositionAddressSpaceIds.OutputImage, 1, AddressSpaceMutability.Mutable)], []);
        return new IcCompiledRulePlan(plan, naming);
    }

    private static IcRuleCatalog Load()
    {
        return IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
    }
}
