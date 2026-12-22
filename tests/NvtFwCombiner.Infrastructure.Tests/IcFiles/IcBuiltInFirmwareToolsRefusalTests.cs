// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>All tools/admission entry points retain the capture refusal before consulting product facts.</summary>
public sealed class IcBuiltInFirmwareToolsRefusalTests
{
    /// <summary>Tool inspection reports the exact undeclared setting referenced by a step condition.</summary>
    [Fact]
    public void ToolProjectionNamesTheUndeclaredSetting()
    {
        IcTreeResourceFixture resources = new();
        IcFileSource rule = IcTreeResourceFixture.Success(resources.Source().Capture()).Files
            .First(file => file.Path == "rules/standard-merge.yaml");
        const string empty = "post: []";
        int plan = rule.Text.IndexOf("id: \"standard-merge-for-nt51919-standard-merge-256k\"", StringComparison.Ordinal);
        int post = rule.Text.IndexOf(empty, plan, StringComparison.Ordinal);
        const string conditional = """
            post:
                  -
                    kind: "integrity"
                    when:
                      fact: "setting.vendor-footers"
                      kind: "equals"
                      equals: true
                    run: "vendor-footer-for-nt51951-ab-desay-1024k"
            """;
        resources.ReplaceAndResealTree(rule.Path, rule.Text.Remove(post, empty.Length)
            .Insert(post, conditional.ReplaceLineEndings("\n")));
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareToolRequest request = new("NT51923",
            "nt51923-standard-merge-gen-flash@nt51923-standard-merge-256k",
            ImmutableDictionary<string, IcFactValue>.Empty
                .Add("tp-input", IcFactValue.String("present"))
                .Add("dp-input", IcFactValue.String("present")));

        BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> result = source.ReadToolFacts(request);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Refused>(result).Refusal;
        // The catalog loads, because no vendor route selects this plan's condition at load time.
        // Tool projection evaluates the step condition and names the undeclared setting.
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.ProjectionRejected, refusal.Kind);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
        Assert.Equal("setting.vendor-footers", error.Subject);
        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal("capability.route.unavailable", issue.Code);
        Assert.Equal("ProjectionRejected: setting.vendor-footers", issue.Message);
    }

    /// <summary>No status or product can be synthesized from an unadmitted embedded tree.</summary>
    [Fact]
    public void MissingReceiptRefusesEveryToolProductAndAdmission()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.CaptureRejected,
            "EmbeddedIcTree.Capture", CaptureRefusal: new BuiltInIcTreeRefusal(
                BuiltInIcTreeRefusalCode.MissingResource, BuiltInIcTreeSource.ReceiptName));

        Assert.Equal(expected, Refusal(source.ReadAdmissionStatus()));
        Assert.Equal(expected, Refusal(source.ReadExternalInvocation("nfc-nt51950-ab-merge-combiner-v1")));
        Assert.Equal(expected, Refusal(source.ReadPostbuildProfile("nfc.nt51925.ctrlram-postbuild-v1")));
        Assert.Equal(expected, Refusal(source.ReadTpFlashMap("NT51925", "2.0.0")));
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51925"),
            static candidate => candidate.ProcessorId == "nfc.nt51925.ctrlram-postbuild-v1");
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            static candidate => candidate.Branch == LegacyCombinerPostbuildBranch.SingleChip);
        Assert.Equal(expected, Refusal(source.ReadCtrlRamRoute(profile.ResolvePlan(selector, 1), 262144)));
        Assert.Equal(expected, Refusal(source.ReadToolFacts(new BuiltInFirmwareToolRequest(
            "NT51925", "unknown", []))));
        Assert.Equal(1, resources.ReadCount);
    }

    private static BuiltInFirmwareSourceRefusal Refusal<T>(BuiltInFirmwareSourceResult<T> result)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        _ = Assert.Throws<InvalidDataException>(() => result.Require());
        return refusal;
    }
}
