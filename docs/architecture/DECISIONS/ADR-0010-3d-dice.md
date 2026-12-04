# ADR-0010: 3D-Würfel mit three.js und cannon-es, Ergebnis vom Server

- Status: Angenommen (E-36, 05.12.2026)
- Datum: 2026-12-05

## Kontext
Der Projektinhaber wünscht realistische 3D-Würfel in der Kampfansicht, ähnlich „Dice So Nice“ (nur W6, Wurf nur per
Knopf). Die Spielregeln laufen ausschließlich auf dem Server (AGENTS.md §1.6); die Augenzahlen kommen aus dem
Ereignis `diceRolled`. Ein echter Physikwurf landet zufällig, die Anzeige muss aber genau den Serverwert zeigen.

## Entscheidung
- **Bibliotheken:** `three` 0.187.0 (Darstellung) und `cannon-es` 0.20.0 (Physik), beide MIT, exakt gepinnt
  (dependency-auditor: FREIGABE). `@dimforge/rapier3d-compat` verworfen (WASM, mehrere MB, CSP `wasm-unsafe-eval`).
- **Erst simulieren, dann abspielen:** Kommt der Wurf vom Server, simuliert der Client den Wurf vollständig
  (feste Schrittweite 1/60 s, bis alle Körper schlafen, höchstens 6 s) und liest je Würfel die oben liegende Fläche.
  Die Beschriftung des Würfels wird dann gegen den Körper gedreht (Achse auf Achse, eine der 24 Würfeldrehungen),
  sodass oben der Serverwert steht. Abgespielt werden die aufgezeichneten Lagen. Der Zufall der Simulation ist reine
  Darstellung.
- **Laden bei Bedarf:** `dice-3d.ts` wird per `import()` beim ersten Wurf geladen (eigener Chunk, ca. 130 kB
  gzip). Das Hauptbundle bleibt unverändert.
- **Rückfall:** Ohne WebGL2, bei einem Fehler beim Laden oder bei reduzierter Bewegung bleibt die bisherige
  2D-Rollphase. Die 2D-Würfel bleiben im DOM (Screenreader, Ergebnisanzeige) und werden nur während des 3D-Wurfs
  ausgeblendet. „Überspringen“ bricht den 3D-Wurf ab.

## Folgen
- `cannon-es` wird seit 2022 nicht mehr veröffentlicht. Das Risiko ist gering (nur Client, keine Eingaben von
  außen, keine Abhängigkeiten). Notausgang: Ein einzelner Würfel in einer Schachtel lässt sich bei Bedarf mit einer
  kleinen eigenen Starrkörper-Simulation ersetzen; die Zuordnung der Flächen bleibt gleich.
- `three` hat 0.x-Versionen; jede Minor-Version darf brechen. `three` und `@types/three` werden gemeinsam angehoben.
- Die Augenzahl im Protokoll und die Einheiten in der Kampfansicht ändern sich schon, während die Würfel rollen;
  nur die Eroberung wird erst nach dem Wurf angezeigt.
