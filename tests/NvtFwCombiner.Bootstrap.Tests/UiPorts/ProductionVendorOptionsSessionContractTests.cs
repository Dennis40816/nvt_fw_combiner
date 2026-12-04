// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.Bootstrap.Tests.UiPorts;

/// <summary>Runs the unmodified portable contract against the production authoring owner.</summary>
public sealed class ProductionVendorOptionsSessionContractTests : VendorOptionsSessionContractTests
{
    /// <inheritdoc />
    protected override IVendorOptionsSession CreateSession(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        return new VendorOptionsSession("synthetic-ic", "synthetic-mode", vendors, capabilities);
    }

    /// <inheritdoc />
    protected override void SetContext(IVendorOptionsSession session, IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        Assert.IsType<VendorOptionsSession>(session).SetContext("synthetic-ic", "synthetic-mode", vendors, capabilities);
    }

    /// <summary>IC and mode are independent context axes even when all declarations are identical.</summary>
    [Theory]
    [InlineData("other-ic", "synthetic-mode")]
    [InlineData("synthetic-ic", "other-mode")]
    public void ChangedIdentityResetsAllVendorsAtomically(string icId, string modeId)
    {
        VendorOptionsSession session = NewSession();
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetOutputState(100);
        int notifications = 0;
        bool observedReset = false;
        session.Changed += (_, _) =>
        {
            notifications++;
            observedReset = session.SelectedVendor is null && session.Capabilities.Count == 0 && session.OutputLength is null;
        };

        session.SetContext(icId, modeId, Vendors, Declarations());

        Assert.Equal(1, notifications);
        Assert.True(observedReset);
        session.SelectedVendor = Vendors[0];
        Assert.Equal(Footer().Settings[0], session.Capabilities[0].Settings[0]);
        Assert.Equal("checksum32", Assert.IsType<VendorChoiceSetting>(session.Capabilities[0].Settings[1]).Value);
    }

    /// <summary>Republishing an equal context does not reset accepted edits or clear a refusal.</summary>
    [Fact]
    public void EqualContextRetainsSelectionAndSettingsWithoutNotification()
    {
        VendorOptionsSession session = NewSession();
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "foreign");
        VendorCapability accepted = Assert.Single(session.Capabilities);
        UiPortMessage? problem = session.Problem;
        int notifications = 0;
        session.Changed += (_, _) => notifications++;

        session.SetContext("synthetic-ic", "synthetic-mode", [.. Vendors], Declarations());

        Assert.Equal(0, notifications);
        Assert.Same(Vendors[0], session.SelectedVendor);
        Assert.Same(accepted, Assert.Single(session.Capabilities));
        Assert.Same(problem, session.Problem);
    }

    /// <summary>The same setters restore every visited vendor and the opening None or selected value.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelCanRestoreOpeningValuesThroughOrdinarySetters(bool initiallySelected)
    {
        VendorOptionsSession session = NewSession();
        session.SelectedVendor = initiallySelected ? Vendors[0] : null;
        VendorChoice? openingSelection = session.SelectedVendor;
        session.SelectedVendor = Vendors[0];
        VendorCapability first = Assert.Single(session.Capabilities);
        session.SelectedVendor = Vendors[1];
        VendorCapability second = Assert.Single(session.Capabilities);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, null);

        Restore(session, Vendors[0], first);
        Restore(session, Vendors[1], second);
        session.SelectedVendor = openingSelection;

        Assert.Equal(openingSelection, session.SelectedVendor);
        session.SelectedVendor = Vendors[0];
        Assert.Equivalent(first, Assert.Single(session.Capabilities), strict: true);
        session.SelectedVendor = Vendors[1];
        Assert.Equivalent(second, Assert.Single(session.Capabilities), strict: true);
    }

    /// <summary>The generic session keeps methods read by the existing YAML reader without a second method table.</summary>
    [Fact]
    public void CanonicalMethodReaderFeedsDeclaredChoicesWithoutInventingVerification()
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        IcFileSource source = Assert.Single(capture.Sources, static item => item.Path == "tools/integrity-methods.yaml");
        YamlNode table = Assert.IsType<IcFileResult<YamlNode>.Success>(RestrictedYamlReader.Read(source.Text)).Value;
        VendorOptionChoice[] choices = [.. IcDocument.Items(table, "methods").Select(static method =>
            new VendorOptionChoice(IcDocument.Text(method, "algorithm"), IcDocument.Text(method, "algorithm"), false))];
        VendorOptionsSession session = new("synthetic-ic", "synthetic-mode", Vendors, Declarations(choices))
        {
            SelectedVendor = Vendors[0],
        };

        VendorChoiceSetting setting = Assert.IsType<VendorChoiceSetting>(session.Capabilities[0].Settings[1]);

        Assert.NotEmpty(choices);
        Assert.Equal<VendorOptionChoice>(choices, setting.Choices);
        Assert.Equal("checksum32", setting.Value);
        Assert.All(setting.Choices, choice =>
        {
            session.SetChoice(FooterId, VendorFooterOptionIds.Method, choice.Value);
            Assert.Null(session.Problem);
            Assert.Equal(choice.Value, Assert.IsType<VendorChoiceSetting>(session.Capabilities[0].Settings[1]).Value);
            Assert.False(choice.IsVerified);
        });
    }

    /// <summary>Grouping preserves data order within each declared kind.</summary>
    [Fact]
    public void VendorGroupsUsePortOrderAndPreserveDeclarationOrderWithinGroup()
    {
        VendorChoice[] scrambled = [Vendors[2], Vendors[1], Vendors[0]];
        VendorOptionsSession session = new("synthetic-ic", "synthetic-mode", scrambled, Declarations());

        Assert.Equal<VendorChoice>(Vendors, session.Vendors);
    }

    private static VendorOptionsSession NewSession()
    {
        return new VendorOptionsSession("synthetic-ic", "synthetic-mode", Vendors, Declarations());
    }

    private static Dictionary<string, IReadOnlyList<VendorCapability>> Declarations(IReadOnlyList<VendorOptionChoice>? choices = null)
    {
        return Vendors.ToDictionary(static vendor => vendor.Id,
            _ => (IReadOnlyList<VendorCapability>)[Footer(choices)], StringComparer.Ordinal);
    }

    private static void Restore(VendorOptionsSession session, VendorChoice vendor, VendorCapability opening)
    {
        session.SelectedVendor = vendor;
        session.SetChoice(opening.Id, VendorFooterOptionIds.Method,
            Assert.IsType<VendorChoiceSetting>(opening.Settings[1]).Value);
        session.SetToggle(opening.Id, VendorFooterOptionIds.Enabled,
            Assert.IsType<VendorToggleSetting>(opening.Settings[0]).Value);
    }
}
