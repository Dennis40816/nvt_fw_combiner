using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Composition;

/// <summary>Preserves the complete external JSON for a committed bundle.</summary>
public sealed class CompositionBundleReportJsonTests
{
    /// <summary>The report retains the promoted names, ordered manifest and additional delivery range.</summary>
    [Fact]
    public void CompleteBundleReportPreservesExactJson()
    {
        byte[] output = [9, 8, 7, 6];
        string primaryHash = TestSha256.Compute(output);
        string additionalHash = TestSha256.Compute(output.AsSpan(0, 2));
        string sourceHash = TestSha256.Compute([7]);
        CompositionRunReport report = new(
            "run", "profile", "1.0.0", "ic", "mode", "ab-merge", CompositionKind.Merge,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch,
            [new("dp", "input", 1, sourceHash, "flash.bin")], [], [], [],
            new OutputArtifactSummary("flash.bin", 4, primaryHash, committed: true),
            deliveryArtifacts: [new("ab-a-flashcode", "flash_1.bin", 2, additionalHash, true, new ByteRange(0, 2))],
            bundleDelivery: new("bundle_1",
            [
                new("output", null, "flash.bin", 4, primaryHash),
                new("additional-delivery", "ab-a-flashcode", "flash_1.bin", 2, additionalHash),
                new("intermediate", "ab-dummy-dp", "tpfw.bin", 3, TestSha256.Compute([1, 2, 3])),
                new("source", "dp", "flash_2.bin", 1, sourceHash),
            ]));
        CompositionRunResult result = new(CompositionExecutionStatus.Succeeded, output, report, "committed",
            null, null, null, null);

        const string expected = """
            {
              "RunId": "run",
              "ProfileId": "profile",
              "ProfileVersion": "1.0.0",
              "IcId": "ic",
              "ModeId": "mode",
              "ExperienceId": "ab-merge",
              "CompositionKind": "Merge",
              "StartedAtUtc": "1970-01-01T00:00:00+00:00",
              "CompletedAtUtc": "1970-01-01T00:00:00+00:00",
              "Inputs": [
                {
                  "AddressSpaceId": "dp",
                  "ArtifactId": "input",
                  "Size": 1,
                  "Sha256": "ca358758f6d27e6cf45272937977a748fd88391db679ceda7dc7bf1f005ee879",
                  "OriginalFileName": "flash.bin"
                }
              ],
              "Operations": [],
              "Mutations": [],
              "Issues": [],
              "Output": {
                "FileName": "flash.bin",
                "Size": 4,
                "Sha256": "63d987d1c6d69751c17297f410f5b3547a65d096a8993b35bcb4f9cad054f176",
                "Committed": true
              },
              "OutputDifferences": [],
              "CompilationFingerprint": null,
              "Validations": [],
              "OutputNaming": null,
              "DeliveryArtifacts": [
                {
                  "DeliveryKind": "ab-a-flashcode",
                  "FileName": "flash_1.bin",
                  "Size": 2,
                  "Sha256": "4674d5929bf80d90d5d455d37bd530ca60bdf6a870c7014d92b529a89c4c4e95",
                  "Committed": true,
                  "SourceRange": {
                    "Start": 0,
                    "Length": 2,
                    "EndExclusive": 2
                  }
                }
              ],
              "BundleDelivery": {
                "ResolvedDirectory": "bundle_1",
                "Artifacts": [
                  {
                    "Role": "output",
                    "BindingId": null,
                    "DeliveredFileName": "flash.bin",
                    "Size": 4,
                    "Sha256": "63d987d1c6d69751c17297f410f5b3547a65d096a8993b35bcb4f9cad054f176"
                  },
                  {
                    "Role": "additional-delivery",
                    "BindingId": "ab-a-flashcode",
                    "DeliveredFileName": "flash_1.bin",
                    "Size": 2,
                    "Sha256": "4674d5929bf80d90d5d455d37bd530ca60bdf6a870c7014d92b529a89c4c4e95"
                  },
                  {
                    "Role": "intermediate",
                    "BindingId": "ab-dummy-dp",
                    "DeliveredFileName": "tpfw.bin",
                    "Size": 3,
                    "Sha256": "039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81"
                  },
                  {
                    "Role": "source",
                    "BindingId": "dp",
                    "DeliveredFileName": "flash_2.bin",
                    "Size": 1,
                    "Sha256": "ca358758f6d27e6cf45272937977a748fd88391db679ceda7dc7bf1f005ee879"
                  }
                ]
              }
            }
            """;

        Assert.Equal(expected.ReplaceLineEndings(), CompositionRunReportJson.Serialize(result));
    }
}
