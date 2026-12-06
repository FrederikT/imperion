# Nicht-funktionale Anforderungen

| # | Bereich | Anforderung |
|---|---|---|
| NF-01 | Kosten | Keine kostenpflichtige Infrastruktur; CI im Rahmen des GitHub-Free-Kontingents (Pfadfilter, Caching) |
| NF-02 | Sicherheit | Keine Secrets im Repo; gitleaks in der CI; Eingaben serverseitig validiert; keine Client-DB-Zugriffe |
| NF-03 | Abhängigkeiten | `dotnet list package --vulnerable` und `npm audit --audit-level=high` ohne Befund |
| NF-04 | Determinismus | Gleicher Seed + gleiche Aktionen → identischer Zustand (Hash-Vergleich im Test) |
| NF-05 | Latenz | Aktion → `StateChanged` beim Absender < 200 ms lokal (ohne Animation) |
| NF-06 | Robustheit | Doppelte/veraltete Aktionen ändern den Zustand nicht (ADR-0002) |
| NF-07 | Wartbarkeit | `Conquer.Engine` ohne Framework-Abhängigkeit (Architekturtest); `TreatWarningsAsErrors`; TS `strict` |
| NF-08 | Testabdeckung | Engine-Regeln ≥ 90 % Zeilenabdeckung; jede Regel aus `GAME_RULES.md` hat mindestens einen Test mit Regel-ID im Namen |
| NF-09 | Browser | Aktuelle Chrome, Firefox, Edge, Safari; Partie ab 1024 px Breite |
| NF-10 | Barrierefreiheit | WCAG 2.2 AA als Ziel für Menüs und Lobby; Karte per Tastatur bedienbar |
| NF-11 | Lokalisierung | Deutsch zuerst; Texte zentral (i18n-fähig), keine Strings im Engine-Code |
| NF-12 | Lizenzen | Jedes Asset im Manifest mit Herkunft, Lizenzstatus und Verwendungszweck; Credits-Screen für CC BY; Assets mit Status `PRÜFEN` nicht ungeprüft veröffentlichen (E-9; Teamrechte geklärt durch E-23, Hasbro-Rechte offen). Ausnahme E-58: entfernte Fassungen in der Git-Historie; im Baum liegen nur Dateien mit geklärter Lizenz (E-40) |
| NF-13 | Betrieb | Ein Prozess (Server liefert Frontend aus), SQLite-Datei, Konfiguration über Umgebungsvariablen |
| NF-14 | Logging | Strukturiertes Logging (`ILogger`), keine Tokens/Personendaten in Logs |
| NF-15 | Aufbewahrung | Beendete Partien samt Ereignissen 30 Tage, verwaiste Lobbys 24 h, `ProcessedActions` bis Partieende; Chat nur im Speicher. Bereinigung per Hintergrunddienst (Gegenmittel zu Legacy-Befund D-4). Umgesetzt (Issue #19): `MaintenanceService` stündlich (`Conquer:MaintenanceIntervalMinutes`), Frist `Conquer:FinishedGameRetentionDays` (30), `ProcessedActions` beim Speichern des Spielendes gelöscht; inaktive Sitzungen nach `Conquer:SessionIdleMinutes` (30) aus dem Speicher (Laden bei Bedarf aus SQLite) |
| NF-16 | Branding | Name „Imperion“ (E-37, ersetzt E-8). Keine fremden Marken, Logos oder Verweise auf Anleitungen Dritter im Spiel. Eine rechtliche Einschätzung liegt nicht vor. Deshalb keine Veröffentlichung ohne markenrechtliche Prüfung oder eine ausdrückliche Entscheidung des Projektinhabers, das Risiko zu tragen (Veröffentlichung meint jedes Deployment und jeden Build außerhalb des Repos, auch eine Vorführung über das Internet). Ausnahme E-58: Das Repo selbst darf öffentlich sein; das Risiko trägt der Projektinhaber. Keine offiziellen Risiko-Logos oder geschützten Gestaltungselemente ohne Prüfung |
