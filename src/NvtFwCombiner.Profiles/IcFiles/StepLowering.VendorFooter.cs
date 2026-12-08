// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class StepLowering
{
    internal static IcFooterMethod? AdmitVendorFooter(IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        if (request.FooterIntent is not { } intent)
        {
            return null;
        }
        IcPublishedRoute? route = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == request.RouteId);
        IcVendorCapability? capability = catalog.VendorCapabilities.FirstOrDefault(capability =>
            capability.Id == intent.CapabilityId && capability.VendorId == intent.VendorId &&
            capability.RouteIds.Contains(request.RouteId ?? string.Empty));
        return route is null || capability is null || selection.Plan.Kind != ExperienceIds.StandardMerge ||
            route.Publication.Axes.WorkflowId != selection.Plan.Kind || !selection.Ic.IcIds.Contains(route.Publication.Axes.IcId) ||
            !route.Publication.Selections.Any(declaration => declaration.BindingId == selection.Binding.Id &&
                declaration.LayoutId == selection.Layout.Id && declaration.PlanId == selection.Plan.Id) ||
            !selection.Plan.Post.Any(step => step.Kind == IcStepKind.Integrity && step.Run == capability.Run)
            ? throw FooterError(selection, "profile.ic.vendor-footer.route-not-declared")
            : capability.Methods.FirstOrDefault(method => method.Algorithm == intent.Algorithm)
            ?? throw FooterError(selection, "profile.ic.vendor-footer.method-not-declared");
    }

    internal static IcFileResult<CompositionOperation> LowerVendorFooter(IcStep step, IcFooterInvocation declaration,
        IcFooterMethod? method, IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request, long coveredLength, int sequence)
    {
        return method is null || request.FooterIntent is not { } intent ||
            !catalog.VendorCapabilities.Any(capability => capability.Id == intent.CapabilityId && capability.Run == declaration.Id) ||
            !selection.Plan.Post.Contains(step)
            ? new IcFileResult<CompositionOperation>.Failure(new IcFileError(IcFileErrorCode.InvalidCompilation,
                step.Mark, "profile.ic.vendor-footer.intent-required"))
            : new IcFileResult<CompositionOperation>.Success(CompositionOperation.AppendVendorFooter(
                step.Id ?? declaration.Id, sequence, CompositionAddressSpaceIds.OutputImage, coveredLength,
                checked((byte)Value(HexRangeParser.ParseUnsigned(method.Code, step.Mark))), method.Algorithm,
                step.Reason ?? selection.Plan.Id));
    }

    private static IcBindingException FooterError(IcRuleSelection selection, string code)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, code)
        {
            CompilationIssues = [new CompositionIssue(code, "The vendor footer requires an explicitly declared route and method.")],
        });
    }
}
