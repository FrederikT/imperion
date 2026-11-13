using System.Reflection;
using System.Text.RegularExpressions;
using Conquer.Engine;
using Conquer.Engine.Randomness;

namespace Conquer.Architecture.Tests;

/// <summary>
/// ADR-0001: Zufall nur über <see cref="IRandomSource"/>, keine nichtdeterministischen Quellen in der Engine.
/// Prüft Quelltext (auch Kommentare ausgenommen) und die Typen der Assembly.
/// </summary>
public partial class EngineDeterminismTests
{
    [GeneratedRegex(@"\bSystem\.Random\b|\bnew\s+Random\s*\(|\bRandom\.Shared\b|\bGuid\.NewGuid\b|\bDateTime(Offset)?\.(Utc)?Now\b|\bEnvironment\.TickCount|\bStopwatch\b|\bRandomNumberGenerator\b")]
    private static partial Regex ForbiddenApi();

    [Fact]
    public void Engine_SourceUsesNoNondeterministicApis()
    {
        var engineDir = FindRepoDirectory(Path.Combine("backend", "src", "Conquer.Engine"));
        var files = Directory.EnumerateFiles(engineDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(files);
        var hits = files
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetFileName(f), Line: i + 1, Text: StripComment(line))))
            .Where(l => ForbiddenApi().IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}")
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void Engine_AssemblyDoesNotUseSystemRandomType()
    {
        var engine = typeof(EngineInfo).Assembly;
        var members = engine.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Select(f => f.FieldType)
                .Concat(t.GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Select(p => p.PropertyType)))
            .ToList();

        Assert.DoesNotContain(typeof(System.Random), members);
    }

    private static string StripComment(string line)
    {
        var i = line.IndexOf("//", StringComparison.Ordinal);
        return i < 0 ? line : line[..i];
    }

    private static string FindRepoDirectory(string relativePath)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relativePath);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(relativePath);
    }
}
