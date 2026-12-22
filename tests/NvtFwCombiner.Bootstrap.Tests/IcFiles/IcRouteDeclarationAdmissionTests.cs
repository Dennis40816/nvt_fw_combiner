// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks strict runtime admission of IC route declarations.</summary>
public sealed class IcRouteDeclarationAdmissionTests
{
    /// <summary>Unknown fields at each declaration layer fail closed.</summary>
    [Theory]
    [InlineData("routes:", "unknown: true\nroutes:")]
    [InlineData("    route-id:", "    unknown: true\n    route-id:")]
    [InlineData("        profile-id:", "        unknown: true\n        profile-id:")]
    [InlineData("          stage:", "          unknown: true\n          stage:")]
    [InlineData("        binding:", "        unknown: true\n        binding:")]
    [InlineData("          ic-count:", "          unknown: true\n          ic-count:")]
    public void UnknownDeclarationFieldsAreRejected(string original, string replacement)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);

        IcFileResult<IcRuleCatalog> result = LoadChanged(original, replacement);

        Assert.Equal(IcFileErrorCode.UnknownField,
            Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(result).Error.Code);
    }

    /// <summary>Missing profile identity and promotion facts are schema failures.</summary>
    [Theory]
    [InlineData("        profile-id:")]
    [InlineData("        profile-version:")]
    [InlineData("          stage:")]
    [InlineData("          blockers:")]
    [InlineData("        evidence-refs:")]
    [InlineData("    request-facts:")]
    [InlineData("    discriminator-facts:")]
    [InlineData("        binding:")]
    [InlineData("        plan:")]
    [InlineData("        rule:")]
    public void MissingDeclarationFieldsAreRejected(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        BuiltInIcTreeCapture capture = Capture();
        IcFileSource source = capture.Sources.First(static candidate => candidate.Path.StartsWith("catalog/routes-", StringComparison.Ordinal));
        string line = source.Text.Split('\n').First(candidate => candidate.StartsWith(prefix, StringComparison.Ordinal));
        IcFileSource[] sources = [.. capture.Sources.Select(item => item.Path == source.Path
            ? item with { Text = item.Text.Replace(line + "\n", string.Empty, StringComparison.Ordinal) } : item)];

        IcFileResult<IcRuleCatalog> result = IcFileTreeLoader.Load(sources);

        Assert.Equal(IcFileErrorCode.MissingField,
            Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(result).Error.Code);
    }

    /// <summary>An existing binding cannot be associated with a different layout.</summary>
    [Fact]
    public void SelectionIdentityDriftIsRejectedByTheRuntimeLoader()
    {
        IcFileResult<IcRuleCatalog> result = LoadChanged("        layout: \"", "        layout: \"undeclared-");

        Assert.Equal(IcFileErrorCode.InvalidField,
            Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(result).Error.Code);
    }

    private static IcFileResult<IcRuleCatalog> LoadChanged(string original, string replacement)
    {
        BuiltInIcTreeCapture capture = Capture();
        IcFileSource source = capture.Sources.First(static candidate => candidate.Path.StartsWith("catalog/routes-", StringComparison.Ordinal));
        Assert.Contains(original, source.Text, StringComparison.Ordinal);
        int position = source.Text.IndexOf(original, StringComparison.Ordinal);
        string changed = source.Text[..position] + replacement + source.Text[(position + original.Length)..];
        return IcFileTreeLoader.Load([.. capture.Sources.Select(item => item.Path == source.Path
            ? item with { Text = changed } : item)]);
    }

    private static BuiltInIcTreeCapture Capture()
    {
        BuiltInIcTreeCaptureResult result = BuiltInIcTreeSource.Instance.Capture();
        Assert.Null(result.Refusal);
        return Assert.IsType<BuiltInIcTreeCapture>(result.Capture);
    }
}
