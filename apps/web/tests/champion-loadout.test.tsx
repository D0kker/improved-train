import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { NextIntlClientProvider } from "next-intl";
import { messages } from "../src/i18n/messages";
import {
  descriptionText,
  loadoutImageUrl,
  versionForPatch,
} from "../src/loadout-assets";
import {
  resolveRuneConfiguration,
  type Ability,
  type LoadoutIcon,
  type RuneCatalog,
} from "../src/champion-loadout";
import {
  ChampionAbilities,
  ChampionRunes,
  LoadoutTooltips,
} from "../src/champion-loadout-view";
import { GET as catalogRoute } from "../app/api/assets/champion-loadout/route";
import { GET as iconRoute } from "../app/api/assets/loadout-icon/route";

const originalFetch = globalThis.fetch;
afterEach(() => {
  cleanup();
  globalThis.fetch = originalFetch;
});

const icon = (name: string): LoadoutIcon => ({
  name,
  description: `Description for ${name}`,
  image: "/example.png",
});
const selection = {
  primaryStyle: 8000,
  secondaryStyle: 8100,
  keystone: 8010,
  selections: [8020, 8120, 8010, 8001, 8170, 9999, 8020],
  statShards: [5008, 5007, 5008],
};
const catalog: RuneCatalog = {
  trees: [
    {
      ...icon("Precision"),
      id: 8000,
      slots: [
        [{ ...icon("Conqueror"), id: 8010 }],
        [{ ...icon("First slot"), id: 8001 }],
        [{ ...icon("Second slot"), id: 8020 }],
      ],
    },
    {
      ...icon("Domination"),
      id: 8100,
      slots: [
        [{ ...icon("Foreign keystone"), id: 8170 }],
        [{ ...icon("Secondary slot"), id: 8120 }],
      ],
    },
  ],
  shards: { 5008: icon("Adaptive Force"), 5007: icon("Ability Haste") },
};

test("maps numeric champion keys to the catalog asset ID and preserves P/Q/W/E/R for ES, EN and PT-BR", async () => {
  const requests: string[] = [];
  globalThis.fetch = async (input, init) => {
    const url = String(input);
    requests.push(url);
    assert.equal(init?.redirect, "error");
    if (url.endsWith("/versions.json"))
      return Response.json(["16.24.1", "16.23.1", "15.21.1"]);
    if (url.endsWith("/champion.json"))
      return Response.json({
        data: { AnotherKey: { key: "62", id: "MonkeyKing", name: "Wukong" } },
      });
    if (url.endsWith("/champion/MonkeyKing.json")) {
      const language = url.split("/").at(-3);
      return Response.json({
        data: {
          MonkeyKing: {
            passive: {
              name: `${language} Passive`,
              description: "<b>Passive effect</b>",
              image: { group: "passive", full: "DifferentPassive.png" },
            },
            spells: ["Q", "W", "E", "R"].map((key) => ({
              name: `${language} ${key}`,
              description: `${key} <i>effect</i>`,
              tooltip: "{{totaldamage}}",
              maxrank: 3,
              cooldown: key === "Q" ? [8, 7, 6] : [0, 0, 0],
              image: { group: "spell", full: `Verified${key}.png` },
            })),
          },
        },
      });
    }
    return new Response(null, { status: 404 });
  };
  for (const [locale, language, patch] of [
    ["es", "es_MX", "16.24"],
    ["en", "en_US", "16.23"],
    ["pt-BR", "pt_BR", "15.21"],
  ]) {
    const res = await catalogRoute(
      new Request(
        `http://localhost/?championId=62&locale=${locale}&patch=${patch}`,
      ),
    );
    assert.equal(res.status, 200);
    const assets: Ability[] = await res.json();
    assert.deepEqual(
      assets.map((item) => item.name),
      ["Passive", "Q", "W", "E", "R"].map((key) => `${language} ${key}`),
    );
    assert.match(assets[0].image!, /kind=passive&path=DifferentPassive.png/);
    assert.match(
      assets[4].image!,
      new RegExp(`kind=spell&path=VerifiedR.png&version=${patch}\\.1`),
    );
    assert.equal(assets[0].description, "Passive effect");
    assert.equal(assets[1].description, "Q effect");
    assert.deepEqual(assets[1].cooldown, [8, 7, 6]);
    assert.equal(assets[2].cooldown, undefined);
  }
  assert.equal(
    requests.some((url) => /Wukong\.json/.test(url)),
    false,
  );
  assert.equal(
    (await catalogRoute(new Request("http://localhost/?patch=16.25"))).status,
    404,
  );
});

test("rune catalog keeps official slot order and separate versioned shards", async () => {
  globalThis.fetch = async (input) =>
    String(input).endsWith("/versions.json")
      ? Response.json(["16.24.1", "15.21.1"])
      : Response.json([
          {
            id: 8000,
            name: "Precisão",
            icon: "perk-images/Styles/7201_Precision.png",
            slots: [
              {
                runes: [
                  {
                    id: 8010,
                    name: "Conquistador",
                    longDesc: "<strong>Dano</strong><br>Adaptativo",
                    icon: "perk-images/Styles/Precision/Conqueror/Conqueror.png",
                  },
                ],
              },
              {
                runes: [
                  {
                    id: 8001,
                    name: "Slot",
                    icon: "https://elsewhere.invalid/asset.png",
                  },
                ],
              },
            ],
          },
        ]);
  for (const [patch, speed] of [
    ["16.24", "+2.5%"],
    ["15.21", "+2%"],
  ]) {
    const result = await catalogRoute(
      new Request(`http://localhost/?patch=${patch}&locale=pt-BR`),
    );
    const data: RuneCatalog = await result.json();
    assert.equal(data.trees[0].slots[0][0].name, "Conquistador");
    assert.equal(data.trees[0].slots[0][0].description, "Dano\nAdaptativo");
    assert.equal(data.trees[0].slots[1][0].image, null);
    assert.ok(data.shards[5010].description.startsWith(speed));
    assert.match(data.shards[5007].image!, /StatModsCDRScalingIcon/);
  }
});

test("rejects traversal, external URLs and HTML and fails softly for missing files", async () => {
  const rejected = [
    ["spell", "16.24.1", "../A.png"],
    ["passive", "unknown", "A.png"],
    ["rune", "", "perk-images/Styles/%2e%2e/X.png"],
    ["rune", "", "https://example.com/a.png"],
    ["rune", "", "perk-images/Styles/a.svg"],
  ];
  for (const [kind, version, path] of rejected)
    assert.equal(loadoutImageUrl(kind, version, path), null);
  assert.equal(versionForPatch("16.2", ["16.24.1", "16.2.1"]), "16.2.1");
  assert.equal(
    descriptionText("<script>unsafe()</script><b>Safe</b>&nbsp;&amp; useful"),
    "Safe & useful",
  );
  assert.equal(descriptionText("Deals {{ damage }} or @Damage@"), "");
  assert.equal(descriptionText("&lt;img src=x onerror=alert(1)&gt;"), "");
  globalThis.fetch = async () =>
    new Response("<html>", { headers: { "content-type": "text/html" } });
  assert.equal(
    (
      await iconRoute(
        new Request(
          "http://localhost/?kind=passive&version=16.24.1&path=Annie_Passive.png",
        ),
      )
    ).status,
    404,
  );
  assert.equal(
    (
      await catalogRoute(
        new Request("http://localhost/?patch=16.24&championId=.."),
      )
    ).status,
    400,
  );
  assert.equal(
    (await catalogRoute(new Request("http://localhost/?patch=16.24"))).status,
    503,
  );
});

test("groups existing API selections by tree and catalog slot, dedupes keystone and retains shard order", () => {
  const result = resolveRuneConfiguration(selection, catalog);
  assert.deepEqual(
    result.primaryRunes.map((rune) => rune.id),
    [8001, 8020],
  );
  assert.deepEqual(
    result.secondaryRunes.map((rune) => rune.id),
    [8120],
  );
  assert.deepEqual(
    result.shards.map(({ id }) => id),
    [5008, 5007, 5008],
  );
  assert.deepEqual(result.unknown, [8170, 9999]);
  assert.equal(result.keystone?.id, 8010);
  assert.equal(
    resolveRuneConfiguration({ ...selection, primaryStyle: 8100 }, catalog)
      .keystone,
    undefined,
  );
});

test("abilities expose keyboard, Escape and touch-style click tooltips, with image fallbacks", async () => {
  const user = userEvent.setup();
  render(
    <NextIntlClientProvider locale="en" messages={messages.en}>
      <LoadoutTooltips>
        <ChampionAbilities
          abilities={[
            icon("Passive"),
            icon("First"),
            null,
            icon("Third"),
            icon("Ultimate"),
          ]}
        />
        <ChampionRunes configuration={selection} catalog={catalog} />
      </LoadoutTooltips>
    </NextIntlClientProvider>,
  );
  const abilityList = screen.getByRole("list", { name: "Champion abilities" });
  const buttons = within(abilityList).getAllByRole("button");
  assert.deepEqual(
    buttons.map((button) => button.getAttribute("aria-label")),
    [
      "P · Passive",
      "Q · First",
      "W · Ability unavailable",
      "E · Third",
      "R · Ultimate",
    ],
  );
  await user.tab();
  assert.equal(document.activeElement, buttons[0]);
  assert.match(
    await screen.findByRole("tooltip").then((node) => node.textContent ?? ""),
    /Description for Passive/,
  );
  await user.keyboard("{Escape}");
  assert.equal(screen.queryByRole("tooltip"), null);
  fireEvent.click(buttons[1]);
  assert.match(screen.getByRole("tooltip").textContent ?? "", /Q · First/);
  fireEvent.click(buttons[1]);
  assert.equal(screen.queryByRole("tooltip"), null);
  fireEvent.error(buttons[0].querySelector("img")!);
  await waitFor(() => assert.equal(buttons[0].querySelector("img"), null));
  assert.equal(screen.getAllByRole("button", { name: "Conqueror" }).length, 1);
  assert.equal(
    screen.getAllByRole("button", { name: "Adaptive Force" }).length,
    2,
  );
});
