using System.Collections.Immutable;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using static NvtFwCombiner.ProfileContract.Tests.SavedRules.SavedRuleReaderTests;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Checks stable reference binding, history, notices and loader diagnostic classification.</summary>
public sealed class SavedRuleBindingTests : IClassFixture<SavedRuleBindingFixture>
{
    private readonly SavedRuleBindingFixture _fixture;

    /// <summary>Reuses one admitted immutable source catalog.</summary>
    public SavedRuleBindingTests(SavedRuleBindingFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>Binding keeps the exact declared IC, layout and base objects.</summary>
    [Fact]
    public void StableIdsBindToLoadedCatalog()
    {
        SavedRuleResult<BoundSavedRule> result = Bind(Document());

        BoundSavedRule bound = Success(result);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("DEMO-IC", bound.IcId);
        Assert.Equal("merge-demo", bound.BaseRuleId);
        Assert.Same(_fixture.Catalog.Ics["ic/demo.yaml"], bound.Ic);
        Assert.Same(bound.Ic.Layouts["flash"], bound.Layout);
    }

    /// <summary>IC and rule aliases resolve transitively without rewriting the source document.</summary>
    [Fact]
    public void AliasesResolveStableIcAndRuleIds()
    {
        SavedRuleIdHistory history = Success(SavedRuleIdHistory.Create(
            [new SavedRuleAlias(SavedRuleIdKind.Ic, "old-demo", "intermediate-demo"),
             new SavedRuleAlias(SavedRuleIdKind.Ic, "intermediate-demo", "DEMO-IC"),
             new SavedRuleAlias(SavedRuleIdKind.Rule, "old-merge", "merge-demo")], [], SavedRuleScope.UserRule));

        BoundSavedRule bound = Success(Bind(Document() with { IcId = "old-demo", BaseRuleId = "old-merge" }, history));

        Assert.Equal("DEMO-IC", bound.IcId);
        Assert.Equal("merge-demo", bound.BaseRuleId);
        Assert.Equal("old-demo", bound.Document.IcId);
    }

    /// <summary>Deleted identifiers retain the exact recorded reason, including through an alias.</summary>
    [Fact]
    public void DeprecationReportsRecordedReason()
    {
        SavedRuleIdHistory history = Success(SavedRuleIdHistory.Create(
            [new SavedRuleAlias(SavedRuleIdKind.Rule, "old-merge", "removed-merge")],
            [new SavedRuleDeprecation(SavedRuleIdKind.Rule, "removed-merge", "The rule was retired without a replacement.")], SavedRuleScope.UserRule));

        SavedRuleDiagnostic error = Failure(Bind(Document() with { BaseRuleId = "old-merge" }, history), SavedRuleDiagnosticCode.DeprecatedId);

        Assert.Equal("removed-merge", error.Subject);
        Assert.Equal("The rule was retired without a replacement.", error.Detail);
    }

    /// <summary>History cycles are rejected when the index is created.</summary>
    [Fact]
    public void AliasCycleIsRefused()
    {
        _ = Failure(SavedRuleIdHistory.Create(
            [new SavedRuleAlias(SavedRuleIdKind.Ic, "a", "b"), new SavedRuleAlias(SavedRuleIdKind.Ic, "b", "a")], [], SavedRuleScope.UserRule), SavedRuleDiagnosticCode.AliasCycle);
    }

    /// <summary>History cannot shadow a live canonical identifier.</summary>
    [Fact]
    public void AliasCannotHijackCurrentIdentity()
    {
        SavedRuleIdHistory history = Success(SavedRuleIdHistory.Create(
            [new SavedRuleAlias(SavedRuleIdKind.Ic, "DEMO-IC", "another-ic")], [], SavedRuleScope.UserRule));

        _ = Failure(Bind(Document(), history), SavedRuleDiagnosticCode.DuplicateId);
    }

    /// <summary>A content digest mismatch is advisory and does not alter the resolved identity.</summary>
    [Fact]
    public void ChangedContentHashIsOnlyANotice()
    {
        SavedRuleResult<BoundSavedRule> result = SavedRuleBinder.Bind(Document(), _fixture.Catalog, _fixture.History,
            ImmutableDictionary<string, string>.Empty.Add("DEMO-IC", new string('b', 64)), SavedRuleScope.UserRule);

        Assert.Same(_fixture.Catalog.Ics["ic/demo.yaml"], Success(result).Ic);
        SavedRuleDiagnostic notice = Assert.Single(result.Diagnostics);
        Assert.Equal(SavedRuleDiagnosticCode.ContentHashChanged, notice.Code);
        Assert.Equal(SavedRuleDiagnosticClass.Notice, notice.Classification);
        Assert.Equal(SavedRuleDiagnosticSeverity.Notice, notice.Severity);
    }

    /// <summary>An unavailable content observation does not impersonate a successful comparison.</summary>
    [Fact]
    public void UnavailableContentHashIsExplicitNotice()
    {
        SavedRuleResult<BoundSavedRule> result = SavedRuleBinder.Bind(Document(), _fixture.Catalog, _fixture.History,
            ImmutableDictionary<string, string>.Empty, SavedRuleScope.UserRule);

        _ = Success(result);
        Assert.Equal(SavedRuleDiagnosticCode.ContentHashUnavailable, Assert.Single(result.Diagnostics).Code);
    }

    /// <summary>A standalone user rule does not require a built-in base.</summary>
    [Fact]
    public void BaseRuleIsOptional()
    {
        BoundSavedRule result = Success(Bind(Document() with { BaseRuleId = null }));

        Assert.Null(result.BaseRuleId);
    }

    /// <summary>Renaming a source file does not change the identity stored by a Saved Rule.</summary>
    [Fact]
    public void SourceFilenameIsNotIdentity()
    {
        IcRuleCatalog renamed = IcFileAssertions.Success(IcFileTreeLoader.Load(_fixture.Sources.Select(static source =>
            source.Path == "ic/demo.yaml" ? source with { Path = "ic/renamed.yaml" } : source)));

        BoundSavedRule bound = Success(Bind(Document(), catalog: renamed));

        Assert.Equal("DEMO-IC", bound.IcId);
        Assert.Equal("ic/renamed.yaml", bound.Ic.SourcePath);
    }

    /// <summary>A missing region names the unresolved stable region id.</summary>
    [Fact]
    public void MissingRegionReportsItsId()
    {
        SavedRuleDocument document = WithEndpoint("missing-region", "output-image", 0, 1);

        SavedRuleDiagnostic error = Failure(Bind(document), SavedRuleDiagnosticCode.MissingRegion);

        Assert.Equal("missing-region", error.Subject);
        Assert.Equal(SavedRuleDiagnosticSeverity.Error, error.Severity);
    }

    /// <summary>Address space mismatches and half-open range violations fail closed.</summary>
    [Theory]
    [InlineData("another-space", 0, 1, (int)SavedRuleDiagnosticCode.InvalidAddressSpace)]
    [InlineData("output-image", 32, 1, (int)SavedRuleDiagnosticCode.InvalidRange)]
    [InlineData("output-image", 0, 0, (int)SavedRuleDiagnosticCode.InvalidRange)]
    public void InvalidAddressedRegionIsRefused(string space, long offset, long length, int expectedCode)
    {
        _ = Failure(Bind(WithEndpoint("flash", space, offset, length)), (SavedRuleDiagnosticCode)expectedCode);
    }

    /// <summary>The canonical setting owner rejects a value of the wrong scalar kind.</summary>
    [Fact]
    public void SettingValidationReusesIcOwner()
    {
        SavedRuleDocument document = Document() with { Settings = [new SavedRuleValue("enable-patch", IcFactValue.Integer(1))] };

        _ = Failure(Bind(document), SavedRuleDiagnosticCode.InvalidField);
    }

    /// <summary>Missing stable references have distinct typed reasons.</summary>
    [Theory]
    [InlineData("ic", (int)SavedRuleDiagnosticCode.MissingIc)]
    [InlineData("layout", (int)SavedRuleDiagnosticCode.MissingLayout)]
    [InlineData("base", (int)SavedRuleDiagnosticCode.MissingRule)]
    [InlineData("setting", (int)SavedRuleDiagnosticCode.MissingSetting)]
    [InlineData("input", (int)SavedRuleDiagnosticCode.MissingInput)]
    public void MissingReferencesFailClosed(string field, int expectedCode)
    {
        SavedRuleDocument source = Document();
        SavedRuleDocument document = field switch
        {
            "ic" => source with { IcId = "missing" },
            "layout" => source with { LayoutId = "missing" },
            "base" => source with { BaseRuleId = "missing" },
            "setting" => source with { Settings = [new SavedRuleValue("missing", IcFactValue.Boolean(true))] },
            "input" => source with { Inputs = [new SavedRuleInput("missing", "input.bin")] },
            _ => throw new InvalidOperationException("Unknown test field."),
        };

        _ = Failure(Bind(document), (SavedRuleDiagnosticCode)expectedCode);
    }

    /// <summary>User scope downgrades a recoverable layout block; built-in scope retains the block.</summary>
    [Fact]
    public void UserRuleLayoutBlockBecomesWarning()
    {
        IcLayout layout = _fixture.Catalog.Ics["ic/demo.yaml"].Layouts["flash"];
        IcRuleCatalog catalog = WithLayout(layout with { RegionIssues = [new IcFileError(IcFileErrorCode.RegionPartitionIncomplete, layout.Mark, "flash")] });
        SavedRuleDocument document = Document() with { Steps = [Document().Steps[0]] };

        SavedRuleResult<BoundSavedRule> user = Bind(document, catalog: catalog);
        SavedRuleResult<BoundSavedRule> builtIn = Bind(document, catalog: catalog, scope: SavedRuleScope.BuiltInRule);

        _ = Success(user);
        Assert.Equal(SavedRuleDiagnosticSeverity.Warning, Assert.Single(user.Diagnostics).Severity);
        Assert.Equal(SavedRuleDiagnosticSeverity.Error, Failure(builtIn, SavedRuleDiagnosticCode.LayoutDiagnostic).Severity);
    }

    /// <summary>Unknown integrity cannot become an empty or supported integrity contract.</summary>
    [Theory]
    [InlineData("unknown")]
    [InlineData("preserve")]
    public void UnknownIntegrityRemainsFatalForUserRules(string kind)
    {
        IcLayout layout = _fixture.Catalog.Ics["ic/demo.yaml"].Layouts["flash"];
        IcRuleCatalog catalog = WithLayout(layout with { Integrity = [new IcIntegrity("unresolved", null, kind, "No accepted host plan supplied.", [], [])] });

        _ = Failure(Bind(Document(), catalog: catalog), SavedRuleDiagnosticCode.UnknownIntegrity);
    }

    /// <summary>Integrity steps can only name invocations declared by the selected IC layout.</summary>
    [Fact]
    public void UndeclaredRecalculationIsRefused()
    {
        SavedRuleDocument document = Document() with
        {
            Steps = [new SavedRuleStep.BuiltIn(new IcStep(IcStepKind.Integrity, null, new IcWhen([]), null, new SourceMark(1, 1))
            {
                Run = "undeclared-header-crc",
            })],
        };

        SavedRuleDiagnostic error = Failure(Bind(document), SavedRuleDiagnosticCode.MissingInvocation);

        Assert.Equal("undeclared-header-crc", error.Subject);
    }

    /// <summary>A declared recalculation reference binds without invoking its implementation.</summary>
    [Fact]
    public void DeclaredRecalculationBindsWithoutExecution()
    {
        IcLayout layout = _fixture.Catalog.Ics["ic/demo.yaml"].Layouts["flash"];
        IcRuleCatalog declared = WithLayout(layout with { Integrity = [new IcIntegrity("header-crc", "declared-crc", null, null, [], [])] });
        IcRuleCatalog catalog = declared with { Invocations = declared.Invocations.Add("declared-crc", new IcFooterInvocation("declared-crc", "test-crc", "crc32", 4, "u32le")) };
        SavedRuleDocument document = Document() with
        {
            Steps = [new SavedRuleStep.BuiltIn(new IcStep(IcStepKind.Integrity, null, new IcWhen([]), null, new SourceMark(1, 1))
            {
                Run = "declared-crc",
            })],
        };

        SavedRuleResult<BoundSavedRule> result = Bind(document, catalog: catalog);

        _ = Success(result);
        Assert.Empty(result.Diagnostics);
    }

    private SavedRuleResult<BoundSavedRule> Bind(
        SavedRuleDocument document, SavedRuleIdHistory? history = null, IcRuleCatalog? catalog = null, SavedRuleScope scope = SavedRuleScope.UserRule)
    {
        return SavedRuleBinder.Bind(document, catalog ?? _fixture.Catalog, history ?? _fixture.History,
            ImmutableDictionary<string, string>.Empty.Add("DEMO-IC", new string('a', 64)), scope);
    }

    private IcRuleCatalog WithLayout(IcLayout layout)
    {
        IcFacts ic = _fixture.Catalog.Ics["ic/demo.yaml"];
        return _fixture.Catalog with { Ics = _fixture.Catalog.Ics.SetItem("ic/demo.yaml", ic with { Layouts = ic.Layouts.SetItem(layout.Id, layout) }) };
    }

    private static SavedRuleDocument Document()
    {
        return Success(SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule));
    }

    private static SavedRuleDocument WithEndpoint(string region, string space, long offset, long length)
    {
        SavedRuleDocument document = Document();
        IcStep original = Assert.IsType<SavedRuleStep.BuiltIn>(document.Steps[0]).Declaration;
        return document with
        {
            Steps = [new SavedRuleStep.BuiltIn(original with { To = new IcEndpoint.Region(space, region, offset, length, original.Mark) })],
        };
    }
}
