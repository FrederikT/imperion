// Screenshots für die README (#94) aus dem laufenden Spiel.
// Voraussetzung: laufender Server mit gebautem Frontend, `npm --prefix e2e ci` (Playwright).
// Legt Testpartien und eine nicht gelistete Lobby in der Datenbank dieses Servers an.
// Aufruf: node tools/scripts/readme-screenshots.cjs [baseURL] [outDir]
const { join } = require("node:path");
const { chromium } = require(
  join(__dirname, "../../e2e/node_modules/@playwright/test"),
);
const base = process.argv[2] ?? "http://localhost:5021";
const out = process.argv[3] ?? join(__dirname, "../../docs/images");
// Fehlerbild außerhalb des Repos, damit es nie mit docs/images eingecheckt wird
const failure = join(
  require("node:os").tmpdir(),
  "readme-screenshots-fehler.png",
);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function newGame(page, map) {
  await page.goto(base + "/new");
  await page.getByLabel("Name von Spieler 1").fill("Anna");
  await page.getByLabel("Name von Spieler 2").fill("Robo");
  await page.getByLabel("Art von Spieler 2").selectOption("ai");
  await page.getByRole("button", { name: "Entfernen" }).nth(2).click();
  await page.locator("label.rule").first().locator("select").selectOption(map);
  await page
    .locator("label.rule", { hasText: "Startaufstellung" })
    .locator("select")
    .selectOption({ index: 3 });
  await page
    .locator('select:has(option[value="worldDomination"])')
    .selectOption("worldDomination");
  await page.getByRole("button", { name: "Partie starten" }).click();
  await page.waitForURL(/\/game\//);
  await sleep(1500);
}

async function ownLand(page, minArmies = 1) {
  return page
    .locator("[data-territory]")
    .evaluateAll(
      (els, min) =>
        els
          .map((e) => [
            e.getAttribute("data-territory"),
            e.getAttribute("aria-label"),
          ])
          .find(
            ([, l]) =>
              l.split(", ")[1].startsWith("Anna") &&
              parseInt(l.split(", ")[2], 10) >= min,
          )?.[0],
      minArmies,
    );
}

async function myTurn(page) {
  for (
    let i = 0;
    i < 120 &&
    /KI ist am Zug/.test(await page.locator("app-play-panel").innerText());
    i++
  )
    await sleep(500);
}

async function placeAll(page) {
  await myTurn(page);
  const id = await ownLand(page);
  await page.locator(`[data-territory="${id}"]`).dispatchEvent("click");
  const more = page.getByRole("button", { name: "Eine mehr" });
  if (await more.count())
    for (let i = 0; i < 45 && (await more.isEnabled()); i++) await more.click();
  try {
    await page
      .getByRole("button", { name: /^Setzen|^Hier setzen/ })
      .click({ timeout: 5000 });
  } catch (e) {
    await page.screenshot({ path: failure });
    console.log(await page.locator("app-play-panel").innerText(), id);
    throw e;
  }
  await sleep(1500);
}

let browser;
(async () => {
  browser = await chromium.launch({
    args: [
      "--use-gl=angle",
      "--use-angle=swiftshader",
      "--enable-unsafe-swiftshader",
      "--ignore-gpu-blocklist",
    ],
  });
  const page = await browser.newPage({
    viewport: { width: 1440, height: 900 },
  });
  await page.goto(base + "/");
  await sleep(800);
  await page.screenshot({ path: out + "/titel.png" });

  await page.goto(base + "/online");
  await page.getByLabel("Dein Name").fill("Anna");
  await page.getByLabel("In der Liste offener Lobbys zeigen").uncheck();
  await page.getByRole("button", { name: "Lobby anlegen" }).click();
  await page.locator(".code-value").waitFor();
  await sleep(800);
  await page.screenshot({ path: out + "/lobby.png" });

  await newGame(page, "antike");
  await page.screenshot({ path: out + "/karte-antike.png" });

  await newGame(page, "classic");
  const panel = () => page.locator("app-play-panel").innerText();
  for (let i = 0; i < 120; i++) {
    const text = await panel();
    if (/Setze \d|Verstärken: noch/.test(text)) await placeAll(page);
    else if (/Angriffsquelle/.test(text)) break;
    else await sleep(500);
  }
  await sleep(1500);
  await page.screenshot({ path: out + "/karte-modern.png" });

  await myTurn(page);
  // Angriff: eigenes Land mit Einheiten neben einem fremden
  const map = await (await page.request.get(base + "/api/maps/classic")).json();
  const lands = await page
    .locator("[data-territory]")
    .evaluateAll((els) =>
      Object.fromEntries(
        els.map((e) => [
          e.getAttribute("data-territory"),
          e.getAttribute("aria-label").split(", "),
        ]),
      ),
    );
  const mine = (id) => lands[id][1].startsWith("Anna");
  let from, to;
  for (const [a, b] of map.logic.edges) {
    for (const [x, y] of [
      [a, b],
      [b, a],
    ]) {
      if (!from && mine(x) && !mine(y) && parseInt(lands[x][2], 10) >= 4)
        [from, to] = [x, y];
    }
  }
  for (const id of [from, to]) {
    await page.locator(`[data-territory="${id}"]`).dispatchEvent("click");
    await sleep(300);
  }
  await page
    .getByRole("button", { name: "Kampf beginnen" })
    .click({ timeout: 8000 })
    .catch(async (e) => {
      await page.screenshot({ path: failure });
      throw e;
    });
  await sleep(800);
  await page.locator(".battle button.primary").first().click();
  await sleep(300);
  await page.screenshot({ path: out + "/kampf.png" });
  console.log("ok", from, to);
})()
  .catch((e) => {
    console.error(e);
    process.exitCode = 1;
  })
  .finally(() => browser?.close());
