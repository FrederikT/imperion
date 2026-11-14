# Frontend (Angular)

Web-Client für „Risiko - die bib Version“ (E-8). Enthält **keine Spielregeln**; alle Regeln laufen serverseitig
(`docs/architecture/ARCHITECTURE.md`).

| Befehl                 | Zweck                                 |
| ---------------------- | ------------------------------------- |
| `npm start`            | Dev-Server auf http://localhost:4200  |
| `npm run lint`         | ESLint (inkl. Template-Accessibility) |
| `npm run format:check` | Prettier-Prüfung                      |
| `npm run test:ci`      | Unit-Tests (Vitest) einmalig          |
| `npm run build`        | Produktions-Build nach `dist/`        |

Das Favicon ist noch die Angular-Vorgabe. Der Legacy-Kandidat `assets/legacy/icons/btn_lobby_host.ico` (A-11) liegt
seit E-9 im Repo, hat aber Lizenzstatus PRÜFEN; er wird mit der UI (Schritt 7.8) eingebunden und nicht ungeprüft
veröffentlicht.
