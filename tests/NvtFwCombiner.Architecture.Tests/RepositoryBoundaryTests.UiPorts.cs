// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class RepositoryBoundaryTests
{
    /// <summary>Extends the existing Presentation boundary to forbid bypassing IC, rule and script ports.</summary>
    [Fact]
    public void PresentationCannotBypassUiDataPortsWithCanonicalOwners()
    {
        Assert.DoesNotMatch(UiDataOwnerBypass(), ReadPresentationSources());
    }

    /// <summary>Negative controls catch qualified names, aliases and direct canonical-owner calls.</summary>
    [Theory]
    [InlineData("IcTreeReloader.Recompute(snapshot, changes);")]
    [InlineData("IcOverrideValidator.Validate(document, schema);")]
    [InlineData("using Reader = NvtFwCombiner.Profiles.SavedRules.SavedRuleReader;")]
    [InlineData("new SavedRuleDocumentLifecycleUseCase(storage, codec);")]
    [InlineData("new SavedRuleStepCodec(catalog, history, hashes);")]
    [InlineData("ISavedRuleStepCodec codec;")]
    [InlineData("IUserScriptLibrary library;")]
    [InlineData("IUserScriptApprovalRepository approvals;")]
    [InlineData("new UserScriptSequence(host, library, approvals);")]
    [InlineData("VendorFooterCalculator.Calculate(algorithm, bytes);")]
    [InlineData("VendorFooterBuilder.Build(bytes, code, algorithm, timestamp);")]
    public void UiDataGuardDetectsDirectOwnerAccess(string source)
    {
        Assert.Matches(UiDataOwnerBypass(), source);
    }

    /// <summary>The guard permits only the intended Application entry points for these data operations.</summary>
    [Theory]
    [InlineData("IIcFileStateSession state; IIcFileEditor editor;")]
    [InlineData("ISavedRuleFileService rules; IRuleRunService runner;")]
    [InlineData("IUserScriptCatalog scripts;")]
    [InlineData("IVendorFooterSession footer; VendorFooterMethodChoice choice;")]
    public void UiDataGuardAllowsApplicationPorts(string source)
    {
        Assert.DoesNotMatch(UiDataOwnerBypass(), source);
    }

    [GeneratedRegex(@"\b(?:IcTreeReloader|IcFileTreeLoader|IcOverride(?:Reader|Validator|Applier)|SavedRule(?:Reader|Writer|Binder|FileCodec|StepCodec|DocumentStorage|DocumentLifecycleUseCase)|ISavedRule(?:FileCodec|StepCodec|FileStorage|DocumentStorage)|IRuleRun(?:Source|ScriptSource)|I?UserScript(?:Library|ApprovalStore|ApprovalRepository|Host)|UserScriptSequence|VendorFooter(?:Calculator|Builder))\b")]
    private static partial Regex UiDataOwnerBypass();
}
