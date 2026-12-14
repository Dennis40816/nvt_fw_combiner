// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcNamingConsumerTests
{
    private OutputNameResolution ResolveDateControl(string key, IcNamingConsumerCase item,
        CompiledOutputNamingRequirement naming, DateTimeOffset instant, DateTimeOffset localRunDate)
    {
        if (naming.RendererKind == CompiledOutputNameRendererKind.NormalFlashCodeV1)
        {
            // Missing metadata is intentional in this clock-only control:
            // every version has the independently declared compiled placeholder.
            return CompiledOutputNameResolver.ResolveNormal(item.Product.V2Details.Provenance.Context.MemberId,
                naming, naming.FileNameTemplate, false, null, [], instant,
                markUnverified: UnverifiedCandidateOutputName.Applies(item.Product), runDateLocal: localRunDate);
        }
        // This control removes all version observations, not the DP contract. Dummy is a known DP value.
        IcNamingConsumerCase control = item.Product.V2Details.InputContract.SpaceBindings.Any(static binding =>
                binding.AddressSpaceId == CompositionAddressSpaceIds.DpAbInput)
            ? item
            : fixture.Cases[key[..key.LastIndexOf("|without=", StringComparison.Ordinal)]];
        NamingExecution execution = ExecuteConsumer(control, naming, instant);
        return CompiledOutputNameResolver.Resolve(execution.Composition, naming.FileNameTemplate,
            false, execution.Publication?.Inspection, execution.Publication?.Admission,
            new Dictionary<string, byte[]>(StringComparer.Ordinal), [], instant, runDateLocal: localRunDate);
    }

    private static string RenderLocalName(IcNamingConsumerCase item, OutputNameTokenValue[] values)
    {
        string name = CompiledOutputNameResolver.ResolveTemplate(item.Selection.Naming.Template, values);
        return UnverifiedCandidateOutputName.Applies(item.Product) ? UnverifiedCandidateOutputName.Apply(name) : name;
    }

    private static string DateNamePin(string key)
    {
        // Complete, independently pinned names per exact inventory selection.
        // No prefix matching, date replacement or value taken from a resolver.
        Dictionary<string, string> pins = new(StringComparer.Ordinal)
        {
            ["route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k|nt51917-standard-merge-gen-flash-alias@nt51927-standard-merge-256k|nt51927-standard-merge-256k-nt51917-standard-merge-gen-flash-alias|standard-merge-for-nt51919-standard-merge-256k"] = "NT51917_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|nt51919-ab-merge-alias@nt51919-ab-merge-512k|nt51919-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "NT51919_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k|nt51919-ab-merge-alias@nt51919-ab-merge-512k|nt51919-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "NT51919_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k|nt51919-standard-merge-gen-flash-alias@nt51919-standard-merge-256k|nt51919-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51919_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k|nt51923-standard-merge-gen-flash@nt51923-standard-merge-256k|nt51923-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51923_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k|nt51925-standard-merge-gen-flash@nt51925-standard-merge-256k|nt51925-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51925_FlashCode_DxxxxTxxxx_20260729_UNVERIFIED.bin",
            ["route-7-nt51925-14-standard-merge-13-selector-free-22-nt51925-common-fw-256k|nt51925-standard-merge-gen-flash@nt51925-standard-merge-fw2-256k|nt51925-standard-merge-fw2-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51925_FlashCode_DxxxxTxxxx_20260729_UNVERIFIED.bin",
            ["route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k|nt51926-standard-merge-gen-flash@nt51926-standard-merge-256k|nt51926-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51926_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k|nt51927-standard-merge-gen-flash@nt51927-standard-merge-256k|nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash|standard-merge-for-nt51919-standard-merge-256k"] = "NT51927_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-256k|nt51928-standard-merge-256k|standard-merge-for-nt51928-standard-merge-256k"] = "NT51928_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-512k|nt51928-standard-merge-512k|standard-merge-for-nt51928-standard-merge-512k"] = "NT51928_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k|nt51928-standard-merge-gen-flash@nt51928-standard-merge-512k|nt51928-standard-merge-512k|standard-merge-for-nt51928-standard-merge-512k|with=ldc-input"] = "NT51928_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|nt51929-ab-merge@nt51929-ab-merge-512k|nt51929-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "NT51929_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k|nt51929-ab-merge@nt51929-ab-merge-512k|nt51929-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "NT51929_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k|nt51929-standard-merge-gen-flash@nt51929-standard-merge-256k|nt51929-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51929_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|nt51932-ab-merge@nt51932-ab-merge-512k|nt51932-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1"] = "NT51932_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k|nt51932-ab-merge@nt51932-ab-merge-512k|nt51932-ab-merge-512k-ab-merge-ic-count1|ab-merge-for-nt51919-ab-merge-512k-ab-merge-ic-count1|without=dp-ab-input"] = "NT51932_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k|nt51932-standard-merge-gen-flash@nt51932-standard-merge-256k|nt51932-standard-merge-256k|standard-merge-for-nt51919-standard-merge-256k"] = "NT51932_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks|without=dp-ab-input"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps|nt51950-ab-merge@nt51950-ab-merge-512k@format=desay|nt51950-ab-merge-512k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-512k-ab-merge-banks"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks|without=dp-ab-input"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps|nt51950-ab-merge-cascade@nt51950-ab-merge-1024k@format=desay|nt51950-ab-merge-1024k-ab-merge-banks|ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks"] = "NT51950_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-1024k|nt51950-standard-merge-1024k|standard-merge-for-nt51950-standard-merge-256k"] = "NT51950_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-256k|nt51950-standard-merge-256k|standard-merge-for-nt51950-standard-merge-256k"] = "NT51950_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k|nt51950-standard-merge-dp-perspective@nt51950-standard-merge-512k|nt51950-standard-merge-512k|standard-merge-for-nt51950-standard-merge-256k"] = "NT51950_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks"] = "NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|with=ldc-input"] = "NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input"] = "NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|without=dp-ab-input|with=ldc-input"] = "NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k|nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay|nt51951-ab-merge-1024k-ab-merge-ic-count1-banks|ab-merge-for-nt51951-ab-merge-1024k-ab-merge-ic-count1-banks"] = "NT51951_FlashCode_A_DxxxxTxxxx_B_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k|nt51951-standard-merge-1024k|standard-merge-for-nt51951-with-ldc|with=ldc-input"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k|nt51951-standard-merge-256k|standard-merge-for-nt51951-256k-with-ldc"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k|nt51951-standard-merge-256k|standard-merge-for-nt51951-256k-with-ldc|with=ldc-input"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
            ["route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k|nt51951-standard-merge-dp-perspective@nt51951-standard-merge-512k|nt51951-standard-merge-512k|standard-merge-for-nt51951-with-ldc|with=ldc-input"] = "NT51951_FlashCode_DxxxxTxxxx_20260729.bin",
        };
        Assert.Equal(38, pins.Count);
        return pins[key];
    }
}
