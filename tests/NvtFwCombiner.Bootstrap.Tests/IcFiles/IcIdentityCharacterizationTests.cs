// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>
/// Records which published identities move today when IC source text or the build receipt changes.
/// These tests describe current behavior; splitting the identity must change them on purpose.
/// The rule plan fingerprint stands for the output bytes, which the public goldens guard.
/// </summary>
public sealed class IcIdentityCharacterizationTests
{
    private const string StandardMerge923 =
        "route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k";
    private const string CtrlRam923 =
        "route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k";
    private const string Customized923 = "route-7-nt51923-16-customized-merge-14-not-applicable-7-generic";
    private const string StandardMerge926 =
        "route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k";

    private static readonly Lazy<IcBuiltInFirmwareSource> Unchanged =
        new(static () => new IcBuiltInFirmwareSource(new IcTreeResourceFixture().Source()));

    // Only free text in another IC's document: nothing NT51923 compiles from it.
    private static readonly Lazy<IcBuiltInFirmwareSource> OtherIcTextChanged = new(static () =>
        IcTreeResourceFixture.Changed(
            "Rule-scoped V2 preservation proof for nt51929-ab-merge: ",
            "Reworded preservation proof for nt51929-ab-merge: ",
            "ic/nt51929.yaml"));

    private static readonly Lazy<IcBuiltInFirmwareSource> UnitHash923Changed = new(static () =>
    {
        IcTreeResourceFixture fixture = new();
        fixture.EditReceipt(
            static receipt => receipt["UnitHashes"]!["NT51923"] = new string('a', 64));
        return new IcBuiltInFirmwareSource(fixture.Source());
    });

    /// <summary>Another IC's text keeps the map-bound capability and plan but moves the compilation.</summary>
    [Fact]
    public void OtherIcTextKeepsStandardMergeCapabilityButMovesCompilation()
    {
        CanonicalCompiledRoute before = Compiled(Unchanged.Value, StandardMerge923);
        CanonicalCompiledRoute after = Compiled(OtherIcTextChanged.Value, StandardMerge923);

        Assert.Equal(before.CapabilityFingerprint, after.CapabilityFingerprint);
        Assert.Equal(RulePlan(before), RulePlan(after));
        Assert.NotEqual(before.Composition.CompilationFingerprint, after.Composition.CompilationFingerprint);
    }

    /// <summary>CtrlRAM Replace binds the whole source tree, so another IC's text moves its capability.</summary>
    [Fact]
    public void OtherIcTextMovesCtrlRamCapability()
    {
        Assert.NotEqual(Capability(Unchanged.Value, CtrlRam923), Capability(OtherIcTextChanged.Value, CtrlRam923));
    }

    /// <summary>Customized Merge binds only its own IC's source unit.</summary>
    [Fact]
    public void OtherIcTextKeepsCustomizedMergeCapability()
    {
        Assert.Equal(Capability(Unchanged.Value, Customized923), Capability(OtherIcTextChanged.Value, Customized923));
    }

    /// <summary>An IC's source unit hash moves its own capabilities while its rule plan stays the same.</summary>
    [Fact]
    public void UnitHashMovesOwnCapabilitiesButNotRulePlan()
    {
        CanonicalCompiledRoute before = Compiled(Unchanged.Value, StandardMerge923);
        CanonicalCompiledRoute after = Compiled(UnitHash923Changed.Value, StandardMerge923);

        Assert.NotEqual(before.CapabilityFingerprint, after.CapabilityFingerprint);
        Assert.Equal(RulePlan(before), RulePlan(after));
        Assert.NotEqual(
            Capability(Unchanged.Value, Customized923), Capability(UnitHash923Changed.Value, Customized923));
    }

    /// <summary>An IC's source unit hash leaves another IC's capability alone.</summary>
    [Fact]
    public void UnitHashKeepsOtherIcCapability()
    {
        Assert.Equal(
            Capability(Unchanged.Value, StandardMerge926), Capability(UnitHash923Changed.Value, StandardMerge926));
    }

    private static CapabilityRouteIdentity Identity(IcBuiltInFirmwareSource source, string routeId)
    {
        return source.Policy.Routes.Single(row => row.Identity.RouteId == routeId).Identity;
    }

    private static CanonicalCompiledRoute Compiled(IcBuiltInFirmwareSource source, string routeId)
    {
        return source.ReadCompiledRoute(Identity(source, routeId)).Require();
    }

    private static string Capability(IcBuiltInFirmwareSource source, string routeId)
    {
        CapabilityRouteIdentity identity = Identity(source, routeId);
        return source.CreateCatalogBindings().Require().IsDynamicRoute(identity)
            ? source.ReadDynamicRoute(identity).Require().CapabilityFingerprint
            : source.ReadCompiledRoute(identity).Require().CapabilityFingerprint;
    }

    private static string RulePlan(CanonicalCompiledRoute route)
    {
        return CompiledComposition.FingerprintRulePlan(route.Composition.Plan);
    }
}
