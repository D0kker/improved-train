import { mkdir, writeFile } from "node:fs/promises";
import { resolve } from "node:path";
const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.INSIGHTS_PREVIEW || "http://192.168.100.50:18115";
const output = resolve(
  process.argv[2] || "docs/features/ECHO_CHAMPION_INSIGHTS_01/captures",
);
await mkdir(output, { recursive: true });
const tier = await fetch(
  base + "/api/v1/champions/tier-list?includeZeroWins=true",
).then((r) => {
  if (!r.ok) throw new Error("Tier API unavailable");
  return r.json();
});
const selected = [...tier.champions].sort(
  (a, b) => b.games - a.games || a.championId - b.championId,
)[0];
if (!selected) throw new Error("No PostgreSQL observations");
const filters = new URLSearchParams({
  role: "ALL",
  patch: tier.context.patch ?? "unknown",
  includeZeroWins: "true",
  search: selected.championName,
});
if (tier.context.queueId !== null)
  filters.set("queueId", String(tier.context.queueId));
if (tier.context.region) filters.set("region", tier.context.region);
const browser = await chromium.launch({ headless: true });
const results = [];
try {
  for (const [width, height] of [
    [1672, 941],
    [1440, 900],
    [1366, 768],
    [1024, 768],
    [768, 1024],
    [390, 844],
  ]) {
    const page = await browser.newPage({
      viewport: { width, height },
      locale: "es",
    });
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto(base + "/tier-list?" + filters);
    const action = page.locator(
      `a.tier-insights-link[href^="/champions/${selected.championId}?role=${selected.role}"]`,
    );
    await action.waitFor();
    const target = await action.getAttribute("href");
    const linkBounds = await action.boundingBox();
    if (linkBounds.width < 44 || linkBounds.height < 44)
      throw new Error("Small row action");
    const tierOverflow = await page.evaluate(
      () => document.documentElement.scrollWidth > innerWidth,
    );
    if (tierOverflow) throw new Error("Tier List overflow " + width);
    await page.screenshot({
      path: resolve(output, `tier-list-${width}.png`),
      fullPage: true,
    });
    const responsePromise = page.waitForResponse(
      (response) =>
        response.url().includes("/api/v1/champions/") &&
        response.url().includes("/insights?"),
    );
    await action.focus();
    await page.keyboard.press("Enter");
    await page.locator(".insights-header").waitFor();
    await page.evaluate(async () => {
      await document.fonts.ready;
      await Promise.all(
        [...document.images].map((i) =>
          i.complete
            ? Promise.resolve()
            : new Promise((r) => {
                i.onload = r;
                i.onerror = r;
              }),
        ),
      );
    });
    const response = await responsePromise;
    if (!response.ok())
      throw new Error("Insights API failure " + response.status());
    const data = await response.json();
    for (const key of [
      "games",
      "wins",
      "losses",
      "winRate",
      "wilsonLower95",
      "wilsonUpper95",
      "tier",
    ])
      if (data.summary[key] !== selected[key])
        throw new Error("Tier summary drift " + key);
    const metrics = await page.evaluate(() => {
      const small = [...document.querySelectorAll("main a,main button")]
        .filter((e) => {
          const r = e.getBoundingClientRect();
          return r.width < 44 || r.height < 44;
        })
        .map((e) => e.textContent);
      const boxes = [
        ...document.querySelectorAll(".insights-grid > .insights-panel"),
      ].map((e) => e.getBoundingClientRect());
      const overlap =
        Math.min(boxes[0].right, boxes[1].right) -
          Math.max(boxes[0].left, boxes[1].left) >
          1 &&
        Math.min(boxes[0].bottom, boxes[1].bottom) -
          Math.max(boxes[0].top, boxes[1].top) >
          1;
      const metricGrid = getComputedStyle(
        document.querySelector(".insights-result"),
      );
      return {
        metricColumns: metricGrid.gridTemplateColumns.split(" ").length,
        metricRows: metricGrid.gridTemplateRows.split(" ").length,
        overflow: document.documentElement.scrollWidth > innerWidth,
        small,
        overlap,
        sections: document.querySelectorAll(".insights-panel").length,
        gold: getComputedStyle(
          document.querySelector(".insights-score .ui-stat-card__value"),
        ).color,
        mint: getComputedStyle(
          document.querySelector(".insights-winrate .ui-stat-card__value"),
        ).color,
      };
    });
    if (
      metrics.overflow ||
      metrics.overlap ||
      metrics.small.length ||
      metrics.sections !== 3 ||
      metrics.metricColumns !== 3 ||
      metrics.metricRows !== 1 ||
      errors.length
    )
      throw new Error(JSON.stringify({ width, ...metrics, errors }));
    await page.screenshot({
      path: resolve(output, `insights-${width}.png`),
      fullPage: true,
    });
    await page.getByRole("link", { name: "← Volver a Tier List" }).click();
    await action.waitFor();
    const back = new URL(page.url());
    if (
      back.searchParams.get("search") !== selected.championName ||
      back.searchParams.get("includeZeroWins") !== "true" ||
      back.searchParams.get("role") !== "ALL"
    )
      throw new Error("Return filters lost");
    results.push({
      width,
      height,
      ...metrics,
      summaryMatchesTierList: true,
      keyboardNavigation: true,
      returnFiltersPreserved: true,
    });
    await page.close();
  }
  await writeFile(
    resolve(output, "results.json"),
    JSON.stringify(
      {
        source: "PostgreSQL read-only preview",
        championId: selected.championId,
        role: selected.role,
        results,
      },
      null,
      2,
    ),
  );
  console.log(JSON.stringify(results, null, 2));
} finally {
  await browser.close();
}
