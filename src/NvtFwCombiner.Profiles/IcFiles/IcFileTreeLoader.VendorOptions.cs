// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcVendor(string Id, string Kind, string DisplayName);

internal sealed record IcFooterMethod(string Code, string Algorithm, long DigestLength, string DigestEncoding);

internal sealed record IcVendorCapability(
    string Id, string VendorId, string Type, string Run,
    ImmutableArray<string> RouteIds, ImmutableArray<IcFooterMethod> Methods);

internal static partial class IcFileTreeLoader
{
    internal static IcRuleCatalog BindVendorOptions(
        IcRuleCatalog catalog, ImmutableDictionary<string, YamlMapping> documents)
    {
        YamlMapping[] declarations = [.. documents.Where(static pair => pair.Key.StartsWith("catalog/", StringComparison.Ordinal))
            .OrderBy(static pair => pair.Key, StringComparer.Ordinal).Select(static pair => pair.Value)];
        YamlNode[] vendorNodes = [.. declarations.SelectMany(static node => Items(node, "vendors"))];
        ImmutableDictionary<string, YamlNode> vendors = Index(vendorNodes);
        YamlNode[] capabilityNodes = [.. declarations.SelectMany(static node => Items(node, "vendor-capabilities"))];
        _ = Index(capabilityNodes);
        ImmutableArray<IcVendorCapability>.Builder capabilities = ImmutableArray.CreateBuilder<IcVendorCapability>();
        foreach (YamlNode node in capabilityNodes)
        {
            string vendorId = Text(node, "vendor");
            _ = Find(vendors, vendorId, node);
            string run = Text(node, "run");
            if (Find(catalog.Invocations, run, node) is not IcFooterInvocation)
            {
                throw Error(node, IcFileErrorCode.InvalidField, run);
            }
            ImmutableArray<IcFooterMethod> methods = ReadFooterMethods(documents, Text(node, "method-table"), node);
            if (methods.Select(static method => method.Algorithm).Distinct(StringComparer.Ordinal).Count() != methods.Length)
            {
                throw Error(node, IcFileErrorCode.DuplicateId, "algorithm");
            }
            ImmutableArray<string> routeIds = Strings(node, "route-refs");
            foreach (string routeId in routeIds)
            {
                IcPublishedRoute route = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == routeId)
                    ?? throw Error(node, IcFileErrorCode.DanglingReference, routeId);
                if (route.Publication.Axes.WorkflowId != ExperienceIds.StandardMerge)
                {
                    throw Error(node, IcFileErrorCode.InvalidField, routeId);
                }
                foreach (IcCatalogSelectionDeclaration declaration in route.Publication.Selections)
                {
                    IcRuleSelection selection = Value(IcRuleSelector.Select(catalog, route.Publication.Axes.IcId,
                        declaration.BindingId, declaration.Facts));
                    if (!selection.Plan.Post.Any(step => step.Kind == IcStepKind.Integrity && step.Run == run))
                    {
                        throw Error(node, IcFileErrorCode.DanglingReference, run);
                    }
                }
            }
            capabilities.Add(new IcVendorCapability(Text(node, "id"), vendorId, Text(node, "type"), run, routeIds, methods));
        }
        return catalog with
        {
            Vendors = [.. vendorNodes.Select(node => new IcVendor(Text(node, "id"), Text(node, "kind"), Text(node, "display-name")))],
            VendorCapabilities = capabilities.ToImmutable(),
        };
    }

    private static ImmutableArray<IcFooterMethod> ReadFooterMethods(
        ImmutableDictionary<string, YamlMapping> documents, string path, YamlNode node)
    {
        YamlMapping table = Find(documents, path, node);
        return OptionalText(table, "tool") != "integrity-methods"
            ? throw Error(node, IcFileErrorCode.DanglingReference, "integrity-methods")
            : [.. Items(table, "methods").Select(method => new IcFooterMethod(Text(method, "method"), Text(method, "algorithm"),
                Integer(Required(method, "digest-length")), Text(method, "digest-encoding")))];
    }
}
