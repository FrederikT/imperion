# ADR-0002: SignalR mit Versionsnummer pro Spielzustand und Idempotenzschlüssel pro Aktion

- Status: Angenommen
- Datum: 2026-11-13

## Kontext
Legacy synchronisiert über `last_change`-Polling mit Read-Modify-Write (P-4), erzeugt Rückkopplungen (M-4),
wendet doppelte Klicks doppelt an (M-9) und kennt keinen Reconnect (M-8).

## Entscheidung
- Transport: ASP.NET Core SignalR, eine Gruppe pro Partie.
- Jede Client-Aktion trägt `actionId` (UUID, vom Client erzeugt) und `expectedVersion`.
- Der Server verarbeitet Aktionen einer Partie strikt seriell. Bereits gesehene `actionId` → das gespeicherte
  Ergebnis wird erneut geliefert, ohne erneute Anwendung. `expectedVersion != Version` → Ablehnung `StaleVersion`
  mit aktueller Version.
- Jede Zustandsänderung erhöht `Version` um genau 1 und wird als `StateChanged(version, events, view)` gepusht.
- Clients wenden Nachrichten nur in Versionsreihenfolge an; bei einer Lücke fordern sie `GetSnapshot(gameId)` an.
- Reconnect: Client verbindet sich mit Sitzungstoken neu und erhält den aktuellen Snapshot.

## Konsequenzen
- Exakt-einmal-Semantik aus Sicht der Spielregeln, auch bei Netzwiederholungen.
- Idempotenzschlüssel werden je Partie begrenzt aufbewahrt (z. B. die letzten 256 oder bis Partieende).
- Keine Rückkopplung: Clients schreiben nie Zustand, sie senden nur Absichten.

## Alternativen
- Optimistische Client-Updates mit Rollback: unnötig bei einem rundenbasierten Spiel.
- Reine Snapshots ohne Ereignisse: einfacher, aber Animationen (Würfel, Eroberung) brauchen Ereignisse.

## Nachtrag (14.11.2026, umgesetzt in #17)
- Gemerkt werden nur **angenommene** Aktionen, gebunden an Sitz und Aktion; eine Ablehnung wird nicht gemerkt.
  Nach einer Ablehnung (z. B. `session.staleVersion`) sendet der Client eine neue `actionId`. Dieselbe `actionId` mit
  anderem Sitz oder anderer Aktion wird mit `session.actionIdReused` abgelehnt.
- Die Schlüssel liegen im Speicher (letzte 256 je Partie) und zusätzlich in `ProcessedActions`. Nach einem
  Serverneustart werden sie nicht geladen: Ein Netz-Retry erhält dann `session.staleVersion` statt des gespeicherten
  Ergebnisses. Das ist sicher (keine doppelte Anwendung); der Client lädt den Snapshot nach.
- Speichern läuft ohne Abbruch durch den Client; bei einem Speicherfehler wird die Sitzung verworfen und aus der
  Persistenz neu geladen.

## Nachtrag (14.11.2026, umgesetzt in #18)
- Statt einer SignalR-Gruppe je Partie verteilt der Server über eine Registry je Verbindung, weil jede Verbindung eine
  eigene Sicht und eigene geschwärzte Ereignisse erhält (ein Gruppen-Broadcast scheidet dafür aus).
- Verteilt wird innerhalb der Sitzungssperre aus genau dem Folgezustand der Aktion: Version, Ereignisse und Sicht einer
  `StateChanged`-Nachricht gehören zusammen, und Nachrichten einer Partie gehen in Versionsreihenfolge hinaus.
- Eine Idempotenz-Wiederholung liefert das gespeicherte Ergebnis, wird aber nicht erneut verteilt.
- Jede Sendung hat eine Zeitgrenze (5 s); Fehler werden je Empfänger protokolliert. Ein Empfänger, der eine Version
  verpasst, erkennt die Lücke und lädt den Snapshot. Eine Ausgangswarteschlange je Verbindung (Issue #60) reiht unter der Sperre ein und sendet danach; ein langsamer Empfänger hält die Partie nicht mehr auf, bei mehr als 64 wartenden Nachrichten wird verworfen; nach Verwerfen oder Sendefehler erhält die Verbindung, sobald ihre Schlange leer ist, `Resync` und lädt den Snapshot nach.

## Nachtrag (15.11.2026, Issue #19, #31)
- Inaktive Sitzungen (Standard 30 min) werden aus dem Speicher verdrängt. Für die Idempotenz wirkt das wie ein
  Neustart je Partie: Die Schlüssel im Speicher entfallen, ein Netz-Retry erhält `session.staleVersion`.
- Verdrängt wird nur unter der Sitzungssperre (keine laufende Aktion). Eine verdrängte Sitzung schreibt nie wieder;
  wer sie noch hält, erhält `session.staleVersion` und lädt nach. Damit bleibt es bei einem Schreiber je Partie.
- `ProcessedActions` werden beim Spielende gelöscht (NF-15). Ein Retry der Siegaktion nach Verdrängung oder Neustart
  erhält dann den Engine-Fehler `action.gameOver`; die Partie bleibt unverändert.
