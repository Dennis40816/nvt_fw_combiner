using System.Text.Json;
using System.Xml.Linq;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ProjectDependencyTests
{
    private static readonly string[] SchemaPackages =
    [
        "Humanizer.Core", "Json.More.Net", "JsonPointer.Net", "JsonSchema.Net",
    ];

    private static readonly string[] AvaloniaPackages =
    [
        "Avalonia", "Avalonia.Angle.Windows.Natives", "Avalonia.BuildServices",
        "Avalonia.Desktop", "Avalonia.Fonts.Inter", "Avalonia.FreeDesktop",
        "Avalonia.FreeDesktop.AtSpi", "Avalonia.HarfBuzz", "Avalonia.Native",
        "Avalonia.Remote.Protocol", "Avalonia.Skia", "Avalonia.Themes.Fluent",
        "Avalonia.Win32", "Avalonia.X11", "HarfBuzzSharp",
        "HarfBuzzSharp.NativeAssets.Linux", "HarfBuzzSharp.NativeAssets.macOS",
        "HarfBuzzSharp.NativeAssets.WebAssembly", "HarfBuzzSharp.NativeAssets.Win32",
        "MicroCom.Runtime", "SkiaSharp", "SkiaSharp.NativeAssets.Linux",
        "SkiaSharp.NativeAssets.macOS", "SkiaSharp.NativeAssets.WebAssembly",
        "SkiaSharp.NativeAssets.Win32", "Tmds.DBus.Protocol",
    ];

    /// <summary>Core references and transitive packages stay within ADR 0083's allowed production layers.</summary>
    /// <remarks>Reads every committed production lock target, including RID-specific dependencies.</remarks>
    [Fact]
    public void CorePackagesRemainWithinAllowedProjectBoundaries()
    {
        string sourceRoot = Path.Combine(FindRepositoryRoot().FullName, "src");
        string[] avaloniaProjects =
        [
            "NvtFwCombiner.Presentation.Avalonia", "NvtFwCombiner.Desktop",
            "NvtFwCombiner.DistributionLauncher",
        ];
        string[] coreProjects =
        [
            .. avaloniaProjects,
            "NvtFwCombiner.Platform", "NvtFwCombiner.Infrastructure",
            "NvtFwCombiner.VersionManagement.Infrastructure", "NvtFwCombiner.Bootstrap",
            "NvtFwCombiner.Cli", "NvtFwCombiner.Launcher",
        ];
        foreach (string projectPath in Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories))
        {
            string projectName = Path.GetFileNameWithoutExtension(projectPath);
            var project = XDocument.Load(projectPath);
            IEnumerable<string> packages = ReadPackageClosure(Path.GetDirectoryName(projectPath)!)
                .Concat(project.Descendants("PackageReference")
                    .Select(reference => (string?)(reference.Attribute("Include") ?? reference.Attribute("Update")))
                    .OfType<string>());
            foreach (string package in packages.Where(package =>
                         package.Equals("Nvt.Core", StringComparison.OrdinalIgnoreCase) ||
                         package.StartsWith("Nvt.Core.", StringComparison.OrdinalIgnoreCase)))
            {
                string[] allowed = package.Equals("Nvt.Core", StringComparison.OrdinalIgnoreCase)
                    ? coreProjects
                    : package.Equals("Nvt.Core.Avalonia", StringComparison.OrdinalIgnoreCase)
                        ? avaloniaProjects : [];
                Assert.Contains(projectName, allowed, StringComparer.Ordinal);
            }
        }
    }

    /// <summary>Shipped host package closures cannot grow without updating their explicit admission list.</summary>
    /// <remarks>Only package identities are listed here; versions remain owned by the committed lock files.</remarks>
    [Theory]
    [InlineData("LauncherBootstrap")]
    [InlineData("DistributionLauncher")]
    [InlineData("Desktop")]
    public void ShippedHostPackageClosuresRemainClosed(string host)
    {
        string[] allowed = host switch
        {
            "LauncherBootstrap" => SchemaPackages,
            "DistributionLauncher" => [.. SchemaPackages, .. AvaloniaPackages],
            "Desktop" => [.. SchemaPackages, .. AvaloniaPackages,
                "CommunityToolkit.Mvvm", "Nvt.Core", "Nvt.Core.Avalonia"],
            _ => throw new ArgumentOutOfRangeException(nameof(host)),
        };
        string projectDirectory = Path.Combine(FindRepositoryRoot().FullName, "src", $"NvtFwCombiner.{host}");

        Assert.Equal(allowed.Order(StringComparer.Ordinal), ReadPackageClosure(projectDirectory));
    }

    private static string[] ReadPackageClosure(string projectDirectory)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(projectDirectory, "packages.lock.json")));
        return [.. document.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .Where(package => !string.Equals(package.Value.GetProperty("type").GetString(), "Project", StringComparison.OrdinalIgnoreCase))
            .Select(package => package.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }
}
