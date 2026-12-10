import { mkdir, writeFile } from "node:fs/promises";
import { resolve } from "node:path";
const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.TIER_LIST_PREVIEW || "http://127.0.0.1:18095";
const output = resolve(
  process.argv[2] || "docs/features/ECHO_TIER_LIST_01/captures",
);
await mkdir(output, { recursive: true });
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
    await page.goto(base + "/tier-list?patch=16.24&queueId=420&region=la1");
    await page.locator(".tier-row").first().waitFor();
    await page.evaluate(async () => {
      await document.fonts.ready;
      await Promise.all(
        [...document.images].map((image) =>
          image.complete
            ? Promise.resolve()
            : new Promise((resolve) => {
                image.onload = resolve;
                image.onerror = resolve;
              }),
        ),
      );
    });
    const metrics = await page.evaluate(() => {
      const overlaps = [];
      for (const row of document.querySelectorAll(".tier-row")) {
        const children = [...row.children].map((e) => ({
          tag: e.className,
          r: e.getBoundingClientRect(),
        }));
        for (let a = 0; a < children.length; a++)
          for (let b = a + 1; b < children.length; b++) {
            const x = children[a].r,
              y = children[b].r;
            if (
              Math.min(x.right, y.right) - Math.max(x.left, y.left) > 1 &&
              Math.min(x.bottom, y.bottom) - Math.max(x.top, y.top) > 1
            )
              overlaps.push([children[a].tag, children[b].tag]);
          }
      }
      const small = [
        ...document.querySelectorAll(
          "main button,main select,main input,main summary",
        ),
      ]
        .filter((e) => e.type !== "checkbox")
        .filter((e) => {
          const r = e.getBoundingClientRect();
          return r.width < 44 || r.height < 44;
        })
        .map((e) => e.outerHTML.slice(0, 100));
      const winRate = getComputedStyle(document.querySelector(".tier-winrate"));
      const score = getComputedStyle(document.querySelector(".tier-wilson"));
      const gold = document.createElement("span");
      gold.style.color = getComputedStyle(document.documentElement)
        .getPropertyValue("--echo-gold")
        .trim();
      return {
        scoreTypographyMatches:
          score.fontSize === winRate.fontSize &&
          score.fontWeight === winRate.fontWeight,
        scoreIsGold: score.color === gold.style.color,
        scoreColor: score.color,
        scoreFontSize: score.fontSize,
        queueNamesVisible: ![
          ...document.querySelectorAll(".tier-controls option"),
        ].some(
          (option) =>
            /^\d+$/.test(option.textContent) &&
            option.closest("select").value === "420",
        ),
        overflow: document.documentElement.scrollWidth > innerWidth,
        overlaps,
        small,
        sections: document.querySelectorAll(".tier-section").length,
        portraits: [...document.querySelectorAll(".tier-row img")].filter(
          (i) => i.complete && i.naturalWidth > 0,
        ).length,
        titleY: document.querySelector("h1").getBoundingClientRect().y,
      };
    });
    if (
      metrics.overflow ||
      metrics.overlaps.length ||
      metrics.small.length ||
      metrics.sections !== 6 ||
      !metrics.scoreTypographyMatches ||
      !metrics.scoreIsGold ||
      !metrics.queueNamesVisible
    )
      throw new Error(JSON.stringify({ width, ...metrics }));
    await page.screenshot({
      path: resolve(output, `tier-list-${width}.png`),
      fullPage: true,
    });
    if (width === 1672 || width === 390) {
      await page.goto(base + "/");
      await page.evaluate(() => document.fonts.ready);
      await page.screenshot({
        path: resolve(output, `home-${width}.png`),
        fullPage: true,
      });
      if (width === 390)
        await page
          .getByRole("button", { name: "Navegación principal", exact: true })
          .click();
      await page
        .getByRole("link", { name: "Tier List", exact: true })
        .first()
        .click();
      await page.locator(".tier-row").first().waitFor();
      const current = await page
        .locator('a[aria-current="page"][href="/tier-list"]')
        .count();
      if (!current) throw new Error("Missing active navigation");
      const disclosure = page.getByText("¿Qué es Wilson?", { exact: true });
      await disclosure.focus();
      await page.keyboard.press("Enter");
      if (!(await page.locator("details[open]").count()))
        throw new Error("Keyboard disclosure failed");
    }
    results.push({ width, height, ...metrics });
    await page.close();
  }
  await writeFile(
    resolve(output, "results.json"),
    JSON.stringify(results, null, 2),
  );
  console.log(JSON.stringify(results, null, 2));
} finally {
  await browser.close();
}
