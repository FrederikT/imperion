# Teststrategie

> Legacy hat keine Tests und ist nicht per Characterization Test absicherbar (LEGACY_ANALYSIS §10.4).
> Referenz für erwartetes Verhalten ist `GAME_RULES.md`; jede Regel-ID bekommt Tests.

## 1. Pyramide

| Ebene | Werkzeug | Umfang | In CI |
|---|---|---|---|
| Engine-Unit | xUnit | jede Regel (GR-G-, GR-V-, GR-A-, GR-K-, GR-B-, GR-S-), Kartenvalidierung (MD-1 … MD-9) | ja |
| Engine-Property | xUnit + FsCheck (optional) | Invarianten: Truppensumme ≥ Länderzahl, kein Land ohne Besitzer, Version steigt um 1 | ja |
| Architektur | xUnit (Reflection/NetArchTest) | Abhängigkeitsregeln der Schichten | ja |
| Application | xUnit | Idempotenz, Versionen, Zugberechtigung, Sichten ohne verdeckte Daten, JSON-Protokoll, Wiederaufnahme, Lobby-Abläufe (M4) | ja |
| Server-Integration | xUnit + `WebApplicationFactory` + SignalR-Client (Long Polling), SQLite-Datei je Test im Temp-Verzeichnis (nötig für den Neustart-Test) | Hub-Abläufe Ende-zu-Ende ohne Browser, mehrere Verbindungen | ja |
| Frontend-Unit | Angular-Test-Runner | Komponenten, `GameClient` (Versionslücken, Reconnect) | ja |
| E2E | Playwright (Chromium), `e2e/` | verkürzte Hotseat-Partie mit festem Seed: Setup, ganze Startaufstellung und erste Runde über die Oberfläche (Karte per Tastatur, Übergabe), Rest per deterministischem Bot über den Hub bis zum Sieg, danach Sieger-Anzeige im Browser; zweite Partie mit Missionen, festen Werten und Jokern (Optionen im Setup, Mission erst nach der Übergabe, Aufdecken bei Spielende); dritte Partie: ein Mensch gegen zwei KI-Sitze (KI-Pause 0); Barrierefreiheit (`a11y.spec.ts`, F-57): je Seite h1/`main`, zugängliche Namen aus dem Accessibility-Baum (CDP), Textkontrast AA, Bedienung per Tastatur, Übergabe- und Ergebnisdialog im Hotseat-Test, Mindestzahl geprüfter Texte, unbekanntes Farbformat als Fehler, mit Selbsttest der Prüfungen (ohne zusätzliche Abhängigkeit) | ab M1 (Workflow `e2e`), nur bei Änderungen an `frontend/`, `backend/src/`, `data/` oder `e2e/` |
| KI-Simulation | xUnit | 100 KI-Partien mit festen Seeds, ohne abgelehnte Aktion | ab M3 im normalen CI-Lauf: rund 5 s Laufzeit, daher kein eigener Nightly-Lauf nötig |

## 2. Konventionen
- Testnamen enthalten die Regel-ID: `GR_A04_TieGoesToDefender`.
- Kein echter Zufall: `SeededRandomSource(seed)` oder `ScriptedRandomSource([6,5,3, 6,2])` für exakte Würfel.
- Szenarien über einen `GameStateBuilder` statt über lange Aktionsfolgen.
- Golden-Master für deterministische Gesamtpartien: Seed + Aktionsliste → Hash des Endzustands (erstes Beispiel:
  `GameSetupTests.Golden_SetupForSeed42IsStable`). Ändert sich ein Golden-Wert, ist das eine Regeländerung und
  wird im PR begründet.
- `GameState` ist ein Record mit `ImmutableArray`-Feldern; deren Gleichheit ist eine Referenzgleichheit. Zustände
  werden deshalb über `GameStateCanonical` verglichen (`ContentEquals`, `ToCanonicalString` inklusive Zufallszustand),
  nie per `Equals`. Golden Master hashen die kanonische Form.
- Zufallsfolgen haben Referenzwerte, die unabhängig (Python) nachgerechnet sind.
- Exakte Würfel über `ScriptedRandomSource` und die interne Überladung `GameRules.Apply(…, IRandomSource)`
  (`InternalsVisibleTo` nur für `Conquer.Engine.Tests`); der Test prüft, dass alle Skriptwerte verbraucht sind.
- E2E: Server liefert das gebaute Frontend aus (`Conquer:WebRoot`), eigene SQLite-Datei je Lauf, fester Seed nur über
  `Conquer:AllowFixedSeed` und `/?seed=`; Warten über die Version am Element `main.game` (`data-version`), nie über feste Pausen.
- Würfelverteilung gegen exakte Wahrscheinlichkeiten (3 gegen 2, 1 gegen 1) mit festem Seed und Toleranz.
- Ganze Partien mit dem deterministischen Test-Bot `SimpleBot` (2–6 Spieler, feste Seeds): Terminierung, genau ein Sieger
  mit allen Ländern, alle anderen ausgeschieden, kein Ausgeschiedener am Zug, alle 42 Karten erhalten. Der Bot ist
  keine KI im Sinne von `AI.md`.
- Architekturtest `EngineDeterminismTests`: keine nichtdeterministischen APIs (`System.Random`, `Guid.NewGuid`,
  Uhrzeit, `TimeProvider`, `RandomNumberGenerator`, `GetHashCode`) im Engine-Quelltext ohne Kommentare und Strings;
  der Detektor selbst ist mit Positiv- und Negativbeispielen getestet.

## 3. CI-Ablauf (Schritt 5)
- Workflows mit Pfadfiltern: `backend/**`, `frontend/**`, `data/**`, `docs/**` (nur Linkcheck optional).
- Backend: `dotnet restore` (Cache), `dotnet build -warnaserror`, `dotnet test`, `dotnet format --verify-no-changes`,
  `dotnet list package --vulnerable --include-transitive` (Ausgabe wird ausgewertet, weil der Befehl auch bei
  Funden mit Exit-Code 0 endet).
- Frontend: `npm ci` (Cache), `prettier --check`, `ng lint`, `ng test --watch=false`, `ng build`, `npm audit --audit-level=high`.
- E2E (`e2e/**`, `frontend/**`, `backend/src/**`, `data/**`): Server-Build, Frontend-Build, Playwright (Chromium).
- Immer (ohne Pfadfilter, damit jeder PR einen Check hat): gitleaks (Binärdatei mit Prüfsumme).
- Actions sind auf Commit-SHAs gepinnt, die Version steht als Kommentar dahinter (`@<sha> # v5.1.0`). Aktualisieren:
  SHA des neuen Release-Tags per `gh api repos/actions/<name>/commits/<tag> -q .sha` ermitteln und in allen Workflows
  ersetzen (eigener `chore`-PR).
- CodeQL/Dependency-Review: erfordern für private Repos GitHub Advanced Security → nicht eingeplant (vor Nutzung prüfen).
