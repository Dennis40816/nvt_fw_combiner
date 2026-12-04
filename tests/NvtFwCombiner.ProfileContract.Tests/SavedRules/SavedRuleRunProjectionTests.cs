// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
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
        (BoundSavedRule bound, IcRuleSelection basis) = Bind(SavedRuleV1Fixture.Text);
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

    /// <summary>User writes may overlap and the later write wins. The same plan keeps the profile overlap rule otherwise.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void LaterUserWriteWinsOnlyInTheUserProjection(string workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        const string first = "fill: \"0xff\"\n    overlap: \"reject\"\n";
        string text = SavedRuleV1Fixture.Text.ReplaceLineEndings("\n").Replace(first, first + """
              -
                kind: "fill"
                to:
                  space: "output-image"
                  region: "flash"
                  offset: "0x8"
                  length: "0x10"
                fill: "0x11"
                overlap: "reject"

            """.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        (BoundSavedRule bound, IcRuleSelection basis) = Bind(text);
        basis = basis with { Plan = basis.Plan with { Kind = workflow } };
        IcRuleSelection user = SavedRuleBinder.PrepareRunSelection(bound, basis);
        IcRuleCompileRequest request = new([new IcResolvedInput("source", "source", 32)], [], []);

        CompositionExecutionResult execution = CompositionEngine.Execute(
            IcFileAssertions.Success(IcRuleCompiler.Compile(fixture.Catalog, user, request)).Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["source"] = new byte[32] }));
        IcFileResult<IcCompiledRulePlan> builtIn = IcRuleCompiler.Compile(fixture.Catalog, user with { LaterWriteWins = false }, request);

        Assert.Equal(CompositionExecutionStatus.Succeeded, execution.Status);
        Assert.Equal([.. Enumerable.Repeat((byte)0xFF, 8), .. Enumerable.Repeat((byte)0x11, 16), .. new byte[8]], execution.OutputBytes.ToArray());
        _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(builtIn);
    }

    private (BoundSavedRule Bound, IcRuleSelection Basis) Bind(string text)
    {
        SavedRuleDocument parsed = SavedRuleReader.Read(text, SavedRuleScope.UserRule).Value!;
        SavedRuleDocument document = parsed with { Steps = [.. parsed.Steps.OfType<SavedRuleStep.BuiltIn>()] };
        BoundSavedRule bound = SavedRuleBinder.Bind(document, fixture.Catalog, fixture.History,
            ImmutableDictionary<string, string>.Empty.Add(document.IcId, document.IcContentHash!), SavedRuleScope.UserRule).Value!;
        IcRuleSelection basis = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(fixture.Catalog,
            "DEMO-IC", "merge-flash", document.Settings.ToImmutableDictionary(static item => "setting." + item.Id, static item => item.Value))).Value;
        return (bound, basis);
    }
}
