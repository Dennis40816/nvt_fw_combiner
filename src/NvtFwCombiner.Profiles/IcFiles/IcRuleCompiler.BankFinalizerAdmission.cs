// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private static IcExternalInvocation AdmitPartialBankFinalizerDeclaration(
        IcRuleCatalog catalog, IcRuleSelection selection, long delta)
    {
        IcBankProcessing b = selection.Layout.BankProcessing.First(static item => item.Bank == "b-bank");
        if (b.Finalize is not { } finalize || !catalog.Invocations.TryGetValue(finalize, out IcInvocation? invocation) ||
            invocation is not IcExternalInvocation declaration)
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "declared typed AB finalizer");
        }
        AdmitManifestGeometry(selection, declaration, delta);
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        V2BankReferenceAdmission.ValidatePartialBankFinalizer(declaration.ToolId + "-" + declaration.Tool.Version,
            declaration.InvocationId, stage.Range,
            declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            declaration.Artifacts.Select(artifact => (artifact.Id, IcRuleRanges.Resolve(selection.Layout, artifact.From).Range)),
            delta, selection.Layout.Size.Length!.Value);

        return declaration;
    }
}
