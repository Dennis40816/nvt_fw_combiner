using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.Bootstrap.Tests.UiPorts;

/// <summary>Reusable contract for run-local vendor authoring, with adapter-specific context publication.</summary>
public abstract class VendorOptionsSessionContractTests
{
    /// <summary>Creates a fresh driver from published vendor/capability facts.</summary>
    protected abstract IVendorOptionsSession CreateSession(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities);

    /// <summary>Publishes a changed IC/mode context behind the driver boundary.</summary>
    protected abstract void SetContext(IVendorOptionsSession session, IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities);

    private IVendorOptionsSession Session(IReadOnlyList<VendorOptionChoice>? choices = null,
        bool available = true, bool canChange = true)
    {
        return CreateSession(Vendors, Declarations([Footer(choices, available, canChange)]));
    }

    /// <summary>Replaces disabled/default, profile ordering and new-instance isolation rules from the footer contract.</summary>
    [Fact]
    public void NewSessionIsNoneAndSelectedVendorStartsOffWithChecksum32InDeclaredOrder()
    {
        VendorOptionChoice[] reversed = [.. Methods.Reverse().Select(static method => method with { Label = "Label " + method.Label })];
        IVendorOptionsSession session = Session(reversed);
        Assert.Null(session.SelectedVendor);
        Assert.Empty(session.Capabilities);
        Assert.Null(session.OutputLength);
        Assert.Null(session.Problem);
        Assert.Equal<VendorChoice>(Vendors, session.Vendors);
        session.SelectedVendor = Vendors[0] with { };
        Assert.Same(Vendors[0], session.SelectedVendor);
        Assert.False(Toggle(session).Value);
        Assert.Equal("checksum32", Choice(session).Value);
        Assert.Equal<VendorOptionChoice>(reversed, Choice(session).Choices);
        Assert.Null(session.Problem);
    }

    /// <summary>None has no capabilities while unavailable capabilities remain visible for a declared vendor.</summary>
    [Fact]
    public void UnavailableIsPublishedAndRefusesEnableWithTypedReason()
    {
        IVendorOptionsSession session = Session(available: false);
        session.SelectedVendor = Vendors[0];
        VendorCapability capability = Assert.Single(session.Capabilities);
        Assert.False(capability.IsAvailable);
        Assert.Equal("vendor-options.unavailable", capability.Reason?.Code);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.False(Toggle(session).Value);
        Assert.Equal(capability.Reason, session.Problem);
        session.SelectedVendor = null;
        Assert.Empty(session.Capabilities);
        Assert.Null(session.Problem);
    }

    /// <summary>Published choices replace code/algorithm pairs with exact Value membership; labels cannot select values.</summary>
    [Theory]
    [InlineData("unknown")]
    [InlineData("CHECKSUM32")]
    [InlineData("Label checksum32")]
    public void ForeignChoiceIsRefusedWithoutChangingAcceptedValue(string value)
    {
        IVendorOptionsSession session = Session([.. Methods.Select(static method => method with { Label = "Label " + method.Label })]);
        session.SelectedVendor = Vendors[0];
        VendorChoiceSetting before = Choice(session);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, value);
        Assert.Equal(before, Choice(session));
        Assert.Equal("vendor-options.unknown-choice", session.Problem?.Code);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.Null(session.Problem);
        Assert.Equal(Methods[^1].Value, Choice(session).Value);
        Assert.True(Toggle(session).Value);
    }

    /// <summary>Clearing the nullable method disables the switch and cannot implicitly select a method on enable.</summary>
    [Fact]
    public void ClearingChoiceDisablesAndRefusesEnableUntilAChoiceIsPublished()
    {
        IVendorOptionsSession session = Session();
        session.SelectedVendor = Vendors[0];
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, null);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.Null(Choice(session).Value);
        Assert.False(Toggle(session).Value);
        Assert.Equal("vendor-options.method-required", session.Problem?.Code);
    }

    /// <summary>Empty and nonempty tables without checksum32 never invent a default, code or successful enablement.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingDefaultRequiresExplicitSelection(bool empty)
    {
        VendorOptionChoice[] methods = empty ? [] : [Methods[^1]];
        IVendorOptionsSession session = Session(methods);
        session.SelectedVendor = Vendors[0];
        Assert.Equal<VendorOptionChoice>(methods, Choice(session).Choices);
        Assert.Null(Choice(session).Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.False(Toggle(session).Value);
        Assert.Equal("vendor-options.method-required", session.Problem?.Code);
    }

    /// <summary>Disabling retains the selected method, vendor switches retain run-local values and None activates nothing.</summary>
    [Fact]
    public void DisabledAndDeselectedValuesRemainRunLocal()
    {
        IVendorOptionsSession session = Session();
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, false);
        Assert.Equal(Methods[^1].Value, Choice(session).Value);
        session.SelectedVendor = null;
        Assert.Empty(session.Capabilities);
        session.SelectedVendor = Vendors[0];
        Assert.False(Toggle(session).Value);
        Assert.Equal(Methods[^1].Value, Choice(session).Value);
        IVendorOptionsSession restarted = Session();
        restarted.SelectedVendor = Vendors[0];
        Assert.False(Toggle(restarted).Value);
        Assert.Equal("checksum32", Choice(restarted).Value);
    }

    /// <summary>All assignment kinds publish adopted state once; equal assignments stay silent and observers are isolated.</summary>
    [Fact]
    public void ChangedPublishesAdoptedStateOnceAndIsolatesObservers()
    {
        IVendorOptionsSession session = Session();
        int notifications = 0;
        string? observedChoice = null;
        bool observedEnabled = false;
        object? observedSender = null;
        session.Changed += static (_, _) => throw new InvalidOperationException("Synthetic observer failure.");
        session.Changed += (sender, _) =>
        {
            notifications++;
            observedSender = sender;
            observedChoice = session.Capabilities.Count == 0 ? null : Choice(session).Value;
            observedEnabled = session.Capabilities.Count != 0 && Toggle(session).Value;
        };
        session.SelectedVendor = Vendors[0];
        session.SelectedVendor = Vendors[0] with { };
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.Equal(3, notifications);
        Assert.Same(session, observedSender);
        Assert.Equal(Methods[^1].Value, observedChoice);
        Assert.True(observedEnabled);
    }

    /// <summary>A changed refusal notifies once; an accepted assignment clears it without corrupting selection.</summary>
    [Fact]
    public void RefusalPublishesOnceThenAcceptedValueClearsIt()
    {
        IVendorOptionsSession session = Session();
        session.SelectedVendor = Vendors[0];
        int notifications = 0;
        string? observed = null;
        session.Changed += (_, _) => { notifications++; observed = session.Problem?.Code; };
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "foreign");
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "foreign");
        Assert.Equal(1, notifications);
        Assert.Equal("vendor-options.unknown-choice", observed);
        Assert.Equal("checksum32", Choice(session).Value);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "checksum32");
        Assert.Equal(2, notifications);
        Assert.Null(session.Problem);
    }

    /// <summary>Unknown vendors/settings and read-only assignments preserve the accepted state.</summary>
    [Fact]
    public void InvalidTargetsAndReadOnlySettingsRefuse()
    {
        IVendorOptionsSession session = Session(canChange: false);
        session.SelectedVendor = Vendors[0];
        VendorCapability before = Assert.Single(session.Capabilities);
        session.SelectedVendor = new VendorChoice("foreign", VendorKind.Oem, "Foreign");
        Assert.Equal("vendor-options.unknown-vendor", session.Problem?.Code);
        Assert.Same(Vendors[0], session.SelectedVendor);
        session.SetToggle("foreign", VendorFooterOptionIds.Enabled, true);
        Assert.Equal("vendor-options.unknown-setting", session.Problem?.Code);
        session.SetChoice(FooterId, "foreign", null);
        Assert.Equal("vendor-options.unknown-setting", session.Problem?.Code);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.Equal("vendor-options.read-only", session.Problem?.Code);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        Assert.Equal(before, Assert.Single(session.Capabilities));
        Assert.Equal("vendor-options.read-only", session.Problem?.Code);
    }

    /// <summary>Vendor, capability, setting and choice collections own their data, including previously published snapshots.</summary>
    [Fact]
    public void PublishedCollectionsCannotBeChangedByCallerMutation()
    {
        List<VendorChoice> vendors = [.. Vendors];
        List<VendorOptionChoice> choices = [.. Methods];
        List<VendorSetting> settings = [.. Footer(choices).Settings];
        List<VendorCapability> capabilities = [Footer() with { Settings = settings }];
        IVendorOptionsSession session = CreateSession(vendors, Declarations(capabilities));
        session.SelectedVendor = Vendors[0];
        VendorCapability snapshot = Assert.Single(session.Capabilities);
        vendors.Clear(); choices.Clear(); settings.Clear(); capabilities.Clear();
        Assert.Equal<VendorChoice>(Vendors, session.Vendors);
        Assert.Equal<VendorOptionChoice>(Methods, Choice(session).Choices);
        Assert.Equal(2, snapshot.Settings.Count);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        Assert.False(Assert.IsType<VendorToggleSetting>(snapshot.Settings[0]).Value);
    }

    /// <summary>Equal contexts stay silent; a changed IC/mode resets selection and defaults in one notification.</summary>
    [Fact]
    public void ContextPublicationIsAtomicAndCannotCarrySelectionAcrossModes()
    {
        IVendorOptionsSession session = Session();
        int notifications = 0;
        session.Changed += (_, _) => notifications++;
        SetContext(session, Vendors, Declarations([Footer()]));
        Assert.Equal(0, notifications);
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        notifications = 0;
        SetContext(session, Vendors, Declarations([Footer(available: false)]));
        Assert.Equal(1, notifications);
        Assert.Null(session.SelectedVendor);
        Assert.Empty(session.Capabilities);
        session.SelectedVendor = Vendors[0];
        Assert.False(Toggle(session).Value);
        Assert.Equal("checksum32", Choice(session).Value);
        Assert.False(Assert.Single(session.Capabilities).IsAvailable);
    }

    /// <summary>An undeclared context publishes an empty vendor list without inventing capabilities.</summary>
    [Fact]
    public void UndeclaredContextHasNoVendors()
    {
        IVendorOptionsSession session = CreateSession([], new Dictionary<string, IReadOnlyList<VendorCapability>>());
        Assert.Empty(session.Vendors);
        Assert.Empty(session.Capabilities);
        Assert.Null(session.SelectedVendor);
    }

    /// <summary>Republishing an equal context retains accepted edits and the current typed refusal silently.</summary>
    [Fact]
    public void EqualContextRetainsSelectionAndSettingsWithoutNotification()
    {
        IVendorOptionsSession session = Session();
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, Methods[^1].Value);
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "foreign");
        VendorCapability accepted = Assert.Single(session.Capabilities);
        UiPortMessage? problem = session.Problem;
        int notifications = 0;
        session.Changed += (_, _) => notifications++;

        SetContext(session, [.. Vendors], Declarations([Footer()]));

        Assert.Equal(0, notifications);
        Assert.Same(Vendors[0], session.SelectedVendor);
        Assert.Same(accepted, Assert.Single(session.Capabilities));
        Assert.Same(problem, session.Problem);
    }

    /// <summary>Grouping follows the port order while retaining declaration order within each kind.</summary>
    [Fact]
    public void VendorGroupsUsePortOrderAndPreserveDeclarationOrderWithinGroup()
    {
        VendorChoice anotherPanel = new("another-panel", VendorKind.PanelMaker, "Another panel");
        VendorChoice[] scrambled = [Vendors[2], anotherPanel, Vendors[1], Vendors[0]];
        IVendorOptionsSession session = CreateSession(scrambled, Declarations([Footer()]));

        Assert.Equal<VendorChoice>([anotherPanel, Vendors[0], Vendors[1], Vendors[2]], session.Vendors);
    }

    private static Dictionary<string, IReadOnlyList<VendorCapability>> Declarations(IReadOnlyList<VendorCapability> capabilities)
    {
        return Vendors.ToDictionary(static vendor => vendor.Id, _ => capabilities, StringComparer.Ordinal);
    }

    private static VendorToggleSetting Toggle(IVendorOptionsSession session)
    {
        return Assert.Single(Assert.Single(session.Capabilities).Settings.OfType<VendorToggleSetting>());
    }

    private static VendorChoiceSetting Choice(IVendorOptionsSession session)
    {
        return Assert.Single(Assert.Single(session.Capabilities).Settings.OfType<VendorChoiceSetting>());
    }
}

/// <summary>Runs the portable contract against the same fake used by the actual dialog tests.</summary>
public sealed class FakeVendorOptionsSessionContractTests : VendorOptionsSessionContractTests
{
    /// <inheritdoc />
    protected override IVendorOptionsSession CreateSession(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        return new FakeVendorOptionsSession(vendors, capabilities);
    }

    /// <inheritdoc />
    protected override void SetContext(IVendorOptionsSession session, IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        Assert.IsType<FakeVendorOptionsSession>(session).SetContext(vendors, capabilities);
    }
}
