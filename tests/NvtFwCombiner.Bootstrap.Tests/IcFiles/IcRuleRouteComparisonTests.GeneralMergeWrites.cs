// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares Customized Merge writes with the stored V2 results.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Every admitted IC preserves user header bytes and leaves all unmapped bytes at the requested fill.</summary>
        [Theory]
        [MemberData(nameof(GeneralMergeFillCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task GeneralMergeHeaderAndLastBytePublicHostsMatchV2(string routeId, byte fillByte)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            const int capacity = 0x10000;
            byte[] source = [.. Enumerable.Range(0, 0x800).Select(static index => checked((byte)(index % 251)))];
            byte[] original = [.. source];
            ExplicitMapping[] mappings =
            [
                new ExplicitMapping("low-header", 1, ExplicitMappingOperationKind.CopyRange,
                    "source-1", new ByteRange(0x10, 0x400), CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(0, 0x400), OverlapPolicy.Reject, 1, "User header mapping"),
                new ExplicitMapping("header-7000", 2, ExplicitMappingOperationKind.CopyRange,
                    "source-1", new ByteRange(0x420, 0x200), CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(0x7000, 0x200), OverlapPolicy.Reject, 1, "User header mapping"),
                new ExplicitMapping("header-a100", 3, ExplicitMappingOperationKind.CopyRange,
                    "source-1", new ByteRange(0x630, 0x100), CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(0xA100, 0x100), OverlapPolicy.Reject, 1, "User header mapping"),
                new ExplicitMapping("last-byte", 4, ExplicitMappingOperationKind.CopyRange,
                    "source-1", new ByteRange(0x740, 1), CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(capacity - 1, 1), OverlapPolicy.Reject, 1, "User final-byte mapping"),
            ];
            string icId = Comparison.RouteIdentity(routeId).IcId;
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(capacity, fillByte),
                [new V2ExplicitMappingInputBinding("source-1", "source", source.Length)], mappings);
            byte[] expected = [.. Enumerable.Repeat(fillByte, capacity)];
            source.AsSpan(0x10, 0x400).CopyTo(expected.AsSpan(0, 0x400));
            source.AsSpan(0x420, 0x200).CopyTo(expected.AsSpan(0x7000, 0x200));
            source.AsSpan(0x630, 0x100).CopyTo(expected.AsSpan(0xA100, 0x100));
            expected[^1] = source[0x740];

            JsonObject stored = StoredGeneralMergeExpectations.Get(nameof(GeneralMergeHeaderAndLastBytePublicHostsMatchV2),
                $"route={routeId};fill={fillByte}");
            CompiledComposition compiled = Comparison.Products.DynamicSource.CompileLogicalOutput(icId, request).Require();
            CompositionExecutionResult actual = CompositionEngine.Execute(compiled.Plan,
                new CompositionExecutionInput(new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["source-1"] = source }));

            Assert.Empty(compiled.V2Details.Provenance.ValidationRequirements);
            Assert.Equal(4, compiled.Plan.OrderedOperations.Count);
            Assert.All(compiled.Plan.OrderedOperations,
                static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));
            Assert.Equal(CompositionExecutionStatus.Succeeded, actual.Status);
            Assert.Empty(actual.Issues);
            GoldenAssert.AssertEqualsGolden(expected, actual.OutputBytes.ToArray());
            Assert.Equal(IcRuleComparisonProducts.HashBytes(expected), IcRuleComparisonProducts.HashBytes(actual.OutputBytes.Span));
            Assert.Equal(mappings.Select(static mapping => (mapping.MappingId, mapping.TargetSpaceId, mapping.TargetRange)),
                actual.Mutations.Select(static mutation => (mutation.OperationId, mutation.TargetSpaceId, mutation.TargetRange)));
            GoldenAssert.AssertEqualsGolden(original, source);
            StoredGeneralMergeExpectations.Equal(stored, "rulePlanFingerprint", CompiledComposition.FingerprintRulePlan(compiled.Plan));
            StoredGeneralMergeExpectations.Equal(stored, "eligibility", compiled.Eligibility.ToString());
            StoredGeneralMergeExpectations.Equal(stored, "icId", icId);
            StoredGeneralMergeExpectations.Equal(stored, "operationCount", compiled.Plan.OrderedOperations.Count);
            StoredGeneralMergeExpectations.Equal(stored, "validationRequirementCount", compiled.V2Details.Provenance.ValidationRequirements.Count);
            StoredGeneralMergeExpectations.Equal(stored, "engineStatus", actual.Status.ToString());
            StoredGeneralMergeExpectations.Equal(stored, "engineOutput", new
            {
                length = actual.OutputBytes.Length,
                sha256 = CanonicalSha256.Compute(actual.OutputBytes.Span),
            });
            StoredGeneralMergeExpectations.Equal(stored, "engineMutations", actual.Mutations);

            await Comparison.AssertGeneralMergeWriteHostsEqualAsync(icId, request, source, expected, stored);
        }
    }
}
