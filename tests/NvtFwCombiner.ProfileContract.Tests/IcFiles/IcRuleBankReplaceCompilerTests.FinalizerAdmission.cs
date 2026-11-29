// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks that A-only partial replacement still admits the declared finalizer authority.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>A-only cannot hide a finalizer invocation that differs from the shared native contract.</summary>
    [Fact]
    public void PartialAOnlyRefusesChangedFinalizerIdentity()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(
            "NT51950", 1, "nt51950-ab-merge-512k");
        selection = SelectPartialBanks(catalog, selection, "a");
        request = request with { Banks = [request.Banks[0]], BaseRequest = request.BaseRequest with { Processors = [] } };
        string finalizer = selection.Layout.BankProcessing[1].Finalize!;
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[finalizer]);
        catalog = catalog with { Invocations = catalog.Invocations.SetItem(finalizer, declaration with { InvocationId = "unknown-finalizer" }) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("Partial AB finalizer lost its exact three-word B Header authority.", error.Subject);
    }
}
