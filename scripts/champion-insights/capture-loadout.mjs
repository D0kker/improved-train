import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";

const { chromium } = await import(
  process.env.PLAYWRIGHT_MODULE || "playwright"
);
const base = process.env.LOADOUT_PREVIEW || "http://192.168.100.50:18142";
const output = process.argv[2];
if (!output) throw Error("Provide an output directory");
const route = "/champions/99?role=UTILITY&patch=16.24&queueId=420";
const dimensions = [
  [1920, 1080],
  [360, 800],
  [1672, 941],
  [1440, 900],
  [1366, 768],
  [1024, 768],
  [768, 1024],
  [390, 844],
];
await mkdir(output, { recursive: true });
const browser = await chromium.launch({
  args: ["--disable-dev-shm-usage", "--no-sandbox"],
});
const results = [];
try {
  for (const [width, height] of dimensions) {
    const mobile = width <= 390;
    const page = await browser.newPage({
      viewport: { width, height },
      locale: "es",
      hasTouch: mobile,
      isMobile: mobile,
    });
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto(base + route);
    const abilities = page.locator(".insights-abilities button");
    const main = page.locator("main");
    const runes = main.locator(".rune-configurations");
    await runes.locator(".rune-heading").first().waitFor();
    await abilities.first().waitFor();
    await page.waitForFunction(() => {
      const icons = [
        ...document.querySelectorAll(
          ".insights-abilities img, .rune-configurations img",
        ),
      ];
      return (
        icons.length >= 30 &&
        icons.every((image) => image.complete && image.naturalWidth > 0)
      );
    });
    assert.equal(await abilities.count(), 5);
    const keys = await page
      .locator(".insights-abilities kbd")
      .allTextContents();
    assert.deepEqual(keys, ["P", "Q", "W", "E", "R"]);
    assert.equal(await runes.locator(":scope > li").count(), 3);
    assert.deepEqual(
      await runes
        .locator(".rune-shards")
        .evaluateAll((rows) =>
          rows.map((row) => row.querySelectorAll("img").length),
        ),
      [3, 3, 3],
    );
    assert.equal(
      await runes
        .locator(".rune-primary button[aria-label='Primer Golpe']")
        .count(),
      0,
    );
    const layout = await page.evaluate(() => ({
      bodyOverflow: document.documentElement.scrollWidth > innerWidth + 1,
      abilitiesAligned:
        new Set(
          [...document.querySelectorAll(".insights-abilities li")].map(
            (e) => e.getBoundingClientRect().top,
          ),
        ).size === 1,
      cardColumns: getComputedStyle(
        document.querySelector(".rune-configurations"),
      ).gridTemplateColumns.split(" ").length,
      equipmentPanels: document.querySelectorAll(".equipment-panel").length,
    }));
    assert.equal(layout.bodyOverflow, false);
    assert.equal(layout.abilitiesAligned, true);
    assert.equal(layout.cardColumns, width >= 1150 ? 3 : 1);
    assert.equal(layout.equipmentPanels, 4);
    if (process.env.LOADOUT_BASELINE !== "1") {
      const cards = await runes.locator(":scope > li").evaluateAll((cards) =>
        cards.map((card) => {
          const header = card.querySelector(".rune-heading");
          const rect = card.getBoundingClientRect();
          return {
            height: rect.height,
            top: rect.top,
            metrics: header.querySelectorAll(".tier-winrate, .tier-wilson")
              .length,
            footerPercent: card
              .querySelector(".rune-record")
              .textContent.includes("%"),
            overflow: card.scrollWidth > card.clientWidth + 1,
          };
        }),
      );
      assert.ok(
        cards.every(
          (card) => card.metrics === 2 && !card.footerPercent && !card.overflow,
        ),
      );
      if (width >= 1150)
        assert.equal(new Set(cards.map((card) => card.top)).size, 1);
      layout.cards = cards;
    }

    const first = abilities.first();
    if (mobile) await first.tap();
    else {
      await page.locator(".insights-back").focus();
      await page.keyboard.press("Tab");
      assert.ok(
        await first.evaluate((button) => button === document.activeElement),
      );
      assert.equal(
        await first.evaluate((button) => getComputedStyle(button).outlineStyle),
        "solid",
      );
    }
    const tip = page.getByRole("tooltip");
    await tip.getByText("P · Iluminación", { exact: true }).waitFor();
    assert.match(await tip.textContent(), /./);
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
    const rune = runes.locator(".rune-keystone").first();
    const runeName = await rune.getAttribute("aria-label");
    if (mobile) await rune.tap();
    else await rune.hover();
    await tip.getByText(runeName, { exact: true }).waitFor();
    await page.keyboard.press("Escape");
    await tip.waitFor({ state: "hidden" });
    assert.deepEqual(errors, []);
    if (width === 1440 || mobile) {
      await main.scrollIntoViewIfNeeded();
      await page.evaluate(() => window.scrollTo(0, 0));
      await page
        .locator(".insights-header, .rune-configurations")
        .first()
        .waitFor();
      await runes.screenshot({
        path: join(output, mobile ? `runes-${width}.png` : "runes-desktop.png"),
      });
      await page.screenshot({
        path: join(output, mobile ? "mobile.png" : "desktop.png"),
        fullPage: true,
      });
    }
    results.push({
      width,
      height,
      ...layout,
      keys,
      tooltips: mobile ? "touch" : "keyboard and hover",
    });
    await page.close();
  }

  const fallback = await browser.newPage({
    viewport: { width: 390, height: 844 },
  });
  await fallback.route("**/api/assets/champion-loadout?*", (request) =>
    request.fulfill({ status: 503 }),
  );
  await fallback.goto(base + route);
  await fallback.getByRole("heading", { name: "Lux" }).waitFor();
  assert.equal(await fallback.locator(".insights-abilities button").count(), 5);
  assert.equal(await fallback.locator(".insights-abilities img").count(), 0);
  await fallback.locator(".equipment-panel").first().waitFor();
  assert.equal(await fallback.locator(".insights-matchups").count(), 1);
  assert.equal(await fallback.locator(".insights-kpis > *").count(), 4);
  await writeFile(
    join(output, "results.json"),
    JSON.stringify({ viewports: results, catalogFailure: "passed" }, null, 2) +
      "\n",
  );
} finally {
  await browser.close();
}
