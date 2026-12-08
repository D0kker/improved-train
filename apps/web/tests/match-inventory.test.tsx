import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { cleanup, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { renderWithIntl } from "./render-with-intl.tsx";
import { MatchInventory } from "../src/match-inventory.tsx";
import { GET as catalog } from "../app/api/assets/item-catalog/route.ts";
import { GET as sprite } from "../app/api/assets/item-sprites/[sprite]/route.ts";
const original = globalThis.fetch;
afterEach(() => {
  cleanup();
  globalThis.fetch = original;
});

test("ordered inventory shows item and trinket tooltips and empty slots", async () => {
  const user = userEvent.setup();
  const items = {
    "1001": { name: "Botas", sprite: "item0.png", x: 48, y: 0 },
    "3340": { name: "Talismán", sprite: "item4.png", x: 0, y: 48 },
  };
  renderWithIntl(
    <MatchInventory ids={[1001, 0, 0, 0, 0, 0, 3340]} catalog={items} />,
  );
  const slots = within(
    screen.getByRole("list", { name: "Inventario final" }),
  ).getAllByRole("listitem");
  assert.equal(slots.length, 7);
  const first = within(slots[0]).getByRole("button", { name: "Botas" });
  assert.ok(
    first
      .querySelector(".inventory-icon")
      ?.getAttribute("style")
      ?.includes("item0.png"),
  );
  assert.equal(
    within(slots[1])
      .getByRole("button", { name: "Espacio de objeto vacío" })
      .querySelectorAll(".inventory-placeholder").length,
    1,
  );
  assert.ok(within(slots[6]).getByRole("button", { name: "Talismán" }));
  await user.hover(first);
  await user.hover(screen.getByRole("tooltip"));
  assert.equal(screen.getByRole("tooltip").textContent, "Botas");
  await user.unhover(screen.getByRole("tooltip"));
  await user.tab();
  assert.equal(document.activeElement, first);
  assert.equal(screen.getByRole("tooltip").textContent, "Botas");
  await user.keyboard("{Escape}");
  assert.equal(screen.queryByRole("tooltip"), null);
  await user.click(within(slots[6]).getByRole("button", { name: "Talismán" }));
  assert.equal(screen.getByRole("tooltip").textContent, "Talismán");
});

test("missing inventory never invents empty items and is localized", () => {
  for (const [locale, text] of [
    ["es", "Inventario no disponible"],
    ["en", "Inventory unavailable"],
    ["pt-BR", "Inventário indisponível"],
  ] as const) {
    const view = renderWithIntl(<MatchInventory catalog={null} />, locale);
    assert.ok(screen.getByText(text));
    assert.equal(screen.queryByRole("list"), null);
    view.unmount();
  }
});

test("renders the verified role quest boots slot separately", () => {
  const items = {
    "1001": { name: "Botas", sprite: "item0.png", x: 48, y: 0 },
    "3340": { name: "Talismán", sprite: "item4.png", x: 0, y: 48 },
  };
  renderWithIntl(
    <MatchInventory
      ids={[3031, 3085, 1083, 1086, 3035, 6670, 3340]}
      roleBoundItemId={1001}
      catalog={items}
    />,
  );
  const inventory = screen.getByRole("list", { name: "Inventario final" });
  assert.equal(within(inventory).getAllByRole("listitem").length, 8);
  assert.ok(within(inventory).getByRole("button", { name: "Botas" }));
  assert.ok(
    inventory.querySelector(".inventory-role-bound .inventory-icon"),
  );
});

test("item catalog and sprite routes validate names and serve shared sprites", async () => {
  const urls: string[] = [];
  globalThis.fetch = async (input) => {
    urls.push(String(input));
    return String(input).includes("item.json")
      ? Response.json({
          data: {
            "1001": {
              name: "Botas",
              image: { sprite: "item0.png", x: 48, y: 0, w: 48, h: 48 },
            },
            "2003": {
              name: "Bad",
              image: { sprite: "../bad.png", x: 0, y: 0, w: 48, h: 48 },
            },
          },
        })
      : new Response(new Uint8Array([137, 80, 78, 71]), {
          headers: { "content-type": "image/png" },
        });
  };
  const result = await catalog(
    new Request("http://localhost/api?locale=pt-BR"),
  );
  assert.deepEqual(await result.json(), {
    "1001": { name: "Botas", sprite: "item0.png", x: 48, y: 0 },
  });
  assert.match(urls[0], /data\/pt_BR\/item.json$/);
  const context = (name: string) => ({
    params: Promise.resolve({ sprite: name }),
  });
  assert.equal(
    (await sprite(new Request("http://localhost"), context("../evil"))).status,
    404,
  );
  assert.equal(
    (await sprite(new Request("http://localhost"), context("item0.png")))
      .status,
    200,
  );
  assert.match(urls.at(-1)!, /\/img\/sprite\/item0.png$/);
});
