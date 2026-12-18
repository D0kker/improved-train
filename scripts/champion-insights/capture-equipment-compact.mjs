import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";

const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.ITEMS_PREVIEW || "http://192.168.100.50:18143";
const source = process.env.ITEMS_SOURCE || "http://192.168.100.50:8080";
const baseline = process.env.ITEMS_BASELINE === "1";
const output = process.argv[2];
if (!output) throw Error("Provide an output directory");
const route = "/champions/99?role=UTILITY&patch=16.24&queueId=420";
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
await mkdir(output, { recursive: true });
const browser = await chromium.launch({ args: ["--disable-dev-shm-usage"] });
const results = [];
try {
  // Reuse one real aggregate in memory to keep comparisons stable and avoid
  // repeating statistics requests across viewports/locales. Nothing is persisted.
  const api = await browser.newContext();
  const response = await api.request.get(
    source +
      "/api/v1/champions/99/insights?role=UTILITY&patch=16.24&queueId=420&region=la1",
  );
  assert.equal(response.status(), 200);
  const report = await response.text();
  await api.close();
  for (const locale of baseline ? ["es"] : ["es", "en", "pt-BR"]) {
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
      await context.route("**/api/v1/champions/99/insights?*", (request) =>
        request.fulfill({
          status: 200,
          contentType: "application/json",
          body: report,
        }),
      );
      const page = await context.newPage();
      const errors = [];
      page.on("pageerror", (error) => errors.push(error.message));
      await page.goto(base + route);
      await page.locator(".equipment-final-list [role=img]").first().waitFor();
      await page.locator(".rune-keystone img").first().waitFor();
      await page.evaluate(() => document.fonts.ready);
      assert.equal(await page.locator("html").getAttribute("lang"), locale);
      const layout = await page.evaluate(() => {
        const equipment = document.querySelector(".champion-equipment");
        const rect = (element) => element.getBoundingClientRect();
        const columns = (selector) =>
          getComputedStyle(
            equipment.querySelector(selector),
          ).gridTemplateColumns.split(" ").length;
        const panels = [...equipment.querySelectorAll(".equipment-panel")];
        const accessories = [
          ...equipment.querySelectorAll(
            ".equipment-accessories > .equipment-panel",
          ),
        ].map(rect);
        const headerGaps = panels.map((panel) => {
          const header = panel.querySelector(".ui-section-header");
          const content = header.nextElementSibling;
          return rect(content).top - rect(header).bottom;
        });
        const groups = [
          ...equipment.querySelectorAll(".equipment-final-group"),
        ];
        const groupGaps = groups.map(
          (group) =>
            rect(group.querySelector("ol")).top -
            rect(group.querySelector("h3")).bottom,
        );
        const metrics = [...equipment.querySelectorAll(".equipment-metrics")];
        const identityMetricsOverlap = [
          ...equipment.querySelectorAll("ol > li"),
        ].some((li) => {
          const identity = rect(
            li.querySelector(".equipment-starting-items, .equipment-identity"),
          );
          return (
            identity.bottom >
            rect(li.querySelector(".equipment-metrics")).top + 1
          );
        });
        return {
          overflow: document.documentElement.scrollWidth > innerWidth + 1,
          cardOverflow: panels.some(
            (panel) => panel.scrollWidth > panel.clientWidth + 1,
          ),
          identityMetricsOverlap,
          descriptions: equipment.querySelectorAll(
            ".ui-section-header p, .equipment-core-note, .equipment-stage",
          ).length,
          coverage: equipment.querySelectorAll(
            ".equipment-panel .insights-coverage",
          ).length,
          headerGaps,
          groupGaps,
          accessoriesAligned:
            Math.abs(accessories[0].top - accessories[1].top) < 1,
          accessoriesEqualHeight:
            Math.abs(accessories[0].height - accessories[1].height) < 1,
          columns: {
            starting: columns(".equipment-starting-list"),
            accessories: columns(".equipment-accessories"),
            core: columns(".equipment-core-list"),
            situational: columns(".equipment-situational-list"),
          },
          groups: groups.map((group) => group.querySelectorAll("li").length),
          rows: panels.map((panel) => panel.querySelectorAll("ol > li").length),
          mint: getComputedStyle(equipment.querySelector(".tier-winrate"))
            .color,
          iconSizes: [...equipment.querySelectorAll(".insights-item-icon")].map(
            (icon) => [rect(icon).width, rect(icon).height],
          ),
          equipmentHeight: rect(equipment).height,
          metrics: metrics.map((metric) => metric.textContent),
          runeHeaders: [...document.querySelectorAll(".rune-heading")].map(
            (header) => header.textContent,
          ),
          runeMetrics: document.querySelectorAll(".rune-heading .rune-metrics")
            .length,
          abilities: document.querySelectorAll(".insights-abilities button")
            .length,
          matchups: document.querySelectorAll(".insights-matchups > li").length,
        };
      });
      assert.equal(layout.overflow, false);
      assert.equal(layout.cardOverflow, false);
      assert.equal(layout.identityMetricsOverlap, false);
      assert.deepEqual(layout.rows, [2, 2, 3, 8]);
      assert.deepEqual(layout.groups, [3, 5]);
      assert.equal(layout.columns.starting, width > 600 ? 2 : 1);
      assert.equal(layout.columns.core, width > 600 ? 3 : 1);
      assert.equal(
        layout.columns.situational,
        width > 1100 ? 5 : width > 600 ? 3 : 1,
      );
      assert.equal(layout.columns.accessories, width > 1100 ? 2 : 1);
      assert.equal(layout.mint, "rgb(97, 226, 180)");
      assert.ok(layout.iconSizes.every(([w, h]) => w === 48 && h === 48));
      assert.equal(layout.runeMetrics, 3);
      assert.equal(layout.abilities, 5);
      assert.equal(layout.matchups, 5);
      if (!baseline) {
        assert.equal(layout.descriptions, 0);
        assert.equal(layout.coverage, 0);
        assert.ok(
          [...layout.headerGaps, ...layout.groupGaps].every(
            (gap) => gap >= 12 && gap <= 16,
          ),
        );
        if (width > 1100) {
          assert.equal(layout.accessoriesAligned, true);
          assert.equal(layout.accessoriesEqualHeight, true);
        }
      }
      assert.deepEqual(errors, []);
      if (locale === "es") {
        await page.screenshot({
          path: join(output, `page-${width}.png`),
          fullPage: true,
        });
        // Chromium can paint the offscreen fixed skip link inside tall crops.
        // Hide only its unfocused (normally offscreen) state during capture.
        await page.locator(".champion-equipment").screenshot({
          path: join(output, `equipment-${width}.png`),
          style: ".skip-link:not(:focus) { visibility: hidden; }",
        });
      }
      results.push({ locale, width, height, ...layout });
      console.log(locale, width, "passed");
      await context.close();
    }
  }
  await writeFile(
    join(output, "results.json"),
    JSON.stringify(results, null, 2) + "\n",
  );
} finally {
  await browser.close();
}
