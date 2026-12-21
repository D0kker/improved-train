import { mkdir, writeFile } from "node:fs/promises";
import { resolve } from "node:path";

const playwrightModule = process.env.PLAYWRIGHT_MODULE || "playwright";
const { chromium } = await import(playwrightModule);
const base = process.env.TIER_LIST_BASE || "http://127.0.0.1:8080";
const output = resolve(process.argv[2] || "captures/tier-list-redesign");
const viewports = [
  [1920, 1080],
  [1672, 941],
  [1440, 900],
  [1366, 768],
  [1024, 768],
  [768, 1024],
  [390, 844],
  [360, 800],
];
const locales = ["es", "en", "pt-BR"];
await mkdir(output, { recursive: true });
const browser = await chromium.launch({
  headless: true,
  args: ["--no-sandbox"],
});
const results = [];
try {
  for (const locale of locales) {
    const context = await browser.newContext({
      viewport: { width: 1440, height: 900 },
      locale,
    });
    await context.addCookies([
      { name: "echo-locale", value: locale, url: base },
    ]);
    const page = await context.newPage();
    const params = new URLSearchParams({
      patch: "16.24",
      queueId: "420",
      region: "la1",
    });
    await page.goto(`${base}/tier-list?${params}`, {
      waitUntil: "networkidle",
    });
    await page.locator(".tier-table tbody tr").first().waitFor({
      timeout: 15000,
    });
    await page.evaluate(() => document.fonts.ready);

    for (const view of ["table", "grid"]) {
      if (view === "grid") {
        await page.locator(".tier-view-switch button").nth(1).click();
        await page.locator(".tier-row").first().waitFor({ timeout: 5000 });
      }
      for (const [width, height] of viewports) {
        await page.setViewportSize({ width, height });
        const metric = await page.evaluate(({ width, locale, view }) => ({
          width,
          locale,
          view,
          viewportWidth: innerWidth,
          pageWidth: document.documentElement.scrollWidth,
          documentOverflow: document.documentElement.scrollWidth > innerWidth,
          tableCount: document.querySelectorAll(".tier-table tbody tr").length,
          gridRows: document.querySelectorAll(".tier-row").length,
          links: [...document.querySelectorAll("a")].filter((a) =>
            a.href.includes("/champions/"),
          ).length,
        }), { width, locale, view });
        if (metric.documentOverflow)
          throw new Error(JSON.stringify(metric));
        if (view === "table" && metric.tableCount === 0)
          throw new Error(`Missing table entries: ${JSON.stringify(metric)}`);
        if (view === "grid" && metric.gridRows === 0)
          throw new Error(`Missing grid entries: ${JSON.stringify(metric)}`);
        if (width === 1440 || width === 390) {
          await page.screenshot({
            path: resolve(output, `${locale}-${width}-${view}.png`),
            fullPage: true,
          });
        }
        results.push(metric);
      }
    }
    await context.close();
  }
  await writeFile(
    resolve(output, "results.json"),
    JSON.stringify(results, null, 2),
  );
  console.log(JSON.stringify(results, null, 2));
} finally {
  await browser.close();
}
