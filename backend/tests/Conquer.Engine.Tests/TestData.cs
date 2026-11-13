namespace Conquer.Engine.Tests;

/// <summary>Zugriff auf die ins Testausgabeverzeichnis kopierten Dateien aus <c>data/</c>.</summary>
internal static class TestData
{
    public static string Path(params string[] parts) =>
        System.IO.Path.Combine([AppContext.BaseDirectory, "data", .. parts]);
}
