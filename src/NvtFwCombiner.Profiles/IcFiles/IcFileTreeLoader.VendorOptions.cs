// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcFooterMethod(string Code, string Algorithm, long DigestLength, string DigestEncoding);

internal sealed record IcFooterVerification(string IcId, string WorkflowId, ImmutableArray<string> Methods);

internal sealed record IcVendorCapability(
    string Id, string VendorId, string Run,
    ImmutableArray<string> RouteIds, ImmutableArray<IcFooterMethod> Methods)
{
    internal string VendorKind { get; init; } = string.Empty;
    internal string VendorDisplayName { get; init; } = string.Empty;
    internal ImmutableArray<IcFooterVerification> VerifiedCombinations { get; init; } = [];
}

internal static partial class IcFileTreeLoader
{
    internal static ImmutableArray<IcVendorCapability> BindVendorOptions(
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
                _ = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == routeId)
                    ?? throw Error(node, IcFileErrorCode.DanglingReference, routeId);
            }
            ImmutableArray<IcFooterVerification> verified = [.. Items(node, "verified-combinations").Select(row =>
                new IcFooterVerification(Text(row, "ic"), Text(row, "workflow"), Strings(row, "methods")))];
            foreach (IcFooterVerification combination in verified)
            {
                if (!catalog.PublishedRoutes.Any(route => routeIds.Contains(route.RouteId) &&
                    route.Publication.Axes.IcId == combination.IcId && route.Publication.Axes.WorkflowId == combination.WorkflowId) ||
                    combination.Methods.Any(algorithm => !methods.Any(method => method.Algorithm == algorithm)))
                {
                    throw Error(node, IcFileErrorCode.DanglingReference, "verified-combinations");
                }
            }
            YamlNode vendor = Find(vendors, vendorId, node);
            capabilities.Add(new IcVendorCapability(Text(node, "id"), vendorId, run, routeIds, methods)
            {
                VendorKind = Text(vendor, "kind"),
                VendorDisplayName = Text(vendor, "display-name"),
                VerifiedCombinations = verified,
            });
        }
        return capabilities.ToImmutable();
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
