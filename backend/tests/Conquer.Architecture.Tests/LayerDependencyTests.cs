using System.Reflection;
using Conquer.Application;
using Conquer.Engine;

namespace Conquer.Architecture.Tests;

/// <summary>Sichert die Schichtenregeln aus ARCHITECTURE.md §1 ab.</summary>
public class LayerDependencyTests
{
    private static readonly string[] FrameworkPrefixes =
    [
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Extensions",
        "Microsoft.Data",
        "System.Data",
    ];

    private static readonly Assembly EngineAssembly = typeof(EngineInfo).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(ApplicationInfo).Assembly;

    [Fact]
    public void Engine_ReferencesNoFrameworkAndNoOtherConquerAssembly()
    {
        var references = EngineAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        Assert.DoesNotContain(references, IsFramework);
        Assert.DoesNotContain(references, n => n.StartsWith("Conquer.", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_DoesNotReferenceAspNetCoreOrEfCore()
    {
        var references = ApplicationAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(references, n => n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
                                            || n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_DoesNotReferenceServer()
    {
        var references = ApplicationAssembly.GetReferencedAssemblies().Select(a => a.Name);
        Assert.DoesNotContain("Conquer.Server", references);
    }

    [Fact]
    public void Engine_ProjectHasNoPackageOrProjectReferences()
    {
        var content = File.ReadAllText(FindRepoFile(Path.Combine("backend", "src", "Conquer.Engine", "Conquer.Engine.csproj")));

        Assert.DoesNotContain("PackageReference", content, StringComparison.Ordinal);
        Assert.DoesNotContain("ProjectReference", content, StringComparison.Ordinal);
        Assert.DoesNotContain("FrameworkReference", content, StringComparison.Ordinal);
    }

    [Fact]
    public void Engine_LockFileHasNoDependencies()
    {
        // Fängt auch Pakete ab, die über Directory.Build.props/.targets oder transitiv hereinkämen.
        var lockFile = File.ReadAllText(FindRepoFile(Path.Combine("backend", "src", "Conquer.Engine", "packages.lock.json")));
        using var json = System.Text.Json.JsonDocument.Parse(lockFile);

        var frameworks = json.RootElement.GetProperty("dependencies").EnumerateObject().ToList();

        Assert.NotEmpty(frameworks);
        Assert.All(frameworks, f => Assert.Empty(f.Value.EnumerateObject()));
    }

    private static bool IsFramework(string name) =>
        FrameworkPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));

    private static string FindRepoFile(string relativePath)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Datei nicht gefunden: {relativePath}");
    }
}
