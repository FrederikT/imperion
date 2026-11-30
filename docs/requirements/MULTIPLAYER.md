# Multiplayer

> Es gibt **kein Legacy-Verhalten, das im Multiplayer bewahrt werden muss** (HANDOFF §2, M-1).
> Technische Grundlage: ADR-0001, ADR-0002.

## 1. Identität und Sitze
- Kein Benutzerkonto. Beim Beitritt erhält der Client je Sitz ein zufälliges **Sitzungstoken** (256 Bit),
  das im `localStorage` liegt. Der Server speichert nur einen Hash.
- Ein Client darf mehrere Sitze halten (Hotseat). Aktionen werden nur für den Sitz angenommen, der am Zug ist
  und dessen Token die Verbindung besitzt (Gegenmittel zu M-2, S-4).

## 2. Lobby
- Anlegen → Einladungscode (6 Zeichen, ohne verwechselbare Zeichen) und Lobby-Leiter.
- Beitreten per Code oder aus der Liste offener Lobbys; max. 6 Sitze; Farbwahl atomar.
- Leiter kann vor Start Sitze entfernen und KI-Sitze hinzufügen. Verlässt der Leiter die Lobby, übernimmt der
  nächste **menschliche** Sitz (KI-Sitze leiten nicht); ohne Menschen wird die Lobby aufgelöst.
- Start durch den Leiter, sobald ≥ 2 Sitze besetzt sind und alle Menschen „bereit“ sind. Der **Server** erzeugt
  die Startaufstellung (ein Zustand für alle, Gegenmittel zu M-5).
- Umsetzung (ADR-0006): Lobbys nur im Speicher; das Mitgliedstoken aus Anlegen/Beitreten wird beim Start das
  Sitzungstoken desselben Sitzes. Der Leiter ist immer bereit; Regeländerungen nehmen die Bereitschaft der übrigen
  zurück. Verwaiste Lobbys verschwinden nach 24 h ohne Änderung, gestartete nach 60 min (sie dienen nur noch dem
  Neuladen). Jede Sicht trägt eine Version; Clients verwerfen ältere Stände. Entfernte oder gegangene Sitze verlassen
  mit allen ihren Verbindungen die Gruppe und erhalten `LobbyRemoved`. Während der Start die Partie anlegt, sind
  Beitreten, Verlassen und Änderungen gesperrt.

## 3. Hub-Schnittstelle (Entwurf)

| Richtung | Methode/Ereignis | Inhalt |
|---|---|---|
| C→S | `CreateGame(options)` | → `gameId`, Token(s) |
| C→S | `JoinGame(code, name)` | → Token |
| C→S | `Attach(gameId, tokens[])` | Verbindung an Sitze binden, → Snapshot |
| C→S | `SubmitAction(gameId, seat, actionId, expectedVersion, action)` | → `Accepted(version)` oder `Rejected(code)` |
| C→S | `GetSnapshot(gameId)` | → vollständige, gefilterte Sicht |
| S→C | `StateChanged(version, events, view)` | an alle Sitze der Partie, je Empfänger gefiltert |
| S→C | `AiStalled(gameId, version, seat, reason)` | KI-Durchlauf abgebrochen, Partie steht (Issue #34) |
| S→C | `SeatSubstituted(gameId, version, seat, turn, active)` | KI spielt den Zug eines abwesenden Menschen (F-55); `active=false`: Vertretung beendet |
| C→S | `/hubs/lobby`: `CreateLobby({name, colorId, public, options})`, `JoinLobby(code, name)` | → Lobby, eigener Sitz, Token (nur hier) |
| C→S | `/hubs/lobby`: `AttachLobby(lobbyId, token)`, `ListLobbies()` | Neuladen bzw. offene Lobbys |
| C→S | `/hubs/lobby`: `SetReady`, `SetColor`, `SetOptions`, `AddAi`, `RemoveSeat`, `LeaveLobby`, `StartLobby(lobbyId, token, seed?)` | → `{ok, errorCode}`; Änderungen kommen als `LobbyChanged` |
| S→C | `LobbyChanged(lobby)` | an alle Mitglieder; mit `gameId` nach dem Start |
| S→C | `LobbyClosed(lobbyId)` | letzter Mensch gegangen |
| S→C | `LobbyRemoved(lobbyId)` | an die Verbindungen eines entfernten oder gegangenen Sitzes |
| C→S | `/hubs/lobby`: `SendChat(lobbyId, token, text)`; `/hubs/game`: `SendChat(gameId, text)` | → `{ok, errorCode}` (`chat.empty`, `chat.tooLong`, `chat.limited`) |
| S→C | `ChatMessage({scope, id, sender, name, text, at})` | an alle Mitglieder bzw. alle verbundenen Geräte der Partie; Absender in der Partie ist der eigene (online) bzw. aktive Sitz |

## 4. Reconnect und Wiederaufnahme
- SignalR-Auto-Reconnect; nach Wiederverbindung `Attach` + Snapshot.
- Fehlt ein Mensch am Zug länger als ein konfigurierbares Limit (online), wird der Sitz für diesen Zug von der KI
  gespielt (F-55). Rückkehr jederzeit.
- Umsetzung (12.1): Abwesend heißt, keine Verbindung hält den Sitz, während andere Verbindungen der Partie bestehen
  (im Hotseat hält ein Gerät alle Sitze; fehlt es, wartet niemand, und es wird nichts übernommen). Geprüft wird nach
  jeder Aktion, beim Anbinden und beim Trennen. Nach `Conquer:AbsentTurnSeconds` (Standard 90, 0 = aus) spielt die KI
  den laufenden Zug dieses Sitzes mit dessen Sicht; alle erhalten `SeatSubstituted(gameId, version, seat, turn)`.
  Bindet sich der Sitz wieder an, endet die Vertretung vor der nächsten KI-Aktion (Meldung mit `active=false`). Je Partie
  läuft höchstens eine Wartezeit für den aktuellen (Sitz, Zug); Zugwechsel oder Rückkehr brechen sie ab, erneutes
  Trennen startet sie neu. In der Startaufstellung (Zug 0) gilt die Vertretung für jede Setzrunde des Sitzes bis zur
  Rückkehr. Die KI spielt mit voller Sicht des Sitzes (bleibt serverintern) und kann für ihn auch gewinnen.
- Serverneustart: Partien werden aus dem letzten Snapshot geladen (F-54).
- Umsetzung (12.2): Gibt der SignalR-Auto-Reconnect auf (Server länger weg, z. B. Neustart), baut der Client die
  Verbindung selbst neu auf und bindet sich mit denselben Tokens wieder an (`Attach`), nach 2, 5, 10, 20 und danach alle
  30 s; die Partie zeigt „Keine Verbindung … Neuer Versuch läuft“ und einen Knopf „Jetzt neu verbinden“. Antwortet der
  Server, nimmt die Partie aber nicht mehr an (aufgeräumt, kein Zugriff), enden die Versuche mit einem Hinweis. Ein Neuladen
  der Seite ist nicht nötig. Die Tokens jeder Partie liegen im `localStorage` (`conquer.tokens.<id>`), dazu ein Index
  `conquer.games` (ID, Zeitpunkt, Sitznamen, höchstens 20; ältere Einträge verlieren ihre Tokens). Die Startseite listet
  diese Partien mit „Fortsetzen“ und „Vergessen“ (F-37).

## 5. Verdeckte Informationen
Handkarten und Missionen anderer Spieler werden nie an fremde Sitze gesendet. Würfelergebnisse sind öffentlich.
Der Zufallszustand und die Reihenfolge von Nachzieh- und Ablagestapel werden nie übertragen (nur Anzahlen).

**Hotseat:** Eine Verbindung hält dort alle Sitze. Der Server sendet trotzdem nur die Sicht des **aktiven** Sitzes;
verdeckte Daten der übrigen Sitze erreichen den Browser nicht. Zwischen den Zügen zeigt die UI einen
Übergabebildschirm. Das schützt vor versehentlichem Mitlesen, nicht vor Mitspielern, die am selben Gerät auf den
Bildschirm schauen (akzeptiert).

## 6. Missbrauchsschutz
Serverseitige Validierung aller Eingaben, Längenlimits (Name 15, Chat 200 Zeichen), Rate-Limit je Verbindung,
keine Datenbankzugriffe vom Client. Umgesetzt (Issue #19): Hub-Filter mit `Conquer:CreateGamesPerMinute` (je IP-Adresse,
Standard 10) und `Conquer:CallsPerSecond` (je Verbindung, Standard 20, Stoß bis zum Doppelten); Überschreitung →
`HubException` mit `rate.limited`, nichts wird verarbeitet. Grenzen der Umsetzung: Hinter NAT (z. B. Schulnetz) teilen
sich alle Geräte das `CreateGame`-Kontingent einer Adresse; neue Verbindungen erhalten ein neues Kontingent. Für M4
(öffentlich erreichbar) sind ein Limit für den Verbindungsaufbau je Adresse und die Zusammenfassung von IPv6 auf /64
hinzugekommen (siehe unten).

**Verbindungsaufbau (11.4):** Neue Hub-Verbindungen (der `negotiate`-Aufruf jedes SignalR-Clients) sind je Adresse
begrenzt (`Conquer:ConnectionsPerMinute`, Standard 60); darüber antwortet der Server mit 429. Alle Grenzen je Adresse
fassen IPv6 auf das /64-Netz zusammen (ein Anschluss erhält meist ein ganzes /64), IPv4 in IPv6 zählt als IPv4. Damit
bringen neue Verbindungen kein beliebig frisches Kontingent mehr. Gezählt wird jeder Verbindungsaufbau, auch ein
direkter WebSocket ohne Aushandlung (`skipNegotiation`). Grenze der Umsetzung: Wer ein ganzes /48 hat, verfügt über
entsprechend viele /64-Kontingente; Übergangsadressen (6to4, Teredo) werden nicht auf ihre IPv4 zurückgeführt.

**Chat (F-10):** Text wird bereinigt (Steuerzeichen und Zeilenumbrüche zu Leerzeichen), 1–200 Zeichen, je Absender
(Sitz, nicht Verbindung) höchstens `Conquer:ChatMessagesPer10Seconds` (Standard 5) in 10 s. Kein Verlauf auf dem Server;
die Clients zeigen Text, nie Markup.

**Lobbys (M4, ADR-0006):** `CreateLobby` teilt sich das Kontingent mit `CreateGame`; höchstens 5 offene Lobbys je
Adresse und 500 offene je Server (gestartete zählen nicht mit, höchstens 2000 im Speicher, die ältesten fallen weg); `JoinLobby` je Adresse begrenzt (`Conquer:JoinLobbiesPerMinute`, Standard 60), damit
Einladungscodes nicht über viele Verbindungen durchprobiert werden.

**Nachtrag (15.11.2026, Review #35):** Hält eine Verbindung mehrere Sitze (Hotseat) und ist keiner davon am Zug
(z. B. eine KI zieht), erhält sie die Zuschauersicht ohne Hand und Mission. Hält sie genau einen Sitz (online), sieht
sie immer ihre eigene Sicht.
