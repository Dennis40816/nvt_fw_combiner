// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards footer selection projections and the single test-fake notification owner.</summary>
public sealed partial class RepositoryBoundaryTests
{
    /// <summary>UI ports remain inward-facing projections, including the optional footer selection contract.</summary>
    [Fact]
    public void UiPortSourcesCannotLoadProfilesOrExecuteFirmware()
    {
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Application", "UiPorts");
        string[] sources = Directory.GetFiles(directory, "*.cs");

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => FooterPortOwnerBypass().IsMatch(
            ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>Negative controls reject adapter dependencies and direct footer implementation access.</summary>
    [Theory]
    [InlineData("using NvtFwCombiner.Profiles.IcFiles;", true)]
    [InlineData("using NvtFwCombiner.Infrastructure.RuleRun;", true)]
    [InlineData("VendorFooterCalculator.Calculate(name, bytes);", true)]
    [InlineData("VendorFooterBuilder.Build(bytes, code, name, timestamp);", true)]
    [InlineData("RestrictedYamlReader.Read(source);", true)]
    [InlineData("IVendorFooterSession footer; VendorFooterMethodChoice choice;", false)]
    [InlineData("UiPortMessage? reason; event EventHandler? Changed;", false)]
    public void FooterPortBoundaryHasPositiveAndNegativeControls(string source, bool forbidden)
    {
        Assert.Equal(forbidden, FooterPortOwnerBypass().IsMatch(source));
    }

    /// <summary>The removed C1 observer loop cannot return in any UI port fake; the shared test publisher owns it.</summary>
    [Fact]
    public void UiPortFakesCannotDuplicateObserverDispatch()
    {
        string directory = Path.Combine(Root.FullName, "tests", "NvtFwCombiner.Application.Tests", "UiPorts");
        string[] sources = Directory.GetFiles(directory, "*.cs");

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => CopiedObserverDispatch().IsMatch(
            ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>The dispatch ratchet rejects copied loops and permits calls to their single shared owner.</summary>
    [Theory]
    [InlineData("Changed.GetInvocationList()", true)]
    [InlineData("observer.DynamicInvoke(this, snapshot)", true)]
    [InlineData("TestEventPublisher.Publish(Changed, this, EventArgs.Empty)", false)]
    public void ObserverDispatchRatchetHasPositiveAndNegativeControls(string source, bool forbidden)
    {
        Assert.Equal(forbidden, CopiedObserverDispatch().IsMatch(source));
    }

    [GeneratedRegex(@"\b(?:NvtFwCombiner\.(?:Profiles|Infrastructure|Presentation)|VendorFooter(?:Calculator|Builder)|RestrictedYamlReader|IcDocument)\b")]
    private static partial Regex FooterPortOwnerBypass();

    [GeneratedRegex(@"\b(?:GetInvocationList|DynamicInvoke)\s*\(")]
    private static partial Regex CopiedObserverDispatch();
}
