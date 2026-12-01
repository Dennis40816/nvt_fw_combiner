// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Bootstrap.Tests.UiPorts;

/// <summary>Reusable selection contract; adapter drivers arrange declarations and tables behind the same port.</summary>
public abstract class VendorFooterSessionContractTests
{
    private readonly ImmutableArray<VendorFooterMethodChoice> _methods;

    /// <summary>Uses the admitted profile table rather than test-owned algorithm choices.</summary>
    protected VendorFooterSessionContractTests(VendorFooterMethodsFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _methods = fixture.Methods;
    }

    /// <summary>Arranges a new session from canonical declaration and method-table facts.</summary>
    protected abstract IVendorFooterSession Create(bool available, IReadOnlyList<VendorFooterMethodChoice> methods);

    /// <summary>Arranges an IC/mode context publication behind the adapter boundary.</summary>
    protected abstract void SetContext(IVendorFooterSession session, bool available,
        IReadOnlyList<VendorFooterMethodChoice> methods);

    /// <summary>Every new session starts disabled and selects the checksum32 entry, independent of its position.</summary>
    [Fact]
    public void NewSessionIsDisabledAndFindsChecksum32InProfileOrder()
    {
        VendorFooterMethodChoice[] reordered = [.. _methods.Reverse()];
        IVendorFooterSession session = Create(true, reordered);

        Assert.True(session.IsVendorFooterAvailable);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal<VendorFooterMethodChoice>(reordered, session.VendorFooterMethods);
        Assert.Equal(Assert.Single(_methods, IsChecksum32), session.SelectedVendorFooterMethod);
        Assert.Null(session.VendorFooterProblem);
    }

    /// <summary>Caller mutation cannot alter a previously published table.</summary>
    [Fact]
    public void PublishedMethodsOwnTheirCollection()
    {
        List<VendorFooterMethodChoice> source = [.. _methods];
        IVendorFooterSession session = Create(true, source);

        source.Clear();

        Assert.Equal<VendorFooterMethodChoice>(_methods, session.VendorFooterMethods);
        Assert.Equal(Assert.Single(_methods, IsChecksum32), session.SelectedVendorFooterMethod);
    }

    /// <summary>A matching value selects the canonical table entry without changing its method code.</summary>
    [Fact]
    public void ExactPairSelectsPublishedEntry()
    {
        IVendorFooterSession session = Create(true, _methods);
        VendorFooterMethodChoice choice = _methods[^1];

        session.SelectedVendorFooterMethod = new VendorFooterMethodChoice(choice.Code, choice.Algorithm);
        session.IsVendorFooterEnabled = true;

        Assert.Same(choice, session.SelectedVendorFooterMethod);
        Assert.True(session.IsVendorFooterEnabled);
        Assert.Null(session.VendorFooterProblem);
    }

    /// <summary>Either mismatched component refuses the assignment and preserves the last accepted selection.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForeignCodeOrAlgorithmIsRefused(bool changeCode)
    {
        IVendorFooterSession session = Create(true, _methods);
        VendorFooterMethodChoice before = Assert.IsType<VendorFooterMethodChoice>(session.SelectedVendorFooterMethod);
        VendorFooterMethodChoice foreign = changeCode
            ? before with { Code = (byte)(before.Code ^ 0x80) }
            : before with { Algorithm = "unknown-fixture-algorithm" };

        session.SelectedVendorFooterMethod = foreign;

        Assert.Same(before, session.SelectedVendorFooterMethod);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal("vendor-footer.unknown-method", session.VendorFooterProblem?.Code);
    }

    /// <summary>An undeclared step cannot be enabled even when the method table exists.</summary>
    [Fact]
    public void UnavailableContextRefusesEnableWithTypedReason()
    {
        IVendorFooterSession session = Create(false, _methods);

        session.IsVendorFooterEnabled = true;

        Assert.False(session.IsVendorFooterAvailable);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal("vendor-footer.unavailable", session.VendorFooterProblem?.Code);
    }

    /// <summary>Clearing the nullable choice disables the option; enabling without a choice refuses.</summary>
    [Fact]
    public void ClearingSelectionDisablesAndCannotEnableImplicitly()
    {
        IVendorFooterSession session = Create(true, _methods);
        session.IsVendorFooterEnabled = true;

        session.SelectedVendorFooterMethod = null;
        session.IsVendorFooterEnabled = true;

        Assert.Null(session.SelectedVendorFooterMethod);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal("vendor-footer.method-required", session.VendorFooterProblem?.Code);
    }

    /// <summary>An empty table never invents a checksum32 code or reports successful enablement.</summary>
    [Fact]
    public void EmptyTableHasNoDefaultAndRefusesEnable()
    {
        IVendorFooterSession session = Create(true, []);

        session.IsVendorFooterEnabled = true;

        Assert.Empty(session.VendorFooterMethods);
        Assert.Null(session.SelectedVendorFooterMethod);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal("vendor-footer.method-required", session.VendorFooterProblem?.Code);
    }

    /// <summary>A nonempty table without checksum32 also requires explicit selection instead of defaulting to row zero.</summary>
    [Fact]
    public void MissingChecksum32DoesNotSelectAnotherAlgorithm()
    {
        VendorFooterMethodChoice[] methods = [.. _methods.Where(static method => !IsChecksum32(method))];
        IVendorFooterSession session = Create(true, methods);

        session.IsVendorFooterEnabled = true;

        Assert.NotEmpty(session.VendorFooterMethods);
        Assert.Null(session.SelectedVendorFooterMethod);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal("vendor-footer.method-required", session.VendorFooterProblem?.Code);
    }

    /// <summary>Disabling retains the accepted choice for the current session.</summary>
    [Fact]
    public void DisableRetainsSelectedMethod()
    {
        IVendorFooterSession session = Create(true, _methods);
        session.SelectedVendorFooterMethod = _methods[^1];
        session.IsVendorFooterEnabled = true;

        session.IsVendorFooterEnabled = false;

        Assert.False(session.IsVendorFooterEnabled);
        Assert.Same(_methods[^1], session.SelectedVendorFooterMethod);
    }

    /// <summary>Enabling one instance never persists the option into the next application session.</summary>
    [Fact]
    public void NewSessionDoesNotRestorePreviousEnablement()
    {
        IVendorFooterSession previous = Create(true, _methods);
        previous.IsVendorFooterEnabled = true;

        IVendorFooterSession restarted = Create(true, _methods);

        Assert.True(previous.IsVendorFooterEnabled);
        Assert.False(restarted.IsVendorFooterEnabled);
        Assert.Equal(Assert.Single(_methods, IsChecksum32), restarted.SelectedVendorFooterMethod);
    }

    /// <summary>One effective assignment notifies after adoption and isolates a throwing observer; no-ops stay silent.</summary>
    [Fact]
    public void ChangedPublishesAfterAdoptionOnceAndIsolatesObservers()
    {
        IVendorFooterSession session = Create(true, _methods);
        int notifications = 0;
        bool observedEnabled = false;
        object? observedSender = null;
        session.Changed += static (_, _) => throw new InvalidOperationException("Synthetic observer failure.");
        session.Changed += (sender, _) =>
        {
            notifications++;
            observedEnabled = session.IsVendorFooterEnabled;
            observedSender = sender;
        };

        session.IsVendorFooterEnabled = true;
        session.IsVendorFooterEnabled = true;

        Assert.Equal(1, notifications);
        Assert.True(observedEnabled);
        Assert.Same(session, observedSender);
    }

    /// <summary>Selection bindings observe the adopted published entry, and assigning its equal value stays silent.</summary>
    [Fact]
    public void SelectedMethodChangeNotifiesOnceAfterAdoption()
    {
        IVendorFooterSession session = Create(true, _methods);
        VendorFooterMethodChoice choice = _methods[^1];
        VendorFooterMethodChoice? observed = null;
        int notifications = 0;
        session.Changed += (_, _) =>
        {
            notifications++;
            observed = session.SelectedVendorFooterMethod;
        };

        session.SelectedVendorFooterMethod = choice;
        session.SelectedVendorFooterMethod = new VendorFooterMethodChoice(choice.Code, choice.Algorithm);

        Assert.Equal(1, notifications);
        Assert.Same(choice, observed);
    }

    /// <summary>A refused assignment notifies with the typed problem while the accepted choice stays unchanged.</summary>
    [Fact]
    public void RefusedSelectionPublishesProblemAfterAdoption()
    {
        IVendorFooterSession session = Create(true, _methods);
        VendorFooterMethodChoice? before = session.SelectedVendorFooterMethod;
        string? observedCode = null;
        int notifications = 0;
        session.Changed += (_, _) =>
        {
            notifications++;
            observedCode = session.VendorFooterProblem?.Code;
        };

        session.SelectedVendorFooterMethod = _methods[^1] with { Algorithm = "unknown-fixture-algorithm" };

        Assert.Equal(1, notifications);
        Assert.Equal("vendor-footer.unknown-method", observedCode);
        Assert.Same(before, session.SelectedVendorFooterMethod);
    }

    /// <summary>An accepted selection clears the prior assignment refusal and can be enabled normally.</summary>
    [Fact]
    public void AcceptedSelectionClearsAssignmentRefusal()
    {
        IVendorFooterSession session = Create(true, _methods);
        session.SelectedVendorFooterMethod = _methods[^1] with { Algorithm = "unknown-fixture-algorithm" };

        session.SelectedVendorFooterMethod = _methods[^1];
        session.IsVendorFooterEnabled = true;

        Assert.Null(session.VendorFooterProblem);
        Assert.True(session.IsVendorFooterEnabled);
        Assert.Same(_methods[^1], session.SelectedVendorFooterMethod);
    }

    /// <summary>Recreating the same declared context without an effective state change does not notify.</summary>
    [Fact]
    public void EqualContextPublicationDoesNotNotify()
    {
        IVendorFooterSession session = Create(true, _methods);
        int notifications = 0;
        session.Changed += (_, _) => notifications++;

        SetContext(session, true, _methods);

        Assert.Equal(0, notifications);
    }

    /// <summary>A context change publishes all new facts together, disables the option and restores the declared default.</summary>
    [Fact]
    public void ContextChangeCannotCarryEnablementIntoUnavailableMode()
    {
        IVendorFooterSession session = Create(true, _methods);
        session.SelectedVendorFooterMethod = _methods[^1];
        session.IsVendorFooterEnabled = true;
        int notifications = 0;
        session.Changed += (_, _) => notifications++;

        SetContext(session, false, _methods);

        Assert.Equal(1, notifications);
        Assert.False(session.IsVendorFooterAvailable);
        Assert.False(session.IsVendorFooterEnabled);
        Assert.Equal(Assert.Single(_methods, IsChecksum32), session.SelectedVendorFooterMethod);
        Assert.Equal("vendor-footer.unavailable", session.VendorFooterProblem?.Code);
    }

    private static bool IsChecksum32(VendorFooterMethodChoice method)
    {
        return string.Equals(method.Algorithm, "checksum32", StringComparison.Ordinal);
    }
}

/// <summary>Executes the reusable contract against the same fake the screen session can copy.</summary>
public sealed class FakeVendorFooterSessionContractTests : VendorFooterSessionContractTests,
    IClassFixture<VendorFooterMethodsFixture>
{
    /// <summary>Uses one shared, profile-backed fixture per contract class.</summary>
    public FakeVendorFooterSessionContractTests(VendorFooterMethodsFixture fixture) : base(fixture)
    {
    }

    /// <inheritdoc />
    protected override IVendorFooterSession Create(bool available, IReadOnlyList<VendorFooterMethodChoice> methods)
    {
        return new FakeVendorFooterSession(available, methods);
    }

    /// <inheritdoc />
    protected override void SetContext(IVendorFooterSession session, bool available,
        IReadOnlyList<VendorFooterMethodChoice> methods)
    {
        Assert.IsType<FakeVendorFooterSession>(session).SetContext(available, methods);
    }
}
