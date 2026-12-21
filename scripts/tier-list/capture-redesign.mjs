import { mkdir, writeFile } from "node:fs/promises";
import { resolve } from "node:path";
const playwrightModule = process.env.PLAYWRIGHT_MODULE || "playwright";
const { chromium } = await import(playwrightModule);
const base = process.env.TIER_LIST_BASE || "http://127.0.0.1:8080";
const mode = process.env.TIER_LIST_CAPTURE_MODE || "after";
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
    for (const [width, height] of viewports) {
      const context = await browser.newContext({
        viewport: { width, height },
        locale,
      });
      await context.addCookies([
        { name: "echo-locale", value: locale, url: base },
      ]);
      const page = await context.newPage();
      const views = mode === "before" ? ["current"] : ["table", "grid"];
      for (const view of views) {
        const params = new URLSearchParams({
          patch: "16.24",
          queueId: "420",
          region: "la1",
        });
        if (view === "grid") params.set("view", "grid");
        await page.goto(`${base}/tier-list?${params}`, {
          waitUntil: "networkidle",
        });
        const selector =
          mode === "before" || view === "grid"
            ? ".tier-row"
            : ".tier-table tbody tr";
        await page.locator(selector).first().waitFor({ timeout: 15000 });
        await page.evaluate(async () => {
          await document.fonts.ready;
          await Promise.all(
            [...document.images].map((img) =>
              img.complete
                ? Promise.resolve()
                : new Promise((done) => {
                    img.onload = done;
                    img.onerror = done;
                  }),
            ),
          );
        });
        const metric = await page.evaluate(
          ({ width, locale, view }) => ({
            width,
            locale,
            view,
            viewportWidth: innerWidth,
            pageWidth: document.documentElement.scrollWidth,
            documentOverflow: document.documentElement.scrollWidth > innerWidth,
            tableCount: document.querySelectorAll(".tier-table tbody tr")
              .length,
            gridRows: document.querySelectorAll(".tier-row").length,
            roleControls: document.querySelectorAll(
              ".tier-role-selector button",
            ).length,
            queueLabel: document.querySelector("select").innerText,
            links: [...document.querySelectorAll("a")].filter((a) =>
              a.href.includes("/champions/"),
            ).length,
          }),
          { width, locale, view },
        );
        if (metric.documentOverflow && mode !== "before")
          throw new Error(JSON.stringify(metric));
        if (mode !== "before" && view === "table" && metric.tableCount === 0)
          throw new Error(
            `Missing filtered table rows: ${JSON.stringify(metric)}`,
          );
        if (mode !== "before" && view === "grid" && metric.gridRows === 0)
          throw new Error(
            `Missing filtered grid rows: ${JSON.stringify(metric)}`,
          );
        if (width === 1440 || width === 390) {
          const filename = `${locale}-${width}-${view}.png`;
          await page.screenshot({
            path: resolve(output, filename),
            fullPage: true,
          });
        }
        results.push(metric);
      }
      await context.close();
    }
  }
  await writeFile(
    resolve(output, "results.json"),
    JSON.stringify(results, null, 2),
  );
  console.log(JSON.stringify(results, null, 2));
} finally {
  await browser.close();
}
