using System.Reflection;
using System.Text.RegularExpressions;
using Conquer.Engine;
using Conquer.Engine.Randomness;

namespace Conquer.Architecture.Tests;

/// <summary>
/// ADR-0001: Zufall nur über <see cref="IRandomSource"/>, keine nichtdeterministischen Quellen in der Engine.
/// Prüft den Quelltext (ohne Kommentare und Stringinhalte) und die Feld-/Eigenschaftstypen der Assembly.
/// Grenze: Methodenrümpfe werden nicht per IL geprüft; die Quelltextprüfung deckt sie ab.
/// </summary>
public partial class EngineDeterminismTests
{
    // System.Random (auch als Typ einer lokalen Variable), Guid-Erzeugung, Uhrzeit, Zeitgeber, prozessweit
    // zufällige Hashes. GameState.Random (Eigenschaft) und RandomState sind erlaubt und werden nicht erfasst.
    [GeneratedRegex(
        @"\bSystem\.Random\b|\bnew\s+Random\s*\(|\bRandom\s+\w+\s*[=;]|\bRandom\.Shared\b|\bGuid\.(NewGuid|CreateVersion7)\b" +
        @"|\bDateTime(Offset)?\.(Utc)?Now\b|\bDateTime\.Today\b|\bTimeProvider\b|\bEnvironment\.TickCount|\bStopwatch\b" +
        @"|\bRandomNumberGenerator\b|\.GetHashCode\s*\(|\bHashCode\.")]
    private static partial Regex ForbiddenApi();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockComment();

    // Normale und verbatim Strings (vereinfachend, reicht für Engine-Code)
    [GeneratedRegex("@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\])*\"")]
    private static partial Regex StringLiteral();

    [Fact]
    public void Engine_SourceUsesNoNondeterministicApis()
    {
        var engineDir = FindRepoDirectory(Path.Combine("backend", "src", "Conquer.Engine"));
        var sep = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(engineDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal) && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(files);
        var hits = files
            .SelectMany(f => Code(File.ReadAllText(f)).Select((line, i) => (File: Path.GetFileName(f), Line: i + 1, Text: line)))
            .Where(l => ForbiddenApi().IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}")
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void Engine_AssemblyDoesNotUseSystemRandomType()
    {
        var flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var types = typeof(EngineInfo).Assembly.GetTypes()
            .SelectMany(t => t.GetFields(flags).Select(f => f.FieldType).Concat(t.GetProperties(flags).Select(p => p.PropertyType)))
            .ToList();

        Assert.DoesNotContain(typeof(System.Random), types);
    }

    [Theory]
    [InlineData("var r = new System.Random();")]
    [InlineData("Random r = new(5);")]
    [InlineData("var t = DateTime.UtcNow;")]
    [InlineData("var d = DateTime.Today;")]
    [InlineData("var g = Guid.NewGuid();")]
    [InlineData("var h = name.GetHashCode();")]
    [InlineData("var x = \"http://example\"; var r = new Random();")]
    public void Detector_FindsForbiddenApis(string code)
    {
        Assert.Contains(Code(code), l => ForbiddenApi().IsMatch(l));
    }

    [Theory]
    [InlineData("// new System.Random()")]
    [InlineData("/* Guid.NewGuid() */ var a = 1;")]
    [InlineData("var s = \"DateTime.Now\";")]
    [InlineData("Random = random.State,")]
    [InlineData("public required RandomState Random { get; init; }")]
    public void Detector_IgnoresCommentsStringsAndAllowedNames(string code)
    {
        Assert.DoesNotContain(Code(code), l => ForbiddenApi().IsMatch(l));
    }

    /// <summary>Quelltext ohne Block-/Zeilenkommentare und Stringinhalte, zeilenweise (Zeilennummern bleiben erhalten).</summary>
    private static string[] Code(string source)
    {
        var noBlocks = BlockComment().Replace(source, m => new string('\n', m.Value.Count(c => c == '\n')));
        return [.. noBlocks.Split('\n').Select(line =>
        {
            var noStrings = StringLiteral().Replace(line, "\"\"");
            var i = noStrings.IndexOf("//", StringComparison.Ordinal);
            return i < 0 ? noStrings : noStrings[..i];
        })];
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
