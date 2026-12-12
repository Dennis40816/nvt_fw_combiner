// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks full-image declaration failures independently of runtime view admission.</summary>
public sealed class IcMetadataViewAdmissionTests
{
    /// <summary>A blank read-view member reports the identifier list that needs correction.</summary>
    [Fact]
    public void BlankReadViewMemberIdentifiesTheMembersList()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml",
            "members: [\"NT51917\"]", "members: [\" \"]");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("read-views", error.Subject);
        Assert.Equal("Identifiers cannot be blank. (Parameter 'members')", error.RelatedSubject);
    }

    /// <summary>A view cannot silently add a member not declared by its containing IC file.</summary>
    [Fact]
    public void FullImageViewRejectsUndeclaredMember()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml", "members: [\"NT51917\"]", "members: [\"UNDECLARED\"]");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("metadata-views.members", error.Subject);
    }

    /// <summary>A zero-capacity view is not a physical image declaration.</summary>
    [Fact]
    public void FullImageViewRejectsZeroCapacity()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml", "capacity: \"0x40000\"", "capacity: \"0x0\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("metadata-views.capacity", error.Subject);
    }

    /// <summary>Unused nested source keys are refused by the same source loader.</summary>
    [Fact]
    public void FullImageViewRejectsUnknownSourceKey()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml", "family: \"nt51927\"",
            "family: \"nt51927\"\n      unused: true");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.UnknownField);

        Assert.Contains("unused", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>A blank target becomes a located typed failure at the Domain invariant boundary.</summary>
    [Fact]
    public void FullImageViewRejectsBlankTargetWithATypedReason()
    {
        IcFileSource[] sources = ViewTargetSources();
        _ = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        IcFileSource original = Assert.Single(sources, static source => source.Path == "ic/nt51917.yaml");
        const string before = "structure-id: \"firmware-config-general-parameters\"\n        target-references:\n          -\n            target-kind: \"field\"\n            target-id: \"tp-firmware-version\"";
        const string after = "structure-id: \"firmware-config-general-parameters\"\n        target-references:\n          -\n            target-kind: \"field\"\n            target-id: \" \"";
        Assert.Contains(before, original.Text, StringComparison.Ordinal);
        IcFileSource[] invalid = [.. sources.Select(source => source.Path == original.Path
            ? source with { Text = source.Text.Replace(before, after, StringComparison.Ordinal) } : source)];

        IcFileError error = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(IcFileTreeLoader.Load(invalid)).Error;
        Assert.True(error.Code == IcFileErrorCode.InvalidField, $"Expected the blank-target invariant; actual: {error}");

        Assert.Equal("metadata-views.targets", error.Subject);
        Assert.Equal(original.Path, error.SourcePath);
        Assert.True(error.Mark.Line > 0);
    }

    private static IcFileSource[] ViewTargetSources()
    {
        // Admit this view's complete IC dependencies before mutating its target.
        return [.. IcFileTreeLoaderTests.Snapshot().Where(static source =>
            !source.Path.StartsWith("ic/", StringComparison.Ordinal) || source.Path == "ic/nt51917.yaml")];
    }
}
