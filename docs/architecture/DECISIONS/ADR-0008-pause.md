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
  - `PauseGame(Until, RequestedBy)` – Systemaktion (ADR-0007), weil sie Serverzeit und die eingesammelte Zustimmung
    trägt. Abweichend von ADR-0007 nennt sie den beantragenden Sitz (nur für Anzeige und Protokoll).
  - `VoteResume` – Client-Aktion (Weg über Token, Sitzprüfung, Idempotenz wie jede Aktion). Haben alle aktiven
    Menschen gestimmt, hebt die Engine die Pause im selben Übergang auf.
  - `ResumeGame(Now)` – Systemaktion nach Ablauf; die Engine prüft `Now >= Until`. Die Uhr liest nur der Server.
- **Zustimmung zum Start** liegt nur im Serverspeicher (kurzlebig, 30 s); ein Neustart verwirft eine offene Anfrage.
- **Server:** `AiDriver`, `AbsenceWatcher` und `DefenseTimer` handeln während der Pause nicht; eine laufende Vertretung
  endet mit Pausenbeginn. Nach dem Weiter startet der Broadcast die Fristen neu (volle Dauer).

## Konsequenzen
- Keine Änderung an Datenbank oder Repository; alte Snapshots laden mit `Pause = null`.
- Clients können Pausen nicht vortäuschen oder verkürzen; nur `VoteResume` ist eine Client-Aktion.
- Versionssprünge durch Pause und Weiter ändern die Ableitung der KI-Seeds; sie bleibt deterministisch.

## Alternativen
- **Pause als Sitzungs- oder DB-Metadatum:** eigene Versionierung, eigener Push, Filter in jeder Komponente. Verworfen.
- **Pause als eigene Phase:** verlöre die laufende Phase (`AwaitDefense`, `Occupy`). Verworfen.
