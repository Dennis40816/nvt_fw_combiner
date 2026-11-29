// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks full-image declaration failures independently of runtime view admission.</summary>
public sealed class IcMetadataViewAdmissionTests
{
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
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml",
            "structure: \"firmware-config-general-parameters\"\n        targets:\n          -\n            field: \"tp-firmware-version\"",
            "structure: \"firmware-config-general-parameters\"\n        targets:\n          -\n            field: \" \"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("metadata-views.targets", error.Subject);
    }
}
