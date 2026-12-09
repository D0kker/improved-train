const { chromium } = require("playwright");
const fs = require("node:fs");
const out = process.env.ECHO_EVIDENCE_DIR || __dirname;
const preview = process.env.ECHO_PREVIEW_URL || "http://127.0.0.1:8083";
const name = "Mechs",
  tag = "007";
const fixture = {
  player: {
    puuid: "synthetic-owner",
    gameName: name,
    tagLine: tag,
    platformRegion: "la1",
    profileIconId: 29,
  },
  summary: {
    puuid: "synthetic-owner",
    gameName: name,
    tagLine: tag,
    matchesAnalyzed: 5,
    wins: 1,
    losses: 4,
    winRate: 20,
    uniquePlayersEncountered: 40,
    repeatedPlayers: 2,
    dataUpdatedAt: "2026-12-09T12:00:00Z",
  },
  matches: {
    page: 1,
    pageSize: 5,
    totalCount: 5,
    items: Array.from({ length: 5 }, (_, i) => ({
      riotMatchId: "LA1_fixture" + i,
      queueId: 420,
      gameStartTimestamp: "2026-12-09T12:00:00Z",
      gameDurationSeconds: 1800,
      championId: 1,
      championName: "Annie",
      kills: 4,
      deaths: 2,
      assists: 7,
      win: i === 0,
      itemIds: [1001, 0, 0, 0, 0, 0, 3340],
    })),
  },
  encounters: [],
  coverage: {
    status: "complete",
    participants: 1,
    matchIdsObtained: 5,
    uniqueMatchIds: 5,
    matchesRecovered: 5,
    players: [
      {
        puuid: "synthetic-owner",
        requested: 5,
        matchIds: 5,
        eligibleMatches: 5,
        limited: false,
      },
    ],
    failures: [],
  },
};
(async () => {
  const browser = await chromium.launch({ headless: true });
  const metrics = [];
  let active = null;
  let status = 200;
  for (const [w, h, label] of [
    [1672, 941],
    [1440, 900],
    [1366, 768],
    [1024, 768],
    [768, 1024],
    [390, 844],
    [683, 384, "zoom-200"],
  ]) {
    const page = await browser.newPage({ viewport: { width: w, height: h } });
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    await page.route("**/api/v1/**", async (route) => {
      const u = route.request().url();
      if (u.includes("/ranked"))
        return route.fulfill({
          json: {
            entries: [
              {
                queueType: "RANKED_SOLO_5x5",
                tier: "GRANDMASTER",
                division: "I",
                leaguePoints: 1391,
              },
            ],
            observedAt: "2026-12-09T12:00:00Z",
          },
        });
      if (u.includes("/active-game"))
        return route.fulfill({ status, json: active });
      return route.fulfill({ json: fixture });
    });
    await page.route("**/api/assets/**", (route) =>
      route.fulfill({ status: 404, body: "" }),
    );
    await page.goto(preview + "/player/Mechs/007?platformRegion=la1");
    await page.getByText("1391 LP", { exact: true }).waitFor();
    await page
      .getByText("No se encontró partida activa", { exact: true })
      .waitFor();
    await page.screenshot({ path: `${out}/home-${label || w + "x" + h}.png` });
    const m = await page.evaluate(() => {
      const rect = (el) => {
        const r = el.getBoundingClientRect();
        return {
          x: r.x,
          y: r.y,
          width: r.width,
          height: r.height,
          right: r.right,
          bottom: r.bottom,
        };
      };
      const card = document.querySelector(".player-identity-card");
      const cr = rect(card);
      const selectors = [
        ".competitive-profile-main",
        ".player-identity-copy",
        ".player-ranked",
        ".ranked-value",
        ".ranked-value strong",
        ".ranked-value span",
        ".profile-actions",
        ".profile-session-inline",
      ];
      const groups = Object.fromEntries(
        selectors.map((s) => [s, rect(card.querySelector(s))]),
      );
      const outside = Object.entries(groups)
        .filter(
          ([s, r]) =>
            r.x < cr.x - 1 ||
            r.right > cr.right + 1 ||
            r.y < cr.y - 1 ||
            r.bottom > cr.bottom + 1,
        )
        .map(([s]) => s);
      const clipped = [...card.querySelectorAll("h1,strong,.ranked-value span")]
        .filter(
          (el) =>
            el.scrollHeight > el.clientHeight + 1 ||
            el.scrollWidth > el.clientWidth + 1,
        )
        .map((el) => el.className || el.tagName);
      const overlaps = [];
      for (const pair of [
        [".profile-actions .ui-button", ".profile-freshness"],
        [".active-game-status", ".competitive-session-meta"],
        [".competitive-profile-main", ".profile-actions"],
        [".profile-actions", ".profile-session-inline"],
        [".player-identity-copy", ".player-ranked"],
      ]) {
        const a = card.querySelector(pair[0]),
          b = card.querySelector(pair[1]);
        if (a && b) {
          const x = rect(a),
            y = rect(b);
          if (
            Math.min(x.right, y.right) - Math.max(x.x, y.x) > 1 &&
            Math.min(x.bottom, y.bottom) - Math.max(x.y, y.y) > 1
          )
            overlaps.push(pair);
        }
      }
      return {
        overlaps,
        viewport: innerWidth,
        scrollWidth: document.documentElement.scrollWidth,
        card: cr,
        groups,
        outside,
        clipped,
      };
    });
    if (
      m.scrollWidth > w ||
      m.outside.length ||
      m.clipped.length ||
      m.overlaps.length ||
      errors.length
    )
      throw Error(
        JSON.stringify({
          ...m,
          errors,
          ancestors: await page
            .locator(".player-identity-card")
            .evaluate((el) => {
              const a = [];
              while (el) {
                const c = getComputedStyle(el),
                  r = el.getBoundingClientRect();
                a.push({
                  cls: el.className,
                  width: r.width,
                  x: r.x,
                  display: c.display,
                  grid: c.gridTemplateColumns,
                  minWidth: c.minWidth,
                });
                el = el.parentElement;
              }
              return a;
            }),
        }),
      );
    const retry = page.getByRole("button", { name: "Volver a comprobar" });
    await retry.focus();
    await page.keyboard.press("Enter");
    await page
      .getByText("No se encontró partida activa", { exact: true })
      .waitFor();
    if (w === 1366) {
      status = 403;
      await retry.click();
      await page
        .getByText("Información no disponible o restringida", { exact: true })
        .waitFor();
      status = 500;
      await retry.click();
      await page
        .getByText("No se pudo comprobar si hay una partida en curso.", {
          exact: true,
        })
        .waitFor();
      status = 200;
      active = {
        gameId: 1,
        queueId: 420,
        gameStartTime: "2026-12-09T12:00:00Z",
        gameLengthSeconds: 120,
        participants: [],
      };
      await retry.click();
      await page
        .getByRole("link", { name: "Ver partida en curso →" })
        .waitFor();
      await page.screenshot({ path: `${out}/home-active-1366x768.png` });
      active = null;
    }
    fixture.player.gameName = fixture.summary.gameName =
      "NombreDeJugadorExtremadamenteLargo";
    await page.reload();
    await page.getByText("1391 LP", { exact: true }).waitFor();
    const wide = await page.evaluate(
      () => document.documentElement.scrollWidth > innerWidth,
    );
    if (wide) throw Error("Long name overflow " + w);
    fixture.player.gameName = fixture.summary.gameName = name;
    metrics.push({
      ...m,
      label: label || w + "x" + h,
      jsErrors: errors,
      longNameNoHorizontalOverflow: !wide,
    });
    await page.close();
  }
  fs.writeFileSync(
    `${out}/layout-metrics.json`,
    JSON.stringify(metrics, null, 2),
  );
  await browser.close();
  console.log(
    JSON.stringify(
      metrics.map((m) => ({
        viewport: m.label,
        height: m.card.height,
        scrollWidth: m.scrollWidth,
        outside: m.outside,
        clipped: m.clipped,
      })),
    ),
  );
})().catch((e) => {
  console.error(e);
  process.exit(1);
});
