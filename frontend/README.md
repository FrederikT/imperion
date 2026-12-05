# Frontend (Angular)

Web-Client für „Imperion“ (E-37). Enthält **keine Spielregeln**; alle Regeln laufen serverseitig
(`docs/architecture/ARCHITECTURE.md`).

| Befehl                 | Zweck                                 |
| ---------------------- | ------------------------------------- |
| `npm start`            | Dev-Server auf http://localhost:4200  |
| `npm run lint`         | ESLint (inkl. Template-Accessibility) |
| `npm run format:check` | Prettier-Prüfung                      |
| `npm run test:ci`      | Unit-Tests (Vitest) einmalig          |
| `npm run build`        | Produktions-Build nach `dist/`        |

Das Favicon ist noch die Angular-Vorgabe. Ein eigenes Favicon wird neu erstellt; das Legacy-Icon
`btn_lobby_host.ico` (A-11) ist seit E-40 entfernt.
