using System.Text.Json;
using System.Xml.Linq;

namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ProjectDependencyTests
{
    private static readonly string[] BootstrapPackages =
    [
        "Humanizer.Core 3.0.1",
        "Json.More.Net 2.2.0",
        "JsonPointer.Net 6.0.1",
        "JsonSchema.Net 8.0.5",
        "Nvt.Core 0.9.17",
    ];

    private static readonly string[] AvaloniaPackages =
    [
        "Avalonia 12.1.1",
        "Avalonia.Angle.Windows.Natives 2.1.27548.20260419",
        "Avalonia.BuildServices 11.3.2",
        "Avalonia.Desktop 12.1.1",
        "Avalonia.Fonts.Inter 12.1.1",
        "Avalonia.FreeDesktop 12.1.1",
        "Avalonia.FreeDesktop.AtSpi 12.1.1",
        "Avalonia.HarfBuzz 12.1.1",
        "Avalonia.Native 12.1.1",
        "Avalonia.Remote.Protocol 12.1.1",
        "Avalonia.Skia 12.1.1",
        "Avalonia.Themes.Fluent 12.1.1",
        "Avalonia.Win32 12.1.1",
        "Avalonia.X11 12.1.1",
        "HarfBuzzSharp 8.3.1.3",
        "HarfBuzzSharp.NativeAssets.Linux 8.3.1.3",
        "HarfBuzzSharp.NativeAssets.macOS 8.3.1.3",
        "HarfBuzzSharp.NativeAssets.WebAssembly 8.3.1.3",
        "HarfBuzzSharp.NativeAssets.Win32 8.3.1.3",
        "MicroCom.Runtime 0.11.6",
        "SkiaSharp 3.119.4",
        "SkiaSharp.NativeAssets.Linux 3.119.4",
        "SkiaSharp.NativeAssets.macOS 3.119.4",
        "SkiaSharp.NativeAssets.WebAssembly 3.119.4",
        "SkiaSharp.NativeAssets.Win32 3.119.4",
        "Tmds.DBus.Protocol 0.94.1",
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
            "NvtFwCombiner.VersionManagement.Application",
            "NvtFwCombiner.VersionManagement.Infrastructure", "NvtFwCombiner.Bootstrap",
            "NvtFwCombiner.Cli", "NvtFwCombiner.Launcher", "NvtFwCombiner.LauncherBootstrap",
        ];
        foreach (string projectPath in Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories))
        {
            string projectName = Path.GetFileNameWithoutExtension(projectPath);
            XDocument project = XDocument.Load(projectPath);
            IEnumerable<string> packages = ReadPackageClosure(Path.GetDirectoryName(projectPath)!)
                .Select(package => package.Name)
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
    [Theory]
    [InlineData("Bootstrap")]
    [InlineData("LauncherBootstrap")]
    [InlineData("DistributionLauncher")]
    [InlineData("Desktop")]
    public void ShippedHostPackageClosuresRemainClosed(string host)
    {
        string[] allowed = host switch
        {
            "Bootstrap" or "LauncherBootstrap" => BootstrapPackages,
            "DistributionLauncher" => [.. BootstrapPackages, .. AvaloniaPackages,
                "CommunityToolkit.Mvvm 8.4.2", "Nvt.Core.Avalonia 0.9.17"],
            "Desktop" => [.. BootstrapPackages, .. AvaloniaPackages,
                "CommunityToolkit.Mvvm 8.4.2", "Nvt.Core.Avalonia 0.9.17"],
            _ => throw new ArgumentOutOfRangeException(nameof(host)),
        };
        string projectDirectory = Path.Combine(FindRepositoryRoot().FullName, "src", $"NvtFwCombiner.{host}");

        Assert.Equal(allowed.Order(StringComparer.Ordinal), ReadPackageClosure(projectDirectory)
            .Select(package => $"{package.Name} {package.Version}")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal));
    }

    private static (string Name, string Version)[] ReadPackageClosure(string projectDirectory)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(projectDirectory, "packages.lock.json")));
        return [.. document.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .Where(package => !string.Equals(package.Value.GetProperty("type").GetString(), "Project", StringComparison.OrdinalIgnoreCase))
            .Select(package => (package.Name, package.Value.GetProperty("resolved").GetString()!))];
    }
}
