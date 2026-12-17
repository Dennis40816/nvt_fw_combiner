using System.Reflection;
using CoreVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Canonical stable three-component application semantic version.</summary>
public readonly record struct ManagedAppVersion : IComparable<ManagedAppVersion>
{
    internal ManagedAppVersion(CoreVersion coreValue)
    {
        CoreValue = coreValue;
    }

    internal CoreVersion CoreValue { get; }

    /// <summary>Gets the major version component.</summary>
    public int Major => CoreValue.Major;

    /// <summary>Gets the minor version component.</summary>
    public int Minor => CoreValue.Minor;

    /// <summary>Gets the patch version component.</summary>
    public int Patch => CoreValue.Patch;

    /// <summary>Admits the canonical version emitted by the build's single VersionCore derivation.</summary>
    /// <param name="assembly">Product assembly carrying exactly one VersionCore metadata value.</param>
    /// <returns>The stable managed identity, independent of the informational display version.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the build metadata is missing or duplicated.</exception>
    /// <exception cref="FormatException">Thrown when the build metadata is not a canonical stable version.</exception>
    public static ManagedAppVersion FromAssembly(Assembly assembly)
    {
        return new(CoreVersion.FromAssembly(assembly));
    }

    /// <summary>Parses a canonical stable three-component semantic version.</summary>
    /// <param name="value">Version text in <c>major.minor.patch</c> form.</param>
    /// <returns>The parsed version.</returns>
    /// <exception cref="FormatException">Thrown when <paramref name="value"/> is not canonical.</exception>
    public static ManagedAppVersion Parse(string value)
    {
        return new(CoreVersion.Parse(value));
    }

    /// <summary>Attempts to parse a canonical stable three-component semantic version.</summary>
    /// <param name="value">Candidate version text.</param>
    /// <param name="version">The parsed version when successful.</param>
    /// <returns><see langword="true"/> when parsing succeeds.</returns>
    public static bool TryParse(string? value, out ManagedAppVersion version)
    {
        bool success = CoreVersion.TryParse(value, out CoreVersion parsed);
        version = new(parsed);
        return success;
    }

    /// <inheritdoc />
    public int CompareTo(ManagedAppVersion other)
    {
        return CoreValue.CompareTo(other.CoreValue);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return CoreValue.ToString();
    }

    /// <summary>Returns whether <paramref name="left"/> is older than <paramref name="right"/>.</summary>
    public static bool operator <(ManagedAppVersion left, ManagedAppVersion right)
    {
        return left.CompareTo(right) < 0;
    }

    /// <summary>Returns whether <paramref name="left"/> is newer than <paramref name="right"/>.</summary>
    public static bool operator >(ManagedAppVersion left, ManagedAppVersion right)
    {
        return left.CompareTo(right) > 0;
    }

    /// <summary>Returns whether <paramref name="left"/> is not newer than <paramref name="right"/>.</summary>
    public static bool operator <=(ManagedAppVersion left, ManagedAppVersion right)
    {
        return left.CompareTo(right) <= 0;
    }

    /// <summary>Returns whether <paramref name="left"/> is not older than <paramref name="right"/>.</summary>
    public static bool operator >=(ManagedAppVersion left, ManagedAppVersion right)
    {
        return left.CompareTo(right) >= 0;
    }
}
