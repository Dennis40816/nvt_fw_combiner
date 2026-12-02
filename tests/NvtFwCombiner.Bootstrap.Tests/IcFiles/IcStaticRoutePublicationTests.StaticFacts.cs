// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks declared static publication facts and their fail-closed admission.</summary>
public sealed partial class IcStaticRoutePublicationTests
{
    /// <summary>Profile-wide envelope scope classifies every capacity route as dynamic.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-512k")]
    [InlineData("NT51950", "nt51950-standard-merge-1024k")]
    [InlineData("NT51951", "nt51951-standard-merge-512k")]
    [InlineData("NT51951", "nt51951-standard-merge-1024k")]
    public void ProfileEnvelopeRoutesLeaveStaticPublication(string icId, string mapId)
    {
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.StandardMerge, "selector-free", mapId);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);

        bool isDynamic = source.CreateCatalogBindings().Require().IsDynamicRoute(identity);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            source.ReadCompiledRoute(identity)).Refusal;

        Assert.True(isDynamic);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal($"Routes[{identity.RouteId}].StaticSelection", refusal.Fact);
    }

    /// <summary>Malformed facts cannot enter the typed catalog used by static publication.</summary>
    [Theory]
    [InlineData("        source-envelope-scope: ", "\"unsupported\"", ".source-envelope-scope")]
    [InlineData("        ab:", "\"invalid\"", ".ab")]
    [InlineData("        metadata-plan:", "\"invalid\"", ".metadata-plan")]
    [InlineData("            map-source:", "\"invalid\"", ".map-source")]
    [InlineData("            target-references:", "\"invalid\"", ".target-references")]
    [InlineData("          fully-symmetric: ", "\"unknown\"", ".fully-symmetric")]
    [InlineData("            binding-id: ", "\"\"", ".binding-id")]
    [InlineData("            space-id: ", "\"\"", ".space-id")]
    [InlineData("            structure-id: ", "\"\"", ".structure-id")]
    [InlineData("            purposes: ", "\"invalid\"", ".purposes")]
    [InlineData("              family: ", "\"\"", ".family")]
    [InlineData("              version: ", "\"\"", ".version")]
    [InlineData("              content-hash: ", "\"invalid\"", ".content-hash")]
    [InlineData("              map: ", "\"\"", ".map")]
    [InlineData("                target-kind: ", "\"unknown\"", ".target-kind")]
    [InlineData("                target-id: ", "\"\"", ".target-id")]
    [InlineData("            evidence-refs: ", "1", ".evidence-refs")]
    [InlineData("        static-trace:", "1", ".static-trace")]
    [InlineData("              operation-id: ", "1", ".operation-id")]
    [InlineData("              sequence: ", "\"100\"", ".sequence")]
    [InlineData("              reason: ", "1", ".reason")]
    [InlineData("              rule-id: ", "1", ".rule-id")]
    [InlineData("              issue-code: ", "1", ".issue-code")]
    [InlineData("              view-id: ", "1", ".view-id")]
    public void MalformedStaticFactIsRefused(string prefix, string value, string subject)
    {
        BuiltInIcTreeCapture capture = BuiltInIcTreeSource.Instance.Capture().Capture ??
            throw new InvalidOperationException("Expected the admitted embedded source.");
        IcFileSource source = capture.Sources.First(candidate => candidate.Path.StartsWith("catalog/", StringComparison.Ordinal) &&
            candidate.Text.Split('\n').Any(line => line.StartsWith(prefix, StringComparison.Ordinal)));
        IcFileSource[] changed = [.. capture.Sources.Select(candidate => candidate.Path == source.Path
            ? candidate with { Text = ChangeFact(candidate.Text, prefix, value) } : candidate)];

        IcFileResult<IcRuleCatalog> result = IcFileTreeLoader.Load(changed);

        IcFileError error = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(result).Error;
        Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
        Assert.NotNull(error.Subject);
        Assert.EndsWith(subject, error.Subject, StringComparison.Ordinal);
    }

    /// <summary>Missing A-bank geometry cannot be substituted with a guessed delivery range.</summary>
    [Fact]
    public void MissingABankRegionCannotProduceAdditionalDelivery()
    {
        CapabilityRouteIdentity identity = new("NT51929", ExperienceIds.AbMerge, "selector-free", "nt51929-ab-merge-512k");
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(
            CanonicalCompiledRouteInventory.Resolve(identity).Composition.V2Details.Provenance.Context, exactMatch: false);
        FirmwareRegion[] incomplete = [.. context.Geometry.Regions.Where(static region => region.RegionId != "tpa-code")];

        CompiledAdditionalDelivery[] deliveries = AbAdditionalDeliveryCompiler.Create(incomplete, context.CapacityBytes);

        Assert.Empty(deliveries);
    }

    private static string ChangeFact(string text, string prefix, string value)
    {
        string[] lines = text.Split('\n');
        int index = Array.FindIndex(lines, line => line.StartsWith(prefix, StringComparison.Ordinal));
        string childPrefix = new(' ', prefix.TakeWhile(static character => character == ' ').Count() + 1);
        int next = index + 1;
        while (next < lines.Length && lines[next].StartsWith(childPrefix, StringComparison.Ordinal))
        {
            next++;
        }
        string[] changed = [.. lines[..index], prefix.TrimEnd() + " " + value, .. lines[next..]];
        return string.Join('\n', changed);
    }

}
