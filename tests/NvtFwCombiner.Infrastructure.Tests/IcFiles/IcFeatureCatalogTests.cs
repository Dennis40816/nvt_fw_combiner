// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Exercises the embedded table through the production loader and IC publication.</summary>
public sealed class IcFeatureCatalogTests
{
    private const string Table = "catalog/customizations.yaml";

    /// <summary>Each feature is declared once and every named IC belongs to the admitted tree.</summary>
    [Fact]
    public void CatalogProjectsAllFeaturesOntoDeclaredMembers()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcRuleCatalog catalog = source.Catalog.Require();
        string[] members = [.. catalog.Ics.Values.SelectMany(static facts => facts.IcIds)];
        FeatureDefinition[] features = [.. catalog.Ics.Values.SelectMany(static facts => facts.FeaturesByIc.Values)
            .SelectMany(static rows => rows).Distinct()];

        Assert.Equal(17, features.Length);
        Assert.Equal(features.Length, features.Select(static feature => feature.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(features, feature =>
        {
            Assert.All(feature.Ics.Where(static ic => ic != "*"), ic => Assert.Contains(ic, members));
            Assert.All(feature.ByIc.Keys, ic => Assert.Contains(ic, members));
        });
        Assert.Equal<string>(
            ["Nfc928LdcLayout", "Nfc951LdcPaste", "NfcBankReferenceRebase", "NfcCtrlRamReplace",
                "NfcDiffDlmPreservation", "NfcExclusiveMerge", "NfcFirmwareConfigBackup", "NfcHeaderIntegrity",
                "NfcTpHeaderRelocation"],
            features.Where(static feature => feature.Owner == "NVT" && feature.DefaultEnabled is null)
                .Select(static feature => feature.Id).Order(StringComparer.Ordinal));
        FeatureCatalog publication = source.Publication.Features;
        foreach (string ic in members)
        {
            FeatureState footer = Assert.Single(publication.For(ic, FeatureScope.Input),
                static state => state.Definition.Id == "NfcInxFooter");
            Assert.Same(footer, Assert.Single(publication.For(ic, FeatureScope.FlashOutput),
                static state => state.Definition.Id == "NfcInxFooter"));
            Assert.Equal(catalog.PublishedRoutes.Any(route => route.Publication.Axes.IcId == ic), footer.Enabled);
            Assert.Equal("INX", footer.Definition.Owner);
            Assert.Equal(new InxFooterPolicy(true, false, true, "INX", true), footer.Definition.Footer);
        }
        Assert.Empty(publication.For("NT51999", FeatureScope.Input));
        Assert.Empty(publication.For("NT51950", FeatureScope.Naming));
        Assert.Equal("NfcLdcVersionNaming", Assert.Single(publication.For("NT51951", FeatureScope.Naming)).Definition.Id);
    }

    /// <summary>Production options require both feature eligibility and a vendor-declared workflow.</summary>
    [Theory]
    [InlineData("NT51929", "standard-merge", true)]
    [InlineData("NT51929", "ab-merge", true)]
    [InlineData("NT51929", ExperienceIds.GeneralMerge, true)]
    [InlineData("NT51929", "ctrlram-replace", true)]
    [InlineData("NT51925", ExperienceIds.GeneralMerge, false)]
    public void VendorSectionFollowsDeclaredFlowAndFeature(string ic, string workflow, bool declared)
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        // A combination that publishes no route has nothing to offer.
        string route = source.Catalog.Require().PublishedRoutes.FirstOrDefault(item =>
            item.Publication.Axes.IcId == ic && item.Publication.Axes.WorkflowId == workflow &&
            !item.RouteId.Contains("-tp-work", StringComparison.Ordinal))?.RouteId ?? "route-not-published";
        Assert.Equal(declared, source.ReadVendorOptions(route).Vendors.Count > 0);
        IcTreeResourceFixture fixture = new();
        string table = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + Table]);
        fixture.ReplaceAndResealTree(Table, table.Replace(ic + ": true", ic + ": false", StringComparison.Ordinal));
        IcBuiltInFirmwareSource disabled = new(fixture.Source());
        Assert.Empty(disabled.ReadVendorOptions(route).Vendors);
    }

    /// <summary>IC defaults affect only optional features on the named member, including members sharing a file.</summary>
    [Fact]
    public void RequiredStaysOnAndOptionalOverrideStaysLocal()
    {
        IcTreeResourceFixture fixture = new();
        fixture.ReplaceAndResealTree(Table, """
            schema-version: 1
            routes: []
            features:
              -
                id: "NfcTpHeaderRelocation"
                owner: "NVT"
                scopes: ["plan"]
                ics: ["NT51919", "NT51929"]
                default: "required"
              -
                id: "NfcMergeFill"
                owner: "NVT"
                scopes: ["plan", "settings"]
                ics: ["*"]
                default: true
                by-ic:
                  NT51929: false
            """);

        FeatureCatalog features = new IcBuiltInFirmwareSource(fixture.Source()).Publication.Features;
        FeatureState required = Assert.Single(features.For("NT51929", FeatureScope.Plan),
            static state => state.Definition.Id == "NfcTpHeaderRelocation");
        Assert.Null(required.Definition.DefaultEnabled);
        Assert.Empty(required.Definition.ByIc);
        Assert.True(required.Enabled);
        Assert.False(required.DisabledByUser);
        Assert.False(Assert.Single(features.For("NT51929", FeatureScope.Settings)).Enabled);
        Assert.True(Assert.Single(features.For("NT51919", FeatureScope.Settings)).Enabled);
        Assert.Equal("NfcMergeFill", Assert.Single(features.For("NT51932", FeatureScope.Plan)).Definition.Id);
    }

    /// <summary>Closed schema errors, duplicate IDs and dangling IC references retain their source and subject.</summary>
    [Theory]
    [InlineData("default: false", "default: false\n    unknown: true", (int)IcFileErrorCode.UnknownField, "$.features[0].unknown")]
    [InlineData("prompt-each-output:", "unknown: true\n      prompt-each-output:", (int)IcFileErrorCode.UnknownField, "$.features[0].footer.unknown")]
    [InlineData("\"flash-output\"", "\"unknown\"", (int)IcFileErrorCode.InvalidField, "$.features[0].scopes[1]")]
    [InlineData("NfcTpSvnDisplay", "NfcEventBufferNames", (int)IcFileErrorCode.DuplicateId, "NfcEventBufferNames")]
    [InlineData("NT51928", "NT51999", (int)IcFileErrorCode.DanglingReference, "NT51999")]
    [InlineData("NT51917: true", "NT51999: true", (int)IcFileErrorCode.DanglingReference, "NT51999")]
    [InlineData("default: \"required\"", "default: \"required\"\n    by-ic:\n      NT51929: false", (int)IcFileErrorCode.InvalidField, "NfcTpHeaderRelocation")]
    public void InvalidDeclarationIsLocated(string before, string after, int code, string subject)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        IcTreeResourceFixture fixture = new();
        string table = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + Table]);
        fixture.ReplaceAndResealTree(Table, table.Replace(before, after, StringComparison.Ordinal));
        IcBuiltInFirmwareSource source = new(fixture.Source());

        IcFileError error = Assert.IsType<IcFileError>(
            Assert.IsType<BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused>(source.Catalog).Refusal.IcError);
        Assert.Equal((IcFileErrorCode)code, error.Code);
        Assert.Equal(Table, error.SourcePath);
        Assert.Equal(subject, error.Subject);
    }
}
