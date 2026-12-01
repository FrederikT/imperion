# ADR-0008: Pause als Zustand der Engine

- Status: Angenommen (E-32, 01.12.2026; Einzelheiten als `VORSCHLAG` in GR-P-01 … GR-P-06)
- Datum: 2026-12-01

## Kontext
Online-Partien sollen pausiert werden können (E-32): Dauer 5/15/30/60 Minuten, vorzeitiges Weiter nur, wenn alle
zustimmen, nach Ablauf darf jeder weiterklicken. Während der Pause dürfen weder Spielaktionen noch Zeitlimits wirken
(KI-Sitze, KI-Vertretung, Verteidigungs-Zeitlimit, Zwangszugende). Die Pause muss einen Serverneustart überstehen.

## Entscheidung
- **Zustand in der Engine:** `GameState.Pause` (`PauseState(Until, RequestedBy, ResumeVotes)`), orthogonal zur Phase.
  Er reist im Snapshot mit (Neustart, Verdrängung), wird wie jede Änderung versioniert und verteilt (ADR-0002) und
  erscheint in der Sicht. Die kanonische Zeichenkette nimmt ihn nur auf, wenn er gesetzt ist.
- **Ein einziger Schutz:** Während der Pause lehnt die Engine jede Spielaktion mit `action.paused` ab, außer
  `VoteResume`; `ApplySystem` lehnt `ForceEndTurn` und `ResolveDefense` ab.
- **Operationen:**
  - `PauseGame(Until, RequestedBy)` – Systemaktion (ADR-0007), weil sie die Serverzeit trägt; die Zustimmung prüft
    der Server vor dem Einreichen. Abweichend von ADR-0007 nennt sie den beantragenden Sitz (nur für Anzeige und
    Protokoll) und trägt einen Zeitpunkt als Wert (die Engine liest weiterhin keine Uhr).
  - `VoteResume` – Client-Aktion (Weg über Token, Sitzprüfung, Idempotenz wie jede Aktion). Haben alle aktiven
    Menschen gestimmt, hebt die Engine die Pause im selben Übergang auf.
  - `ResumeGame(Now)` – Systemaktion für „Weiter“ nach Ablauf. Ausgelöst **nur** durch die Hub-Methode `ResumeGame`
    eines aktiven Menschen, nie durch einen Zeitgeber (kein automatisches Weiter, E-32). Der Server liest die Uhr und
    übergibt `Now`; die Engine vergleicht nur `Now >= Until`. Abweichung von ADR-0007 („Uhr und Zeitlimit kennt die
    Engine nicht“): Die Engine kennt hier einen Zeitpunkt als Wert, liest aber keine Uhr.
- **Zustimmung zum Start** prüft der Server, bevor er `PauseGame` einreicht; sie liegt nur im Serverspeicher
  (kurzlebig, 30 s), ein Neustart verwirft eine offene Anfrage. `PauseState` enthält nur die Stimmen fürs vorzeitige
  Weiter.
- **Hub-Vertrag** (nur aktive Menschensitze der Verbindung, per Token; Hotseat-Verbindungen mit mehr als einem
  Menschensitz werden abgelehnt):
  - `RequestPause(gameId, minutes)` – Dauer aus {5, 15, 30, 60}; höchstens eine offene Anfrage je Partie; Sperre 5 min
    nach Ablehnung für denselben Sitz.
  - `AnswerPause(gameId, requestId, accept)` – Zusage oder Ablehnung; die nötigen Zustimmer werden beim Antrag
    festgelegt (alle verbundenen aktiven Menschen).
  - `ResumeGame(gameId)` – „Weiter“ nach Ablauf.
  - Vorzeitiges Weiter: Aktion `voteResume` über `SubmitAction`.
  - Pushes: `PauseRequested` (auch bei jeder Zusage), `PauseRequestEnded` (gestartet, abgelehnt, verfallen,
    fehlgeschlagen); Beginn, Stimmen und Ende kommen als `StateChanged` mit `GamePaused`, `ResumeVoted`, `GameResumed`.
  - Fehler: `pause.invalidDuration`, `pause.requestPending`, `pause.noRequest` (Antwort ohne passende Anfrage),
    `pause.cooldown`, `pause.hotseat`, `pause.notVoter`; aus der Engine `action.alreadyPaused` (Antrag während der Pause),
    `action.notPaused`, `action.pauseNotOver` („Weiter“ vor Ablauf), `action.gameOver`.
- **Asymmetrie (bewusst, `VORSCHLAG`):** Den Beginn bestätigen nur verbundene Menschen, das vorzeitige Weiter alle aktiven
  Menschen. Wer getrennt ist, kann nicht abstimmen; solange jemand fehlt, endet die Pause erst nach Ablauf mit „Weiter“.
- **Server:** `AiDriver`, `AbsenceWatcher` und `DefenseTimer` handeln während der Pause nicht; eine laufende Vertretung
  endet mit Pausenbeginn (GR-P-02). Nach dem Weiter startet der Broadcast die Fristen neu (volle Dauer).
- **Begriff:** „Pause“ meint hier die Spielpause (`GameState.Pause`), nicht die KI-Wartezeit zwischen Aktionen
  (`AiActionDelayMs`, E-18).

## Konsequenzen
- Keine Änderung an Datenbank oder Repository; alte Snapshots laden mit `Pause = null`.
- Clients können Pausen nicht vortäuschen oder verkürzen: Spielaktion ist nur `VoteResume`; Antrag, Antwort und
  „Weiter“ sind Hub-Methoden, deren Wirkung der Server prüft und als Systemaktion einreicht.
- Versionssprünge durch Pause und Weiter ändern die Ableitung der KI-Seeds; sie bleibt deterministisch.

## Alternativen
- **Pause als Sitzungs- oder DB-Metadatum:** eigene Versionierung, eigener Push, Filter in jeder Komponente. Verworfen.
- **Pause als eigene Phase:** verlöre die laufende Phase (`AwaitDefense`, `Occupy`). Verworfen.
