// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the single vendor authoring and observer dispatch owners.</summary>
public sealed partial class RepositoryBoundaryTests
{
    /// <summary>The UI fake delegates authoring to production and cannot regain the removed state machine.</summary>
    [Fact]
    public void VendorOptionsFakeCannotReintroduceAuthoringSemantics()
    {
        string source = ReadText("tests/NvtFwCombiner.Application.Tests/UiPorts/FakeVendorOptionsSession.cs");

        Assert.Contains("new VendorOptionsSession(", source, StringComparison.Ordinal);
        Assert.DoesNotMatch(VendorOptionsCopiedState(), source);
        Assert.DoesNotMatch(CopiedObserverDispatch(), ReadText("tests/NvtFwCombiner.TestSupport/TestEventPublisher.cs"));
    }

    /// <summary>Negative controls detect removed semantic owners while permitting port delegation.</summary>
    [Theory]
    [InlineData("OwnDefaults(capability)", true)]
    [InlineData("EqualCapabilities(current, owned)", true)]
    [InlineData("Editable(capabilityId, settingId)", true)]
    [InlineData("vendor-options.method-required", true)]
    [InlineData("_session.SetChoice(capabilityId, settingId, value)", false)]
    public void VendorOptionsDuplicationGuardHasNegativeControls(string source, bool forbidden)
    {
        Assert.Equal(forbidden, VendorOptionsCopiedState().IsMatch(source));
    }

    [GeneratedRegex(@"\b(?:OwnDefaults|EqualCapabilities|EqualSettings|Editable)\s*\(|vendor-options\.method-required")]
    private static partial Regex VendorOptionsCopiedState();
}
