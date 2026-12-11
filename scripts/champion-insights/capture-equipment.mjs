import { mkdir, writeFile } from "node:fs/promises";
import { resolve } from "node:path";
const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.ITEMS_PREVIEW || "http://192.168.100.50:18135";
const output = resolve(
  process.argv[2] || "docs/features/ECHO_CHAMPION_ITEMS_02/captures",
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
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(
      base +
        "/tier-list?role=ALL&patch=16.24&queueId=420&region=la1&includeZeroWins=true&search=Veigar",
    );
    const action = page.locator(
      'a.tier-insights-link[href^="/champions/45?role=MIDDLE"]',
    );
    await action.waitFor();
    const responsePromise = page.waitForResponse((r) =>
      r.url().includes("/champions/45/insights?"),
    );
    await action.focus();
    await page.keyboard.press("Enter");
    const response = await responsePromise;
    if (!response.ok()) throw Error("API " + response.status());
    const data = await response.json();
    await page.locator(".equipment-final-list li").first().waitFor();
    await page.evaluate(() => document.fonts.ready);
    await page.waitForTimeout(700);
    const check = await page.evaluate(() => {
      const rect = (e) => {
        const r = e.getBoundingClientRect();
        return {
          x: r.x,
          y: r.y,
          right: r.right,
          bottom: r.bottom,
          width: r.width,
          height: r.height,
        };
      };
      const panels = [...document.querySelectorAll(".equipment-panel")];
      const boxes = panels.map(rect);
      let overlap = false;
      for (let i = 0; i < boxes.length; i++)
        for (let j = i + 1; j < boxes.length; j++)
          if (
            Math.min(boxes[i].right, boxes[j].right) -
              Math.max(boxes[i].x, boxes[j].x) >
              1 &&
            Math.min(boxes[i].bottom, boxes[j].bottom) -
              Math.max(boxes[i].y, boxes[j].y) >
              1
          )
            overlap = true;
      const small = [...document.querySelectorAll("main a,main button")]
        .filter((e) => {
          const r = rect(e);
          return r.width < 44 || r.height < 44;
        })
        .map((e) => e.textContent);
      const grid = getComputedStyle(
        document.querySelector(".equipment-accessories"),
      );
      return {
        overflow: document.documentElement.scrollWidth > innerWidth,
        overlap,
        small,
        titles: panels.map((e) => e.querySelector("h2,h3").textContent),
        openingColumns: grid.gridTemplateColumns.split(" ").length,
        startingColumns: getComputedStyle(
          document.querySelector(".equipment-starting-list"),
        ).gridTemplateColumns.split(" ").length,
        coreColumns: getComputedStyle(
          document.querySelector(".equipment-core-list"),
        ).gridTemplateColumns.split(" ").length,
        situationalColumns: getComputedStyle(
          document.querySelector(".equipment-situational-list"),
        ).gridTemplateColumns.split(" ").length,
        rows: panels.map((e) => e.querySelectorAll("ol > li").length),
        finalGroups: [
          ...document.querySelectorAll(".equipment-final-group"),
        ].map((group) => group.querySelectorAll("li").length),
        bootColumns: getComputedStyle(
          document.querySelector(".equipment-boots-list"),
        ).gridTemplateColumns.split(" ").length,
        compactExtraMetrics: document.querySelectorAll(
          ".equipment-metrics-compact :is(.equipment-sample, .tier-wilson)",
        ).length,
        icons: document.querySelectorAll(".champion-equipment [role=img]")
          .length,
        quantities: [...document.querySelectorAll(".equipment-quantity")].map(
          (e) => e.textContent.trim(),
        ),
        mint: getComputedStyle(
          document.querySelector(".equipment-metrics .tier-winrate"),
        ).color,
        oldTitle: document
          .querySelector("main")
          .innerText.includes("Objetos con mejores resultados"),
      };
    });
    if (
      check.overflow ||
      check.overlap ||
      check.small.length ||
      check.rows.join() != [2, 2, 3, 8].join() ||
      check.finalGroups.join() !== "3,5" ||
      check.bootColumns !== 2 ||
      check.compactExtraMetrics ||
      check.icons < 15 ||
      check.oldTitle ||
      errors.length ||
      check.mint !== "rgb(97, 226, 180)" ||
      check.startingColumns !== (width > 600 ? 2 : 1) ||
      check.coreColumns !== (width > 600 ? 3 : 1) ||
      check.situationalColumns !== (width > 1100 ? 5 : width > 600 ? 3 : 1) ||
      (width > 1100 ? check.openingColumns !== 2 : check.openingColumns !== 1)
    )
      throw Error(JSON.stringify({ width, ...check, errors }));
    for (const name of ["startingBuilds", "boots", "trinkets", "finalItems"])
      for (const e of data[name].entries) {
        const n = data[name].coverage.eligibleObservations;
        if (
          n > 0 &&
          Math.abs(e.frequencyPercent - (100 * e.results.games) / n) > 1e-9
        )
          throw Error("Denominator mismatch " + name);
      }
    await page.screenshot({
      path: resolve(output, `items-${width}.png`),
      fullPage: true,
    });
    await page.getByRole("link", { name: "← Volver a Tier List" }).click();
    await action.waitFor();
    const back = new URL(page.url());
    if (
      back.searchParams.get("search") !== "Veigar" ||
      back.searchParams.get("role") !== "ALL" ||
      back.searchParams.get("includeZeroWins") !== "true"
    )
      throw Error("Lost back filters");
    results.push({
      width,
      height,
      ...check,
      keyboardNavigation: true,
      backFilters: true,
      apiFrequencies: true,
    });
    await page.close();
    await new Promise((r) => setTimeout(r, 7000));
  }
  await writeFile(
    resolve(output, "results.json"),
    JSON.stringify(results, null, 2),
  );
  console.log(JSON.stringify(results, null, 2));
} finally {
  await browser.close();
}
