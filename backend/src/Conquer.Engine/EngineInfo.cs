namespace Conquer.Engine;

/// <summary>
/// Metadaten der Spiel-Engine. Die Engine ist eine reine .NET-Bibliothek ohne Framework-Abhängigkeiten
/// (ADR-0001); dieser Typ dient zugleich als Anker für Architekturtests.
/// </summary>
public static class EngineInfo
{
    /// <summary>Version des Regelmodells; wird erhöht, wenn sich Snapshots inkompatibel ändern.</summary>
    public const int RulesModelVersion = 1;
}
