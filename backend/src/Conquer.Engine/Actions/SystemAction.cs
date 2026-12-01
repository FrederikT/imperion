namespace Conquer.Engine.Actions;

/// <summary>
/// Aktion, die nur der Server auslöst (ADR-0007), angewendet über <see cref="GameRules.ApplySystem"/>. Leitet bewusst
/// nicht von <see cref="GameAction"/> ab, damit kein Client sie über das Protokoll senden kann.
/// </summary>
public abstract record SystemAction;

/// <summary>
/// GR-S-11/GR-S-12: Zwangszugende für den aktiven KI-Sitz, der nicht weiterkommt (E-25, E-31). Beim 4. Zwangszugende in
/// Folge gibt der Sitz auf.
/// </summary>
public sealed record ForceEndTurn : SystemAction;

/// <summary>GR-A-08: Zeitlimit der Verteidigerwahl abgelaufen; der Verteidiger würfelt automatisch das Maximum (E-6, E-28).</summary>
public sealed record ResolveDefense : SystemAction;
