using Conquer.Engine;

namespace Conquer.Application;

/// <summary>Anker der Anwendungsschicht (Spielverwaltung, Lobby, KI-Orchestrierung).</summary>
public static class ApplicationInfo
{
    /// <summary>Version des Regelmodells, das diese Anwendungsschicht bedient.</summary>
    public static int RulesModelVersion => EngineInfo.RulesModelVersion;
}
