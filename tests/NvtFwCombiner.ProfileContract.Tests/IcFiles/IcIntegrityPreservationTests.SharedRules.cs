// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.ProfileContract.Tests.SavedRules;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Shared rule declarations retain scoped, explicit integrity provenance.</summary>
public sealed partial class IcIntegrityPreservationTests
{
    /// <summary>Shared rule declarations reach the selector without changing raw or unproved layouts.</summary>
    [Theory]
    [InlineData("NT51917", "ic/nt51917.yaml")]
    [InlineData("NT51919", "ic/nt51929.yaml")]
    [InlineData("NT51923", "ic/nt51923.yaml")]
    [InlineData("NT51926", "ic/nt51926.yaml")]
    [InlineData("NT51927", "ic/nt51927.yaml")]
    [InlineData("NT51928", "ic/nt51928.yaml")]
    [InlineData("NT51929", "ic/nt51929.yaml")]
    [InlineData("NT51932", "ic/nt51929.yaml")]
    [InlineData("NT51950", "ic/nt51950.yaml")]
    [InlineData("NT51951", "ic/nt51951.yaml")]
    public void GeneralMergeSharedRulePreservesOnlyUserControlledBytes(string icId, string path)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(path);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        ImmutableDictionary<string, IcFactValue> facts = ImmutableDictionary<string, IcFactValue>.Empty
            .Add("ic-count", IcFactValue.Integer(1))
            .Add("setting.requested-output-length", IcFactValue.String("0x10000"));

        IcRuleSelection selected = IcFileAssertions.Success(IcRuleSelector.Select(catalog, icId, "customized-merge", facts));

        IcIntegrity declaration = Assert.Single(selected.Layout.Integrity, static item => item.Id == "header-crc");
        Assert.Equal("preserve", declaration.Kind);
        Assert.Equal(["source"], declaration.Sources);
        Assert.Empty(declaration.ProcessorStages);
        Assert.Empty(selected.Plan.Pre);
        Assert.Empty(selected.Plan.Steps);
        Assert.Empty(selected.Plan.Post);
        Assert.Equal("unknown", Assert.Single(catalog.Ics[path].Layouts["logical-output"].Integrity,
            static item => item.Id == "header-crc").Kind);
        Assert.Empty(IcMetadataProjector.UnknownIntegrityErrors(selected.Layout));
    }

    /// <summary>Removing the shared declaration leaves the selector's layout unknown.</summary>
    [Fact]
    public void MissingSharedRuleDeclarationRetainsUnknownIntegrity()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcRule rule = catalog.Rules["customized-merge"] with { Integrity = [] };
        catalog = catalog with { Rules = catalog.Rules.SetItem(rule.Id, rule) };

        IcRuleSelection selected = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51917", "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(1))
                .Add("setting.requested-output-length", IcFactValue.String("0x10000"))));

        Assert.Equal("unknown", Assert.Single(selected.Layout.Integrity, static item => item.Id == "header-crc").Kind);
        Assert.NotEmpty(IcMetadataProjector.UnknownIntegrityErrors(selected.Layout));
    }

    /// <summary>Invalid shared declarations fail schema or reference admission.</summary>
    [Theory]
    [InlineData("kind: \"preserve\"", "kind: \"none\"")]
    [InlineData("sources: [\"source\"]", "sources: []")]
    [InlineData("sources: [\"source\"]", "sources: [\"missing-input\"]")]
    [InlineData("sources: [\"source\"]", "sources: [\"source\"]\n    processor-stages: [\"missing-stage\"]")]
    public void SharedRuleDeclarationRejectsInvalidAuthority(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("rules/customized-merge.yaml", before, after);

        _ = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(IcFileTreeLoader.Load(sources));
    }

    /// <summary>AB declarations inherit the local CRC stages and include the B finalizer only where executed.</summary>
    [Theory]
    [InlineData("NT51919", "ab-replace@nt51919-ab-merge-512k@1-ic", 1, "both", "nt51919-fw200-single-combiner")]
    [InlineData("NT51919", "ab-replace@nt51919-ab-merge-512k@ic-count2-through8", 8, "both", "nt51919-fw1x-cascade-combiner")]
    [InlineData("NT51929", "ab-replace@nt51929-ab-merge-512k@1-ic", 1, "both", "nt51929-fw200-single-combiner")]
    [InlineData("NT51929", "ab-replace@nt51929-ab-merge-512k@ic-count2-through8", 8, "both", "nt51929-fw1x-cascade-combiner")]
    [InlineData("NT51932", "ab-replace@nt51932-ab-merge-512k@1-ic", 1, "both", "nt51932-fw1x-single-combiner")]
    [InlineData("NT51932", "ab-replace@nt51932-ab-merge-512k@ic-count2-through8", 8, "both", "nt51932-fw200-cascade-combiner")]
    [InlineData("NT51950", "ab-replace@nt51950-ab-merge-512k@1-ic", 1, "both", "nt51950-ab-combiner,nt51950-fw200-single-combiner")]
    [InlineData("NT51950", "ab-replace@nt51950-ab-merge-1024k@2-ic", 2, "b", "nt51950-ab-combiner,nt51950-fw1x-cascade-combiner")]
    [InlineData("NT51950", "ab-replace@nt51950-ab-merge-1024k@2-ic", 2, "a", "nt51950-fw1x-cascade-combiner")]
    [InlineData("NT51951", "ab-replace@nt51951-ab-merge-1024k@1-ic", 1, "b", "nt51951-ab-combiner,nt51951-fw200-single-combiner")]
    [InlineData("NT51951", "ab-replace@nt51951-ab-merge-1024k@2-ic", 2, "both", "nt51951-ab-combiner,nt51951-fw1x-cascade-combiner")]
    [InlineData("NT51951", "ab-replace@nt51951-ab-merge-1024k@2-ic", 2, "a", "nt51951-fw1x-cascade-combiner")]
    public void AbSharedRuleInheritsExistingProcessorStages(string icId, string bindingId, int count, string banks, string expected)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(bindingId);
        ArgumentNullException.ThrowIfNull(banks);
        ArgumentNullException.ThrowIfNull(expected);
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection both = IcRuleBankTestSupport.Select(catalog, icId, bindingId, count);

        IcRuleSelection selected = IcFileAssertions.Success(IcRuleSelector.Select(catalog, icId, bindingId,
            both.Facts.SetItem("setting.banks", IcFactValue.String(banks))));

        IcIntegrity declaration = Assert.Single(selected.Layout.Integrity, static item => item.Id == "header-crc");
        Assert.Equal("preserve", declaration.Kind);
        Assert.Equal(["reference-base"], declaration.Sources);
        Assert.Equal(expected.Split(','), declaration.ProcessorStages);
        Assert.Empty(IcMetadataProjector.UnknownIntegrityErrors(selected.Layout));
        Assert.Equal("unknown", Assert.Single(selected.Ic.Layouts[selected.Layout.Id].Integrity,
            static item => item.Id == "header-crc").Kind);
    }

    /// <summary>A shared AB declaration cannot hide an unknown local binding.</summary>
    [Fact]
    public void AbSharedRuleRejectsUnknownLocalIntegrity()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selected = IcRuleBankTestSupport.Select(catalog, "NT51950", "ab-replace@nt51950-ab-merge-512k@1-ic");
        IcBankProcessing bank = Assert.Single(selected.Layout.BankProcessing, static item => item.Bank == "a-bank");
        IcRuleBinding local = selected.Ic.Bindings[bank.RuleId];
        IcFacts changed = selected.Ic with
        {
            Bindings = selected.Ic.Bindings.SetItem(local.Id, local with
            {
                Plans = [.. local.Plans.Select(static link => link with { Integrity = [] })],
            }),
        };
        IcPlanBinding outer = Assert.Single(selected.Binding.Plans, link => link.LayoutId == selected.Layout.Id);

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcRuleBinder.IntegrityLayout(
            changed.Layouts[selected.Layout.Id], outer, catalog.Rules[selected.Binding.RuleId], changed));

        Assert.Equal(IcFileErrorCode.MissingFact, error.Error.Code);
        Assert.Equal("integrity.header-crc", error.Error.Subject);
    }

    /// <summary>Saved rules and runtime requests receive the same shared preservation declaration.</summary>
    [Fact]
    public void SavedGeneralMergeUsesTheSameEffectiveLayoutAsRuntime()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        SavedRuleDocument document = new(1, "user-merge", "NT51917", "logical-output", "customized-merge", null,
            [new SavedRuleValue("requested-output-length", IcFactValue.String("0x10000"))],
            [new SavedRuleInput("source", "source.bin")], [], [], []);
        SavedRuleIdHistory history = SavedRuleReaderTests.Success(SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule));
        IcRuleSelection runtime = IcFileAssertions.Success(IcRuleSelector.Select(catalog, document.IcId, "customized-merge",
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(1))
                .Add("setting.requested-output-length", IcFactValue.String("0x10000"))));

        BoundSavedRule saved = SavedRuleReaderTests.Success(SavedRuleBinder.Bind(document, catalog, history,
            ImmutableDictionary<string, string>.Empty, SavedRuleScope.UserRule));

        Assert.Equivalent(runtime.Layout, saved.Layout, strict: true);
        Assert.Empty(saved.Layout.Checks);
        Assert.Equal("unknown", Assert.Single(saved.Ic.Layouts[document.LayoutId].Integrity,
            static item => item.Id == "header-crc").Kind);
    }

    /// <summary>A shared declaration cannot cover a synthetic unknown fact added to the layout.</summary>
    [Fact]
    public void SavedGeneralMergeRejectsAdditionalUnknownIntegrity()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcFacts ic = catalog.Ics["ic/nt51917.yaml"];
        IcLayout raw = ic.Layouts["logical-output"];
        ic = ic with
        {
            Layouts = ic.Layouts.SetItem(raw.Id, raw with
            {
                Integrity = [.. raw.Integrity, new IcIntegrity("unproved", null, "unknown", "No declaration.", [], [])],
            }),
        };
        catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic) };
        SavedRuleDocument document = new(1, "user-merge", "NT51917", raw.Id, "customized-merge", null, [], [], [], [], []);
        SavedRuleIdHistory history = SavedRuleReaderTests.Success(SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule));

        SavedRuleDiagnostic error = SavedRuleReaderTests.Failure(SavedRuleBinder.Bind(document, catalog, history,
            ImmutableDictionary<string, string>.Empty, SavedRuleScope.UserRule), SavedRuleDiagnosticCode.UnknownIntegrity);

        Assert.Equal("unproved", error.Subject);
    }
}
