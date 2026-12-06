# AGENTS.md – Arbeitsregeln für Coding-Agents und Menschen

> Gilt für jede Änderung in diesem Repository. Verbindliche Quelle ist diese Datei zusammen mit den Entscheidungen des
> Projektinhabers in `docs/requirements/DECISIONS.md`. Ein übergeordneter Projektauftrag existiert nicht (X-1, am
> 15.11.2026 vom Projektinhaber geschlossen); die Regeln wurden aus `HANDOFF.md` §3–§4 und den Vorgaben des
> Projektinhabers abgeleitet. Bei Widersprüchen zwischen dieser Datei und `DECISIONS.md` gilt die jüngere Entscheidung
> des Projektinhabers; der Widerspruch wird im PR gemeldet.

## 1. Grundsätze

1. **Legacy bleibt unverändert.** Das Repo `pbDS2h17a/VPR` und der lokale Ordner `../VPR` werden nur gelesen.
2. **Kein Copy-paste von Legacy-Code.** Java-Quellen werden nicht einfach kopiert, weil ihre Qualität gering ist.
   Inhalte (Regeln, Daten, Texte), Design und Grafiken des Legacy-Projekts dürfen verwendet werden; die Ersteller haben
   zugestimmt (E-23). Ausgenommen ist alles, was Rechte von Hasbro („Risiko“) berührt; diese sind nicht geprüft. Was
   übernommen wird, muss den Regeln dieser Datei genügen (Engine, Tests, Stil). Referenz bleiben `docs/analysis/*` und
   die Kartendaten. Legacy-Dateien werden immer aus dem Git-Objekt gelesen
   (`git -C ../VPR show 05d1969f:<pfad>`), nie aus dem Arbeitsverzeichnis (Windows-`autocrlf` verändert
   dort die Zeilenenden und damit die Hashes).
3. **Keine Secrets.** Keine Zugangsdaten, Tokens oder Verbindungszeichenfolgen mit Passwort im Repo.
   Konfiguration über Umgebungsvariablen oder User Secrets. gitleaks läuft in der CI.
4. **Sichtbarkeit nur nach Entscheidung.** Das Repo darf öffentlich sein (E-58, Projektinhaber trägt das Risiko der
   fehlenden markenrechtlichen Prüfung, volle Git-Historie). Die Sichtbarkeit ändert nur der Projektinhaber oder ein
   Agent auf dessen ausdrückliche Anweisung. Kein Workaround für fehlende GitHub-Funktionen.
5. **Keine kostenpflichtige Infrastruktur.** CI schlank halten (Pfadfilter, Caching, keine Matrix ohne Grund).
6. **Server-autoritativ.** Spielregeln laufen ausschließlich in `Conquer.Engine`. Clients senden Aktionen,
   der Server validiert und verteilt Ereignisse.
7. **Assets mit Herkunft.** Jede Datei unter `assets/` hat einen Eintrag in `assets/legacy/MANIFEST.json`
   (Quelle, Legacy-Commit, SHA-256, Lizenzstatus). Konvertierte Dateien entstehen per Skript.
   Rechte des Teams sind seit E-23 geklärt; offen bleiben Hasbro-Rechte und Material Dritter mit unbekannter Herkunft.
   Im Baum liegen nur noch Dateien mit geklärter Lizenz (E-40); neue Dateien mit Status `PRÜFEN` kommen nicht mehr ins
   Repo, weil es öffentlich sein darf (E-58). Ein öffentliches Deployment oder öffentliche Builds brauchen weiterhin eine
   markenrechtliche Prüfung oder eine ausdrückliche Entscheidung des Projektinhabers, das Risiko zu
   tragen (NF-16).

## 2. Branches und Commits

| Regel | Inhalt |
|---|---|
| `main` | Immer grün und lauffähig. **Keine direkten Pushes** (einzige Ausnahme: Bootstrap-Commit) |
| Branch-Namen | `feat/<thema>`, `fix/<thema>`, `docs/<thema>`, `chore/<thema>`, `test/<thema>`, `refactor/<thema>` |
| Umfang | Ein Branch = ein Thema = ein PR. Lieber mehrere kleine PRs als einen großen |
| Commits | Conventional Commits (`feat:`, `fix:`, `docs:`, `test:`, `chore:`, `refactor:`, `ci:`), deutsch oder englisch, aussagekräftige Zwischen-Commits |
| Gestapelte Branches | Erlaubt, wenn ein Schritt auf dem vorigen aufbaut. Der PR nennt die Basis. Ablauf beim Merge der Basis: (1) SHA der Basis notieren (`BASE=$(git rev-parse <basis-branch>)`). (2) **Vorher** den Folge-PR auf `main` umstellen (`gh pr edit <folge-nr> --base main`). GitHub **schließt** offene PRs, deren Basis-Branch per `--delete-branch` gelöscht wird, und ein geschlossener PR lässt sich nicht mehr umstellen (beobachtet bei #2). (3) Basis-PR mergen. (4) `git fetch && git rebase --onto origin/main $BASE <branch>`, `git push --force-with-lease` (nur auf den eigenen Feature-Branch). Zwischen (2) und (4) zeigt der Folge-PR auch die Commits der Basis, und das Umstellen allein startet keine CI. Gemergt wird er erst nach (4) und neuer grüner CI per Befehlsfolge aus §3; vorher prüfen, dass die Checks zur aktuellen Head-SHA gehören (`gh pr view <nr> --json headRefOid` gegen `git rev-parse HEAD`). Ändert der Rebase den Inhalt nicht, bleibt das Review gültig. Ist ein Folge-PR doch geschlossen worden: neuen PR öffnen, alten verlinken, Review-Kommentar übernehmen |

## 3. Schutz von `main`

Seit das Repo öffentlich ist (E-58), schützt GitHub `main` mit dem Ruleset `main-schutz` (E-59): Änderungen nur per
Pull Request und nur als Squash-Merge, Pflicht-Check `gitleaks`, kein Force-Push, kein Löschen, keine Ausnahmen (auch
nicht für den Projektinhaber), kein Pflicht-Approval (§5.6). Die übrigen Checks haben Pfadfilter und sind deshalb
nicht Pflicht; grüne CI sichert weiter Punkt 2, Fehler auf `main` fängt Punkt 3 auf. Den Pflicht-Check kann ein PR
über geänderte Workflow-Dateien selbst erfüllen: Bei PRs, die `.github/workflows/**` ändern, prüft das Review den
Workflow-Diff ausdrücklich, und Workflows aus Forks werden erst nach dessen Sichtung freigegeben. Zusätzlich gilt:

1. **Lokaler Schutz.** Nach jedem Klon: `git config core.hooksPath .githooks`. Der Hook
   `.githooks/pre-push` verweigert Pushes auf `refs/heads/main`, bevor der Server sie abweist. Er wird nie mit
   `--no-verify` umgangen.
   Reihenfolge beim Bootstrap: (a) Bootstrap-Commit auf `main` pushen, (b) erst danach den Hook aktivieren,
   (c) als Nachweis einen Testpush auf `main` ausführen, der abgewiesen werden muss.
2. **Merge nur per Befehlsfolge** (nie `--admin`, nie lokal mergen und pushen):
   ```bash
   gh pr checks <nr> --watch --fail-fast   # muss mit Exit-Code 0 enden
   gh pr merge <nr> --squash --delete-branch
   ```
   Alternativ `tools/scripts/merge-pr.sh <nr>`, sobald vorhanden.
   Der Workflow `security` (gitleaks) läuft ohne Pfadfilter für **jeden** PR. Damit hat jeder PR mindestens
   einen Check, und `gh pr checks --watch` endet nie mit „no checks reported“.
3. **CI auf `main` nach jedem Merge.** Schlägt sie fehl, hat ein Fix-PR Vorrang vor jeder neuen Arbeit.
4. **Review-Nachweis im PR.** Siehe §5.

## 4. Pull Requests

- Jeder PR nutzt `.github/pull_request_template.md` und füllt **alle** Abschnitte aus
  (Ziel, Basis, Features, Änderungen, Testnachweise, ADRs, Regeländerungen, Einschränkungen, Review-Ergebnis).
- Feature-IDs aus `docs/requirements/FEATURES.md` (`F-xx`) und Legacy-IDs (`L-xx`) werden referenziert.
- Regeländerungen gegenüber `docs/requirements/GAME_RULES.md` brauchen eine Freigabe des Projektinhabers.
- Architekturentscheidungen bekommen ein ADR unter `docs/architecture/DECISIONS/`.

## 5. Review-Ablauf

1. Der implementierende Agent öffnet den PR und wartet auf grüne CI.
2. Ein **anderer Agent** (Subagent mit frischem Kontext, ohne Kenntnis der Implementierungsgespräche)
   prüft den Diff gegen Ziel, Regeln, Tests und diese Datei.
3. Das Ergebnis wird als **PR-Kommentar** veröffentlicht, Format:
   ```
   ## Review (unabhängiger Agent)
   Ergebnis: FREIGABE | ÄNDERUNGEN NÖTIG
   | # | Schwere | Datei:Zeile | Befund | Empfehlung |
   ```
   Schweregrade: **KRITISCH** (blockiert Merge), **HOCH** (vor Merge beheben oder begründet zurückstellen),
   **MITTEL**, **NIEDRIG**, **HINWEIS**.
4. Findings KRITISCH/HOCH werden behoben; danach erneutes Review (mindestens der geänderten Stellen).
5. Ein Review durch denselben Agenten, der implementiert hat, wird **nie** als unabhängig ausgegeben.
6. Es gibt kein verpflichtendes GitHub-Approval und kein Bot-Konto.

## 6. Merge-Bedingungen

Gemergt wird (vom Agenten selbst) nur, wenn **alle** gelten:

- alle CI-Checks grün,
- keine offenen KRITISCH-Findings, HOCH-Findings behoben oder mit Begründung als Issue erfasst,
- PR-Vorlage vollständig ausgefüllt,
- Definition of Done (§7) erfüllt.

Danach: `gh pr merge <nr> --squash --delete-branch`, lokal `git switch main && git pull --ff-only`.

## 7. Definition of Done

- [ ] Code kompiliert ohne Warnungen (`TreatWarningsAsErrors` im Backend, `strict` im Frontend)
- [ ] Neue Regeln/Logik mit deterministischen Unit-Tests (fester Seed), Bugfixes mit Regressionstest
- [ ] `dotnet format --verify-no-changes`, ESLint und Prettier ohne Befund
- [ ] Architekturtest grün (`Conquer.Engine` ohne Abhängigkeit auf ASP.NET, SignalR, EF Core)
- [ ] Doku aktualisiert: `FEATURES.md` (Status), ggf. `GAME_RULES.md`, ADR, `ROADMAP.md`
- [ ] Keine Secrets, keine Assets ohne Manifest-Eintrag, kein kopierter Legacy-Code (§1.2)
- [ ] Unabhängiges Review dokumentiert, keine offenen KRITISCH-Findings
- [ ] UI-Änderungen: per Tastatur bedienbar, nicht nur über Farbe unterscheidbar

## 8. Tests

| Ebene | Werkzeug | Ort |
|---|---|---|
| Engine-Unit | xUnit | `backend/tests/Conquer.Engine.Tests` |
| Architektur | xUnit + Reflection/NetArchTest | `backend/tests/Conquer.Architecture.Tests` |
| Server/Integration | xUnit + `WebApplicationFactory` | `backend/tests/Conquer.Server.Tests` |
| Frontend-Unit | Angular-Test-Runner | `frontend/` |
| E2E | Playwright | `e2e/` (ab M1) |

Zufall nur über die injizierbare Zufallsquelle der Engine; Tests verwenden feste Seeds.

## 9. Blockaden

Fehlen Rechte, Werkzeuge oder Entscheidungen: **dokumentieren und stoppen**, nicht umgehen.
Offene Produktentscheidungen stehen in `docs/requirements/DECISIONS.md`. Nur Entscheidungen, die den
aktuellen Schritt tatsächlich blockieren, unterbrechen die Arbeit.
