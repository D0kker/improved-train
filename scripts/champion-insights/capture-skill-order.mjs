import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";

const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.SKILL_PREVIEW || "http://192.168.100.50:18145";
const output = process.argv[2];
if (!output) throw Error("Provide an output directory");
await mkdir(output, { recursive: true });
const dimensions = [
  [1920, 1080],
  [1672, 941],
  [1440, 900],
  [1366, 768],
  [1024, 768],
  [768, 1024],
  [390, 844],
  [360, 800],
];
const browser = await chromium.launch({ args: ["--disable-dev-shm-usage"] });
const results = [];
try {
  const source = await browser.newContext();
  const reports = new Map();
  for (const [champion, role] of [
    [99, "UTILITY"],
    [99, "MIDDLE"],
    [45, "MIDDLE"],
    [804, "BOTTOM"],
  ]) {
    const response = await source.request.get(
      `${base}/api/v1/champions/${champion}/insights?role=${role}&patch=16.24&queueId=420&region=la1`,
    );
    assert.equal(response.status(), 200);
    reports.set(`${champion}-${role}`, await response.json());
  }
  await source.close();
  for (const [champion, role] of [
    [99, "UTILITY"],
    [99, "MIDDLE"],
    [45, "MIDDLE"],
    [804, "BOTTOM"],
  ]) {
    for (const locale of champion === 99 && role === "UTILITY"
      ? ["es", "en", "pt-BR"]
      : ["es"]) {
      for (const [width, height] of dimensions) {
        const context = await browser.newContext({
          viewport: { width, height },
          locale,
          isMobile: width <= 390,
          hasTouch: width <= 390,
        });
        await context.addCookies([
          { name: "echo-locale", value: locale, url: base },
        ]);
        const report = reports.get(`${champion}-${role}`);
        await context.route(
          `**/api/v1/champions/${champion}/insights?*`,
          (route) =>
            route.fulfill({
              status: 200,
              contentType: "application/json",
              body: JSON.stringify(report),
            }),
        );
        const page = await context.newPage();
        const errors = [];
        page.on("pageerror", (e) => errors.push(e.message));
        await page.goto(
          `${base}/champions/${champion}?role=${role}&patch=16.24&queueId=420&region=la1`,
        );
        const panel = page.locator(".skill-order-panel");
        await panel.locator(".skill-order-ability img").first().waitFor();
        await page.evaluate(() => document.fonts.ready);
        assert.equal(await page.locator("html").getAttribute("lang"), locale);
        assert.equal(await panel.locator("thead th").count(), 19);
        assert.equal(await panel.locator("tbody tr").count(), 4);
        assert.equal(await panel.locator("tbody td").count(), 72);
        assert.equal(
          await panel.locator(".skill-order-cell-active").count(),
          report.skillOrder.prefixLength,
        );
        assert.equal(await page.locator(".rune-record").count(), 0);
        assert.equal(await page.locator(".equipment-panel").count(), 4);
        assert.equal(
          await page.locator(".insights-abilities button").count(),
          5,
        );
        assert.equal(
          await panel.locator(".skill-order-partial").count(),
          report.skillOrder.isComplete ? 0 : 1,
        );
        const win =
          report.skillOrder.winRate.toLocaleString(locale, {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2,
          }) + "%";
        const pick =
          report.skillOrder.pickRate.toLocaleString(locale, {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2,
          }) + "%";
        assert.equal(
          (
            await panel
              .locator(".skill-order-summary .skill-order-winrate")
              .textContent()
          ).trim(),
          win,
        );
        assert.equal(
          (
            await panel
              .locator(".skill-order-summary > div")
              .nth(2)
              .locator("dd")
              .textContent()
          ).trim(),
          pick,
        );
        const layout = await panel.evaluate((panel) => {
          const scroll = panel.querySelector(".skill-order-scroll");
          const matrix = panel
            .querySelector(".skill-order-matrix")
            .getBoundingClientRect();
          const summary = panel
            .querySelector(".skill-order-summary")
            .getBoundingClientRect();
          const sticky = panel.querySelector("tbody th");
          const before = sticky.getBoundingClientRect().x;
          scroll.scrollLeft = scroll.scrollWidth;
          const after = sticky.getBoundingClientRect().x;
          scroll.scrollLeft = 0;
          return {
            pageOverflow: document.documentElement.scrollWidth > innerWidth + 1,
            localScroll: scroll.scrollWidth > scroll.clientWidth + 1,
            stickyDrift: Math.abs(before - after),
            summaryBelow: summary.top >= matrix.bottom - 1,
            mint: getComputedStyle(panel.querySelector(".skill-order-winrate"))
              .color,
            activeColors: [...panel.querySelectorAll("tbody tr")].map((row) =>
              getComputedStyle(row).getPropertyValue("--skill-color").trim(),
            ),
          };
        });
        assert.equal(layout.pageOverflow, false);
        assert.ok(layout.stickyDrift <= 4);
        assert.equal(layout.summaryBelow, width <= 1100);
        assert.equal(layout.mint, "rgb(97, 226, 180)");
        assert.equal(new Set(layout.activeColors).size, 4);
        if (width <= 600) assert.equal(layout.localScroll, true);
        const cell = panel.locator(".skill-order-cell-active").first();
        await cell.scrollIntoViewIfNeeded();
        if (width <= 390) await cell.tap();
        else await cell.focus();
        const tip = page.getByRole("tooltip");
        await tip
          .getByText(await cell.getAttribute("aria-label"), { exact: true })
          .waitFor();
        const box = await tip.boundingBox();
        assert.ok(
          box &&
            box.x >= 0 &&
            box.y >= 0 &&
            box.x + box.width <= width + 1 &&
            box.y + box.height <= height + 1,
        );
        await page.keyboard.press("Escape");
        await tip.waitFor({ state: "hidden" });
        const icon = panel.locator(".skill-order-ability").first();
        if (width <= 390) await icon.tap();
        else await icon.hover();
        await tip.waitFor();
        assert.ok((await tip.textContent()).length > 5);
        await page.keyboard.press("Escape");
        await tip.waitFor({ state: "hidden" });
        await page.evaluate(() => {
          document.activeElement?.blur();
          document.querySelector(".skill-order-scroll").scrollLeft = 0;
          window.scrollTo(0, 0);
        });
        if (locale === "es" && (width === 1440 || width === 390)) {
          const suffix = `${champion}-${role}-${width}`;
          await page.screenshot({
            path: join(output, `page-${suffix}.png`),
            fullPage: true,
          });
          await panel.screenshot({
            path: join(output, `skill-${suffix}.png`),
            style: ".skip-link:not(:focus) { visibility: hidden; }",
          });
        }
        assert.deepEqual(errors, []);
        results.push({
          champion,
          role,
          locale,
          width,
          height,
          ...layout,
          status: report.skillOrder.status,
          positions: report.skillOrder.prefixLength,
          winRate: win,
          pickRate: pick,
          tooltips: width <= 390 ? "touch" : "keyboard and pointer",
        });
        console.log(champion, role, locale, width, "passed");
        await context.close();
      }
    }
  }
  await writeFile(
    join(output, "results.json"),
    JSON.stringify(results, null, 2) + "\n",
  );
} finally {
  await browser.close();
}
