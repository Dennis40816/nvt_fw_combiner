// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

internal static class IcRuleBankTestSupport
{
    // Share the immutable catalog to avoid loading the entire IC tree for each test.
    private static readonly Lazy<IcRuleCatalog> SharedCatalog = new(static () =>
        IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot())));

    internal static IcRuleCatalog Catalog()
    {
        return SharedCatalog.Value;
    }

    internal static IcRuleSelection Select(IcRuleCatalog catalog, string ic, string binding, int count = 1)
    {
        Dictionary<string, IcFactValue> facts = new(StringComparer.Ordinal)
        {
            ["dp-ab-input"] = IcFactValue.Boolean(true),
            ["tp-a-input"] = IcFactValue.Boolean(true),
            ["tp-b-input"] = IcFactValue.Boolean(true),
            ["reference-base"] = IcFactValue.Boolean(true),
            ["ctrlram-source"] = IcFactValue.Boolean(true),
            ["fields.common-fw-version"] = IcFactValue.String("1.0.0"),
            ["fields.nt51950-partial-family-ab-event-buffer"] = IcFactValue.String("common"),
            ["ic-count"] = IcFactValue.Integer(count),
        };
        return IcFileAssertions.Success(IcRuleSelector.Select(catalog, ic, binding, facts));
    }

    internal static IcResolvedProcessor Processor(V2RuntimeReferenceReplacePostbuildPolicy? policy = null)
    {
        ExternalProcessorProtocolCommand command = new("synthetic-command", ["--synthetic"], [], false);
        ExternalProcessorProtocolPlan protocol = new("synthetic", "work.bin", [command]);
        return new IcResolvedProcessor("synthetic-processor", "synthetic-tool", protocol, OverlapPolicy.ReplaceExisting, policy);
    }

    // Pure admission tests use a declaration-shaped test double. Bootstrap tests
    // independently resolve the real closed host catalog, never expected ranges.
    internal static IcResolvedProcessor ManifestProcessor(IcExternalInvocation declaration)
    {
        IcToolParameters parameters = declaration.Commands[0].Parameters;
        string binding = declaration.ToolId + "-" + declaration.Tool.Version;
        return new IcResolvedProcessor(declaration.InvocationId, binding, null, OverlapPolicy.ReplaceExisting)
        {
            ManifestInvocation = new IcResolvedManifestInvocation(declaration.InvocationId, binding,
                declaration.ToolId, declaration.Tool, parameters.Family,
                [parameters.Mode, parameters.Crc!,
                 .. parameters.ArtifactOrder.Select(static id => "{staging.artifact." + id + "}"),
                 "{staging.outputBin}", "0x" + parameters.BOffset.GetValueOrDefault().ToString("X", CultureInfo.InvariantCulture)]),
        };
    }

    internal static IcRuleCompileRequest MergeRequest(IcRuleSelection selection, IcRuleCatalog? catalog = null)
    {
        ImmutableArray<IcResolvedInput> inputs = [.. selection.Plan.UsesInputs.Select(slot =>
        {
            IcInput declaration = selection.Layout.Inputs[slot];
            long length = slot == "dp-ab-input" ? selection.Layout.Size.Length!.Value
                : declaration.MinimumLength ?? declaration.Sizes.Min();
            return new IcResolvedInput(slot, slot, length);
        })];
        ImmutableDictionary<string, IcResolvedProcessor> processors = selection.Plan.Steps
            .Where(static step => step.Kind == IcStepKind.Integrity)
            .ToImmutableDictionary(static step => step.Run!, step =>
                ManifestProcessor((IcExternalInvocation)(catalog ?? Catalog()).Invocations[step.Run!]), StringComparer.Ordinal);
        return new IcRuleCompileRequest(inputs, [], processors);
    }
}
