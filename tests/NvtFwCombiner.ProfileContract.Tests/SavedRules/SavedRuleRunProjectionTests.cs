// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Proves saved execution does not import the base rule's slot admission.</summary>
public sealed class SavedRuleRunProjectionTests(SavedRuleBindingFixture fixture) : IClassFixture<SavedRuleBindingFixture>
{
    /// <summary>An oversized raw source can run user steps while the same built-in slot remains blocked.</summary>
    [Fact]
    public void UserProjectionDoesNotInheritBuiltInLengthBlocks()
    {
        SavedRuleDocument parsed = SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule).Value!;
        SavedRuleDocument document = parsed with { Steps = [.. parsed.Steps.OfType<SavedRuleStep.BuiltIn>()] };
        BoundSavedRule bound = SavedRuleBinder.Bind(document, fixture.Catalog, fixture.History,
            ImmutableDictionary<string, string>.Empty.Add(document.IcId, document.IcContentHash!), SavedRuleScope.UserRule).Value!;
        IcRuleSelection basis = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(fixture.Catalog,
            "DEMO-IC", "merge-flash", document.Settings.ToImmutableDictionary(static item => "setting." + item.Id, static item => item.Value))).Value;
        IcRuleCompileRequest request = new([new IcResolvedInput("source", "source", 64)], [], []);

        IcFileResult<IcCompiledRulePlan> builtIn = IcRuleCompiler.Compile(fixture.Catalog, basis, request);
        IcCompiledRulePlan saved = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(fixture.Catalog,
            SavedRuleBinder.PrepareRunSelection(bound, basis), request)).Value;
        CompositionExecutionResult execution = CompositionEngine.Execute(saved.Plan, new CompositionExecutionInput(
            new Dictionary<string, byte[]> { ["source"] = new byte[64] }));

        _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(builtIn);
        Assert.Equal(CompositionExecutionStatus.Succeeded, execution.Status);
        Assert.Equal([.. Enumerable.Repeat((byte)0xFF, 16), .. new byte[16]], execution.OutputBytes.ToArray());
        Assert.Equal(32, basis.Layout.Inputs["source"].MaximumLength);
    }
}
