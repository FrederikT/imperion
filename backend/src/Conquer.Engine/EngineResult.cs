namespace Conquer.Engine;

/// <summary>Fachlicher Fehler einer Engine-Operation; ungültige Eingaben sind nie eine Exception (ARCHITECTURE §2.1).</summary>
/// <param name="Code">Stabiler, maschinenlesbarer Code (z. B. für Übersetzungen im Client).</param>
/// <param name="Message">Deutscher Hinweis für Logs und Tests.</param>
public sealed record EngineError(string Code, string Message);

/// <summary>Ergebnis mit Wert oder fachlichem Fehler.</summary>
public sealed class EngineResult<T>
{
    private readonly T? _value;

    private EngineResult(T? value, EngineError? error)
    {
        _value = value;
        Error = error;
    }

    public EngineError? Error { get; }

    public bool IsSuccess => Error is null;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Kein Wert: {Error!.Code} – {Error.Message}");

#pragma warning disable CA1000 // Fabrikmethoden auf dem generischen Typ sind hier die lesbarste Form
    public static EngineResult<T> Success(T value) => new(value, null);

    public static EngineResult<T> Failure(string code, string message) => new(default, new EngineError(code, message));
#pragma warning restore CA1000
}
