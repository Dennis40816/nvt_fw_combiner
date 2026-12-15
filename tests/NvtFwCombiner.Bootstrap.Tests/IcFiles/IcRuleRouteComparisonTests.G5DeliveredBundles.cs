// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends delivered-bundle coverage using the existing V2 oracle and delivery comparer.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Host publication history is independent, while every configuration content field remains exact.</summary>
        [Theory]
        [InlineData("FormatId")]
        [InlineData("DisplayName")]
        [InlineData("ConfigurationSourceSha256")]
        [InlineData("FamilyId")]
        [InlineData("FamilyVersion")]
        [InlineData("FamilyContentHash")]
        public void G5ReportComparisonRetainsFormatContentAcrossHostGenerations(string field)
        {
            ArgumentNullException.ThrowIfNull(field);
            (JsonObject expected, ResolvedCapability expectedPublication) = G5GenerationReport(7);
            (JsonObject actual, ResolvedCapability actualPublication) = G5GenerationReport(4);
            DeliveredReportComparison.AssertEqual(DeliveredReportComparison.NormalizeDeliveredReport(expected, expectedPublication),
                DeliveredReportComparison.NormalizeDeliveredReport(actual, actualPublication), "Report");
            Assert.Equal(7L, expected["AbMergeFormat"]!["ConfigurationGeneration"]!.GetValue<long>());
            Assert.Equal(4L, actual["AbMergeFormat"]!["ConfigurationGeneration"]!.GetValue<long>());
            _ = Assert.ThrowsAny<XunitException>(() => DeliveredReportComparison.AssertEqual(expected, actual, "Report"));

            actual["AbMergeFormat"]![field] = "changed";

            _ = Assert.ThrowsAny<XunitException>(() =>
                DeliveredReportComparison.AssertEqual(DeliveredReportComparison.NormalizeDeliveredReport(expected, expectedPublication),
                    DeliveredReportComparison.NormalizeDeliveredReport(actual, actualPublication), "Report"));
        }

        /// <summary>A null or unpublished generation cannot be hidden by provenance normalization.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData(0L)]
        [InlineData(-1L)]
        public void G5ReportComparisonRejectsUnpublishedGeneration(long? generation)
        {
            (JsonObject report, ResolvedCapability publication) = G5GenerationReport(generation);

            _ = Assert.ThrowsAny<XunitException>(() => DeliveredReportComparison.NormalizeDeliveredReport(report, publication));
        }
    }

    private static (JsonObject Report, ResolvedCapability Publication) G5GenerationReport(long? generation)
    {
        ResolvedCapability publication = BootstrapTestHost.Services.Catalog.GetCurrentSnapshot().Capabilities[0];
        JsonObject report = new()
        {
            ["CompilationFingerprint"] = publication.CompiledComposition.CompilationFingerprint,
            ["Capability"] = new JsonObject { ["CapabilityFingerprint"] = publication.CapabilityFingerprint },
            ["RunId"] = "ab-merge-build-20261204-aabb",
            ["Operations"] = new JsonArray(),
            ["AbMergeFormat"] = new JsonObject
            {
                ["ConfigurationGeneration"] = generation,
                ["FormatId"] = "common",
                ["DisplayName"] = "Common",
                ["ConfigurationSourceSha256"] = "same-configuration",
                ["FamilyId"] = "same-family",
                ["FamilyVersion"] = "same-version",
                ["FamilyContentHash"] = "same-family-content",
            },
        };
        return (report, publication);
    }

}
