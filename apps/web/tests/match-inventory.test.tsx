import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { act, cleanup, screen, within } from "@testing-library/react";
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

test("preserves six main slots and trinket order", async () => {
  const items = {
    "1001": {
      name: "Botas",
      sprite: "item0.png",
      x: 48,
      y: 0,
      isBoots: true as const,
    },
    "3340": { name: "Talismán", sprite: "item4.png", x: 0, y: 48 },
  };
  renderWithIntl(
    <MatchInventory
      ids={[1001, 0, 0, 0, 0, 0, 3340]}
      roleBoundItemId={1001}
      teamPosition="BOTTOM"
      catalog={items}
    />,
  );
  const slots = within(
    screen.getByRole("list", { name: "Inventario final" }),
  ).getAllByRole("listitem");
  assert.equal(slots.length, 8);
  const first = within(slots[0]).getByRole("button", { name: "Botas" });
  assert.ok(
    first
      .querySelector(".inventory-icon")
      ?.getAttribute("style")
      ?.includes("item0.png"),
  );
  assert.equal(
    within(slots[2])
      .getByRole("button", { name: "Espacio de objeto vacío" })
      .querySelectorAll(".inventory-placeholder").length,
    1,
  );
  assert.deepEqual(
    slots
      .slice(1, 7)
      .map((slot) => slot.querySelector("button")?.getAttribute("aria-label")),
    [
      "Botas",
      "Espacio de objeto vacío",
      "Espacio de objeto vacío",
      "Espacio de objeto vacío",
      "Espacio de objeto vacío",
      "Espacio de objeto vacío",
    ],
  );
  assert.ok(within(slots[7]).getByRole("button", { name: "Talismán" }));
});

const tooltipItems = {
  "1001": {
    name: "Botas",
    sprite: "item0.png",
    x: 48,
    y: 0,
    isBoots: true as const,
  },
  "3340": { name: "Talismán", sprite: "item4.png", x: 0, y: 48 },
};
function renderTooltipInventory() {
  renderWithIntl(
    <MatchInventory
      ids={[0, 0, 0, 0, 0, 0, 3340]}
      roleBoundItemId={1001}
      teamPosition="BOTTOM"
      catalog={tooltipItems}
    />,
  );
  return within(
    screen.getByRole("list", { name: "Inventario final" }),
  ).getAllByRole("button");
}

test("tooltip closes on Tab away", async () => {
  const user = userEvent.setup();
  const [boots] = renderTooltipInventory();
  await user.tab();
  const tooltip = screen.getByRole("tooltip");
  assert.equal(boots.getAttribute("aria-describedby"), tooltip.id);
  await user.tab();
  assert.notEqual(document.activeElement, boots);
  assert.ok(document.getElementById(tooltip.id) === null);
  assert.equal(boots.getAttribute("aria-describedby"), null);
  const next = screen.getByRole("tooltip");
  assert.equal(next.textContent, "Espacio de objeto vacío");
  assert.equal(
    document.activeElement?.getAttribute("aria-describedby"),
    next.id,
  );
  assert.equal(screen.getAllByRole("tooltip").length, 1);
});

test("tooltip opens after Shift+Tab returns", async () => {
  const user = userEvent.setup();
  const buttons = renderTooltipInventory();
  await user.tab();
  await user.tab();
  await user.tab({ shift: true });
  assert.ok(document.activeElement === buttons[0]);
  assert.equal(screen.getByRole("tooltip").textContent, "Botas");
});

test("Escape closes the focused tooltip", async () => {
  const user = userEvent.setup();
  const [button] = renderTooltipInventory();
  await user.tab();
  screen.getByRole("tooltip");
  await user.keyboard("{Escape}");
  assert.equal(document.activeElement, button);
  assert.equal(screen.queryByRole("tooltip"), null);
});

test("scroll closes a visible tooltip", async () => {
  const user = userEvent.setup();
  const [button] = renderTooltipInventory();
  await user.hover(button);
  screen.getByRole("tooltip");
  act(() => window.dispatchEvent(new Event("scroll")));
  assert.equal(screen.queryByRole("tooltip"), null);
});

test("changing rows closes the previous tooltip and shows only the new one", async () => {
  const user = userEvent.setup();
  const buttons = renderTooltipInventory();
  await user.hover(buttons[0]);
  screen.getByRole("tooltip");
  await user.hover(buttons[1]);
  assert.equal(
    screen.getByRole("tooltip").textContent,
    "Espacio de objeto vacío",
  );
  assert.equal(screen.getAllByRole("tooltip").length, 1);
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

test("places verified role quest boots first, preserves six slots, and leaves trinket last", () => {
  const items = {
    "1001": {
      name: "Botas",
      sprite: "item0.png",
      x: 48,
      y: 0,
      isBoots: true as const,
    },
    "3340": { name: "Talismán", sprite: "item4.png", x: 0, y: 48 },
  };
  renderWithIntl(
    <MatchInventory
      ids={[3031, 3085, 1083, 1086, 3035, 6670, 3340]}
      roleBoundItemId={1001}
      teamPosition="BOTTOM"
      catalog={items}
    />,
  );
  const inventory = screen.getByRole("list", { name: "Inventario final" });
  assert.equal(within(inventory).getAllByRole("listitem").length, 8);
  const slots = within(inventory).getAllByRole("listitem");
  assert.equal(
    within(slots[0]).getByRole("button").getAttribute("aria-label"),
    "Botas",
  );
  assert.deepEqual(
    slots
      .slice(1, 7)
      .map((slot) => slot.querySelector("button")?.getAttribute("aria-label")),
    Array(6).fill("Objeto desconocido"),
  );
  assert.equal(
    within(slots[7]).getByRole("button").getAttribute("aria-label"),
    "Talismán",
  );
  assert.ok(inventory.querySelector(".inventory-role-bound .inventory-icon"));
});

const orderedIds = [101, 102, 103, 104, 105, 106, 3340];
const orderedNames = [
  "Uno",
  "Dos",
  "Tres",
  "Cuatro",
  "Cinco",
  "Seis",
  "Talismán",
];
const orderedCatalog = Object.fromEntries(
  [...orderedIds, 777, 3006].map((id, index) => [
    id,
    {
      name: [...orderedNames, "Elixir de hierro", "Grebas de berserker"][index],
      ...(id === 3006 ? { isBoots: true as const } : {}),
      sprite: "item0.png",
      x: 0,
      y: 0,
    },
  ]),
);

function orderedButtons() {
  return within(
    screen.getByRole("list", { name: "Inventario final" }),
  ).getAllByRole("button");
}

for (const id of [undefined, null, 0, -1, 1.5, NaN, Infinity, 100000, "777"]) {
  test(`no extra slot for invalid role-bound ID ${String(id)} with loaded catalog`, () => {
    renderWithIntl(
      <MatchInventory
        ids={orderedIds}
        roleBoundItemId={id as number | null | undefined}
        teamPosition="BOTTOM"
        catalog={orderedCatalog}
      />,
    );
    assert.deepEqual(
      orderedButtons().map((button) => button.getAttribute("aria-label")),
      orderedNames,
    );
    assert.equal(document.querySelector(".inventory-role-bound"), null);
    assert.ok(orderedButtons().at(-1)?.closest(".inventory-trinket"));
  });
}

test("extra item uses its catalog name in the tooltip and preserves the main slot order", async () => {
  const user = userEvent.setup();
  renderWithIntl(
    <MatchInventory
      ids={orderedIds}
      roleBoundItemId={3006}
      teamPosition="BOTTOM"
      catalog={orderedCatalog}
    />,
  );
  const buttons = orderedButtons();
  assert.deepEqual(
    buttons.map((button) => button.getAttribute("aria-label")),
    ["Grebas de berserker", ...orderedNames],
  );
  assert.ok(buttons[0].closest(".inventory-role-bound"));
  assert.ok(buttons.at(-1)?.closest(".inventory-trinket"));
  await user.tab();
  const tooltip = screen.getByRole("tooltip");
  assert.equal(tooltip.textContent, "Grebas de berserker");
  assert.equal(buttons[0].getAttribute("aria-describedby"), tooltip.id);
});

test("only BOTTOM can display verified role-bound boots", () => {
  for (const teamPosition of [
    "TOP",
    "JUNGLE",
    "MIDDLE",
    "BOTTOM",
    "UTILITY",
    undefined,
    null,
    "",
    "NONE",
  ]) {
    const view = renderWithIntl(
      <MatchInventory
        ids={orderedIds}
        roleBoundItemId={3006}
        teamPosition={teamPosition}
        catalog={orderedCatalog}
      />,
    );
    assert.deepEqual(
      orderedButtons().map((button) => button.getAttribute("aria-label")),
      teamPosition === "BOTTOM"
        ? ["Grebas de berserker", ...orderedNames]
        : orderedNames,
    );
    view.unmount();
  }
});

test("BOTTOM keeps seven positions until its extra object is confirmed as boots", () => {
  const view = renderWithIntl(
    <MatchInventory
      ids={orderedIds}
      roleBoundItemId={3006}
      teamPosition="BOTTOM"
      catalog={null}
    />,
  );
  assert.equal(orderedButtons().length, 7);
  for (const id of [999, 777, 3006]) {
    const loadedCatalog =
      id === 3006
        ? {
            ...orderedCatalog,
            3006: { ...orderedCatalog[3006], isBoots: undefined },
          }
        : orderedCatalog;
    view.rerender(
      <MatchInventory
        ids={orderedIds}
        roleBoundItemId={id}
        teamPosition="BOTTOM"
        catalog={loadedCatalog}
      />,
    );
    assert.deepEqual(
      orderedButtons().map((button) => button.getAttribute("aria-label")),
      orderedNames,
    );
  }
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
              tags: ["Boots"],
              image: { sprite: "item0.png", x: 48, y: 0, w: 48, h: 48 },
            },
            "777": {
              name: "Elixir",
              tags: ["Consumable"],
              image: { sprite: "item0.png", x: 0, y: 0, w: 48, h: 48 },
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
    "1001": { name: "Botas", sprite: "item0.png", x: 48, y: 0, isBoots: true },
    "777": { name: "Elixir", sprite: "item0.png", x: 0, y: 0 },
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

test("versioned item catalog and sprites use the exact validated patch asset version", async () => {
  const requests: string[] = [];
  globalThis.fetch = async (input) => {
    requests.push(String(input));
    if (String(input).endsWith("item.json"))
      return new Response(JSON.stringify({ data: {} }));
    return new Response(new Uint8Array([137, 80, 78, 71]), {
      headers: { "content-type": "image/png" },
    });
  };
  assert.equal(
    (
      await catalog(
        new Request(
          "http://localhost/api/assets/item-catalog?locale=es&version=16.24.1",
        ),
      )
    ).status,
    200,
  );
  assert.equal(
    (
      await sprite(
        new Request(
          "http://localhost/api/assets/item-sprites/item0.png?version=16.24.1",
        ),
        { params: Promise.resolve({ sprite: "item0.png" }) },
      )
    ).status,
    200,
  );
  assert.ok(requests.every((x) => x.includes("/16.24.1/")));
  const before = requests.length;
  assert.equal(
    (
      await catalog(
        new Request(
          "http://localhost/api/assets/item-catalog?version=https://bad.example",
        ),
      )
    ).status,
    400,
  );
  assert.equal(
    (
      await sprite(
        new Request(
          "http://localhost/api/assets/item-sprites/item0.png?version=../bad",
        ),
        { params: Promise.resolve({ sprite: "item0.png" }) },
      )
    ).status,
    400,
  );
  assert.equal(requests.length, before);
});
