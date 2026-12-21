import { ChampionEquipment } from "../src/champion-equipment";
import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { NextIntlClientProvider } from "next-intl";
import { messages } from "../src/i18n/messages.ts";
import {
  ChampionInsightsPage,
  type InsightsReport,
} from "../app/champions/[championId]/insights-page.tsx";
import { TierListPage } from "../app/tier-list/tier-list-page.tsx";
import {
  championInsightsHref,
  tierListReturnHref,
} from "../src/champion-insights-navigation.ts";
const originalFetch = globalThis.fetch;
let filterOptionsPayload = {
  championId: 1,
  contexts: [
    {
      patch: "16.24",
      queueId: 400,
      region: "la1",
      observations: 2,
      hasLaneRoles: true,
      roles: [{ role: "JUNGLE", observations: 2 }],
    },
  ],
};
afterEach(() => {
  cleanup();
  globalThis.fetch = originalFetch;
  filterOptionsPayload = {
    championId: 1,
    contexts: [
      {
        patch: "16.24",
        queueId: 400,
        region: "la1",
        observations: 2,
        hasLaneRoles: true,
        roles: [{ role: "JUNGLE", observations: 2 }],
      },
    ],
  };
});
const results = {
  games: 2,
  wins: 1,
  losses: 1,
  winRate: 50,
  wilsonLower95: 9.4531,
  wilsonUpper95: 90.5468,
};
const report: InsightsReport = {
  pickRate: 25,
  roleRate: 50,
  averageKda: 3.25,
  medianDurationSeconds: 1458,
  summonerSpells: [
    { firstSpellId: 4, secondSpellId: 7, pickRate: 50, winRate: 50 },
  ],
  context: {
    championId: 1,
    role: "JUNGLE",
    patch: "16.24",
    queueId: 400,
    region: "la1",
    generatedAt: "2026-12-10T12:00:00Z",
  },
  summary: {
    ...results,
    championId: 1,
    championName: "Annie",
    role: "JUNGLE",
    tier: "D",
  },
  distinctMatches: 2,
  runes: {
    status: "available",
    coverage: {
      observations: 1,
      totalObservations: 2,
      groups: 1,
      complete: false,
    },
    entries: [
      {
        configuration: {
          primaryStyle: 8000,
          secondaryStyle: 8100,
          keystone: 8005,
          selections: [8005, 9111],
          statShards: [5008, 5001],
        },
        results,
      },
    ],
  },
  items: {
    status: "available",
    coverage: {
      observations: 2,
      totalObservations: 2,
      groups: 1,
      complete: true,
    },
    entries: [{ itemId: 1001, kind: "completed", results }],
  },
  startingWindowSeconds: 120,
  startingBuilds: {
    status: "available",
    observationType: "initial_inventory_at_window_end",
    coverage: {
      totalObservations: 2,
      eligibleObservations: 1,
      uncoveredObservations: 1,
      groups: 1,
      shownEntries: 1,
    },
    entries: [
      {
        key: "1055:1,2003:2",
        items: [
          {
            itemId: 1055,
            name: "Starter",
            dataVersion: "16.24.1",
            quantity: 1,
          },
          { itemId: 2003, name: "Potion", dataVersion: "16.24.1", quantity: 2 },
        ],
        frequencyPercent: 100,
        results,
      },
    ],
  },
  boots: {
    status: "available",
    observationType: "verified_purchase",
    coverage: {
      totalObservations: 2,
      eligibleObservations: 2,
      uncoveredObservations: 0,
      groups: 1,
      shownEntries: 1,
    },
    entries: [
      {
        itemId: 3006,
        name: "Boots",
        dataVersion: "16.24.1",
        stage: "standard",
        frequencyPercent: 100,
        results,
      },
    ],
  },
  trinkets: {
    status: "available",
    observationType: "observed_usage",
    coverage: {
      totalObservations: 2,
      eligibleObservations: 2,
      uncoveredObservations: 0,
      groups: 3,
      shownEntries: 3,
    },
    entries: [3340, 3363, 3364].map((itemId, i) => ({
      itemId,
      name: "Trinket",
      dataVersion: "16.24.1",
      stage: "trinket",
      frequencyPercent: i === 0 ? 100 : 0,
      results:
        i === 0
          ? results
          : {
              games: 0,
              wins: 0,
              losses: 0,
              winRate: 0,
              wilsonLower95: 0,
              wilsonUpper95: 0,
            },
    })),
  },
  finalItems: {
    status: "available",
    observationType: "final_inventory",
    coverage: {
      totalObservations: 2,
      eligibleObservations: 2,
      uncoveredObservations: 0,
      groups: 1,
      shownEntries: 1,
    },
    entries: [
      {
        itemId: 3031,
        name: "Final",
        dataVersion: "16.24.1",
        stage: "completed",
        frequencyPercent: 100,
        results,
      },
    ],
  },
  matchups: {
    status: "available",
    coverage: {
      observations: 1,
      totalObservations: 2,
      groups: 1,
      complete: false,
    },
    entries: [
      {
        championId: 19,
        championName: "Warwick",
        role: "JUNGLE",
        results: {
          ...results,
          games: 1,
          wins: 0,
          losses: 1,
          winRate: 0,
          wilsonLower95: 0,
          wilsonUpper95: 79.345,
        },
        lossRate: 100,
      },
    ],
  },
};
function view(
  locale: "es" | "en" | "pt-BR" = "es",
  filterOverrides: Record<string, string> = {},
) {
  const fetchOther = globalThis.fetch;
  globalThis.fetch = async (input, init) =>
    String(input).includes("/insight-filters")
      ? new Response(JSON.stringify(filterOptionsPayload))
      : fetchOther(input, init);
  return render(
    <NextIntlClientProvider locale={locale} messages={messages[locale]}>
      <ChampionInsightsPage
        championId="1"
        filters={{
          role: "JUNGLE",
          patch: "16.24",
          queueId: "400",
          region: "la1",
          ...filterOverrides,
        }}
        backHref="/tier-list?role=ALL&search=Annie&includeZeroWins=true"
      />
    </NextIntlClientProvider>,
  );
}
test("safe row navigation retains actual role, context and return filters", async () => {
  const href = championInsightsHref(
    1,
    "JUNGLE",
    { patch: "16.24", queueId: 400, region: "la1" },
    {
      role: "ALL",
      search: "Annie",
      view: "grid",
      sort: "games",
      order: "desc",
    },
  );
  const url = new URL(href, "http://localhost");
  assert.equal(url.pathname, "/champions/1");
  assert.equal(url.searchParams.get("role"), "JUNGLE");
  assert.equal(url.searchParams.get("queueId"), "400");
  assert.equal(url.searchParams.get("patch"), "16.24");
  assert.equal(url.searchParams.get("region"), "la1");
  assert.equal(
    tierListReturnHref(url.searchParams.get("back")!),
    "/tier-list?role=ALL&search=Annie&view=grid&sort=games&order=desc",
  );
  assert.equal(tierListReturnHref("https://evil.example/"), "/tier-list");
  assert.equal(
    tierListReturnHref("role=BAD&queueId=<script>&next=https://evil.example"),
    "/tier-list",
  );
  globalThis.fetch = async () =>
    new Response(
      JSON.stringify({
        context: {
          role: "ALL",
          patch: "16.24",
          queueId: 400,
          region: "la1",
          generatedAt: report.context.generatedAt,
          availablePatches: ["16.24"],
          availableQueues: [400],
          availableRegions: ["la1"],
          availableRoles: ["JUNGLE"],
        },
        summary: {
          totalChampionRoleEntries: 1,
          visibleEntries: 1,
          hiddenZeroWinEntries: 0,
          hiddenBelowWilsonCutEntries: 0,
          distinctMatches: 2,
        },
        champions: [{ ...report.summary, wilsonLower95: 30 }],
      }),
    );
  render(
    <NextIntlClientProvider locale="es" messages={messages.es}>
      <TierListPage
        initialFilters={{
          role: "ALL",
          search: "Annie",
          includeZeroWins: "true",
        }}
      />
    </NextIntlClientProvider>,
  );
  const link = await screen.findByRole("link", {
    name: "Ver análisis de Annie en Jungla",
  });
  assert.equal(
    new URL(link.getAttribute("href")!, "http://localhost").searchParams.get(
      "role",
    ),
    "JUNGLE",
  );
  (link as HTMLElement).focus();
  assert.equal(document.activeElement, link);
});
for (const [locale, heading, back] of [
  ["es", "Mejores runas", "Volver a Tier List"],
  ["en", "Best runes", "Back to Tier List"],
  ["pt-BR", "Melhores runas", "Voltar à Tier List"],
] as const) {
  test(`historical sections, item assets and metrics in ${locale}`, async () => {
    const requests: string[] = [];
    globalThis.fetch = async (input) => {
      requests.push(String(input));
      return new Response(
        JSON.stringify(
          String(input).includes("item-catalog")
            ? {
                "3031": {
                  name: "Catalog item",
                  sprite: "item0.png",
                  x: 0,
                  y: 0,
                },
              }
            : report,
        ),
      );
    };
    view(locale);
    await screen.findByText("Annie");
    await screen.findByText("Catalog item");
    assert.ok(screen.getByRole("heading", { name: heading }));
    assert.ok(
      screen.getByRole("heading", { name: messages[locale].insights.matchups }),
    );
    assert.equal(
      screen.getByRole("link", { name: new RegExp(back) }).getAttribute("href"),
      "/tier-list?role=ALL&search=Annie&includeZeroWins=true",
    );
    assert.ok(
      requests.some((url) =>
        url.includes("role=JUNGLE&patch=16.24&queueId=400&region=la1"),
      ),
    );
    assert.equal(document.querySelectorAll(".insights-panel").length, 7);
    const skillPanel = document.querySelector(".skill-order-panel")!;
    const skillRow = skillPanel.closest(".insights-skill-row")!;
    assert.ok(skillRow.classList.contains("insights-skill-row"));
    assert.ok(
      skillRow.previousElementSibling?.classList.contains(
        "insights-runes-layout",
      ),
    );
    assert.ok(
      skillRow.firstElementChild?.firstElementChild?.classList.contains(
        "summoner-spells-panel",
      ),
    );
    assert.ok(skillRow.nextElementSibling?.id === "equipment");
    assert.ok(document.querySelector('.insights-item-icon[role="img"]'));
    assert.equal(screen.queryByText("PROVISIONAL"), null);
  });
}
test("missing runes and opponents leave items and champion summary available", async () => {
  globalThis.fetch = async (input) => {
    const url = String(input);
    const payload = url.includes("/relations?")
      ? {
          availability: "insufficient",
          methodologyVersion: "historical-relations-v1",
          favorableMatchups: [],
          evenMatchups: [],
          unfavorableMatchups: [],
          teamSynergies: [],
          coverage: {
            observations: 0,
            directObservations: 0,
            directCoveragePercent: 0,
            rivalPairs: 0,
            insufficientRivalPairs: 0,
          },
        }
      : url.includes("item-catalog")
        ? {}
        : { ...report, runes: { ...report.runes, entries: [] } };
    return new Response(JSON.stringify(payload));
  };
  view();
  await screen.findByText("Sin configuraciones de runas");
  assert.equal(
    (await screen.findAllByText("Evidencia insuficiente")).length,
    3,
  );
  assert.equal(screen.queryByText("Baneos sugeridos"), null);
  assert.ok(screen.getByText("Annie"));
  await waitFor(() =>
    assert.ok(document.querySelectorAll(".insights-list > li").length),
  );
});
test("database errors and retry do not substitute data or fabricated opponents", async () => {
  let attempt = 0;
  globalThis.fetch = async () => {
    attempt++;
    return new Response("", { status: 503 });
  };
  const user = userEvent.setup();
  view();
  await screen.findAllByRole("alert");
  assert.equal(document.querySelectorAll(".insights-list li").length, 0);
  await user.click(screen.getByRole("button", { name: "Reintentar" }));
  await waitFor(() => assert.equal(attempt, 2));
});

test("context filters use observed options, update the URL, preserve Tier List filters, and omit unsupported roles", async () => {
  filterOptionsPayload.contexts.push({
    patch: "16.24",
    queueId: 450,
    region: "la1",
    observations: 5,
    hasLaneRoles: false,
    roles: [],
  });
  const fetchOther = async (input: RequestInfo | URL) => {
    const url = String(input);
    if (url.includes("/insights?") && url.includes("queueId=450"))
      return new Response(
        JSON.stringify({
          ...report,
          context: { ...report.context, role: "UNKNOWN", queueId: 450 },
          summary: { ...report.summary, role: "UNKNOWN" },
        }),
      );
    return new Response(JSON.stringify(report));
  };
  globalThis.fetch = fetchOther as typeof globalThis.fetch;
  window.history.replaceState(
    null,
    "",
    "/champions/1?role=JUNGLE&patch=16.24&queueId=400&region=la1&back=role%3DALL%26search%3DAnnie%26view%3Dgrid%26sort%3Dgames%26order%3Ddesc%26includeZeroWins%3Dtrue",
  );
  const user = userEvent.setup();
  view("es", {
    back: "role=ALL&search=Annie&view=grid&sort=games&order=desc&includeZeroWins=true",
  });
  await screen.findByRole("combobox", { name: "Cola" });
  await user.selectOptions(
    screen.getByRole("combobox", { name: "Cola" }),
    "450",
  );
  await screen.findByText("Este modo no registra posiciones de línea.");
  assert.equal(screen.queryByRole("combobox", { name: "Rol" }), null);
  assert.equal(
    new URL(window.location.href).searchParams.get("queueId"),
    "450",
  );
  assert.equal(
    new URL(window.location.href).searchParams.get("role"),
    "UNKNOWN",
  );
  const back = new URL(
    screen
      .getByRole("link", { name: /Volver a Tier List/ })
      .getAttribute("href")!,
    "http://localhost",
  );
  assert.equal(back.searchParams.get("role"), "ALL");
  assert.equal(back.searchParams.get("queueId"), "450");
  assert.equal(back.searchParams.get("region"), "la1");
  assert.equal(back.searchParams.get("search"), "Annie");
  assert.equal(back.searchParams.get("includeZeroWins"), null);
  assert.equal(back.searchParams.get("view"), "grid");
  assert.equal(back.searchParams.get("sort"), "games");
  assert.equal(back.searchParams.get("order"), "desc");
  const navigation = screen.getByRole("navigation", {
    name: "Navegación de secciones",
  });
  for (const id of [
    "overview",
    "runes",
    "summoner-spells",
    "skill-order",
    "equipment",
    "relations",
  ])
    assert.ok(document.getElementById(id), `missing section target ${id}`);
  assert.ok(navigation.querySelector('a[href="#equipment"]'));
});

test("patch, region, and role selectors contain only observed champion contexts", async () => {
  filterOptionsPayload.contexts = [
    {
      patch: "16.24",
      queueId: 400,
      region: "la1",
      observations: 4,
      hasLaneRoles: true,
      roles: [
        { role: "JUNGLE", observations: 2 },
        { role: "TOP", observations: 2 },
      ],
    },
    {
      patch: "16.23",
      queueId: 400,
      region: "la1",
      observations: 1,
      hasLaneRoles: true,
      roles: [{ role: "JUNGLE", observations: 1 }],
    },
    {
      patch: "16.23",
      queueId: 400,
      region: "na1",
      observations: 1,
      hasLaneRoles: true,
      roles: [{ role: "JUNGLE", observations: 1 }],
    },
    {
      patch: "16.24",
      queueId: 400,
      region: "na1",
      observations: 1,
      hasLaneRoles: true,
      roles: [{ role: "TOP", observations: 1 }],
    },
  ];
  globalThis.fetch = async (input) => {
    const url = new URL(String(input), "http://localhost");
    if (url.pathname.endsWith("/insights")) {
      const role = url.searchParams.get("role") ?? "JUNGLE";
      return new Response(
        JSON.stringify({
          ...report,
          context: {
            ...report.context,
            role,
            patch: url.searchParams.get("patch"),
            queueId: Number(url.searchParams.get("queueId")),
            region: url.searchParams.get("region"),
          },
          summary: { ...report.summary, role },
        }),
      );
    }
    return new Response(JSON.stringify(report));
  };
  window.history.replaceState(
    null,
    "",
    "/champions/1?role=JUNGLE&patch=16.24&queueId=400&region=la1",
  );
  const user = userEvent.setup();
  view();
  await screen.findByRole("combobox", { name: "Rol" });
  await user.selectOptions(
    screen.getByRole("combobox", { name: "Rol" }),
    "TOP",
  );
  await waitFor(() =>
    assert.equal(new URL(window.location.href).searchParams.get("role"), "TOP"),
  );
  assert.deepEqual(
    [
      ...screen
        .getByRole("combobox", { name: "Rol" })
        .querySelectorAll("option"),
    ].map((option) => (option as HTMLOptionElement).value),
    ["ALL", "TOP", "JUNGLE"],
  );
  await user.selectOptions(
    screen.getByRole("combobox", { name: "Región" }),
    "na1",
  );
  await waitFor(() =>
    assert.equal(
      new URL(window.location.href).searchParams.get("region"),
      "na1",
    ),
  );
  await user.selectOptions(
    screen.getByRole("combobox", { name: "Parche" }),
    "16.23",
  );
  await waitFor(() =>
    assert.equal(
      new URL(window.location.href).searchParams.get("patch"),
      "16.23",
    ),
  );
  assert.equal(
    new URL(window.location.href).searchParams.get("queueId"),
    "400",
  );
  assert.equal(
    new URL(window.location.href).searchParams.get("role"),
    "JUNGLE",
  );
});

test("equipment has four ordered groups, preserves quantities and displays backend frequencies", async () => {
  const finalItems = Array.from({ length: 8 }, (_, i) => ({
    ...report.finalItems.entries[0],
    itemId: 4000 + i,
    frequencyPercent: 12.34,
  }));
  const expanded = {
    ...report,
    startingBuilds: {
      ...report.startingBuilds,
      entries: [
        report.startingBuilds.entries[0],
        {
          ...report.startingBuilds.entries[0],
          key: "other",
          items: [
            {
              itemId: 2003,
              name: "Potion",
              dataVersion: "16.24.1",
              quantity: 1,
            },
          ],
        },
      ],
    },
    boots: {
      ...report.boots,
      entries: [
        report.boots.entries[0],
        { ...report.boots.entries[0], itemId: 3111, stage: "upgrade" },
      ],
    },
    finalItems: { ...report.finalItems, entries: finalItems },
  };
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(String(input).includes("item-catalog") ? {} : expanded),
    );
  view();
  await screen.findByText("Annie");
  const block = document.querySelector(".champion-equipment")!;
  assert.deepEqual(
    [...block.querySelectorAll(".ui-section-header h2")].map(
      (e) => e.textContent,
    ),
    ["Inicio de partida", "Botas", "Trinkets", "Objetos finales más usados"],
  );
  assert.equal(
    block.querySelectorAll(".equipment-starting-list > li").length,
    2,
  );
  assert.equal(
    block.querySelectorAll(
      ".equipment-accessories > .equipment-panel:first-child .equipment-list > li",
    ).length,
    2,
  );
  assert.equal(
    block.querySelectorAll(".equipment-trinket-list > li").length,
    3,
  );
  assert.equal(block.querySelectorAll(".equipment-final-list > li").length, 8);
  assert.deepEqual(
    [...block.querySelectorAll(".equipment-final-group")].map((group) => [
      group.querySelector("h3")?.textContent,
      group.querySelectorAll("li").length,
    ]),
    [
      ["Objetos más utilizados", 3],
      ["Objetos situacionales", 5],
    ],
  );
  const compact = block.querySelectorAll(".equipment-metrics-compact");
  assert.equal(compact.length, 15);
  for (const metrics of compact) {
    assert.equal(
      metrics.querySelectorAll(".equipment-sample, .tier-wilson").length,
      0,
    );
    assert.ok(metrics.querySelector(".tier-winrate"));
  }
  assert.ok(screen.getByText("×2"));
  assert.equal(
    block.querySelectorAll(".equipment-final-list .equipment-frequency")[0]
      .textContent,
    "12,34%% de aparición",
  );
  assert.equal(
    block.querySelectorAll(".equipment-panel .insights-coverage").length,
    0,
  );
  assert.equal(
    screen.queryByText("1 de 2 observaciones elegibles · 1 sin cobertura"),
    null,
  );
  assert.equal(
    screen.queryByRole("heading", { name: "Objetos con mejores resultados" }),
    null,
  );
});

test("initial coverage failure leaves boots, trinkets and final inventory visible", async () => {
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(
        String(input).includes("item-catalog")
          ? {}
          : {
              ...report,
              startingBuilds: {
                ...report.startingBuilds,
                status: "insufficient_timeline",
                entries: [],
                coverage: {
                  ...report.startingBuilds.coverage,
                  eligibleObservations: 0,
                  uncoveredObservations: 2,
                  groups: 0,
                  shownEntries: 0,
                },
              },
            },
      ),
    );
  view();
  await screen.findByText(
    "Timeline insuficiente para reconstruir una combinación inicial verificable dentro de la ventana.",
  );
  assert.equal(
    document.querySelectorAll(".equipment-starting-list > li").length,
    0,
  );
  assert.equal(
    document.querySelectorAll(".equipment-trinket-list > li").length,
    3,
  );
  assert.equal(
    document.querySelectorAll(".equipment-final-list > li").length,
    1,
  );
});

test("zero-observation trinkets remain visible without invented rates", async () => {
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(
        String(input).includes("item-catalog")
          ? {}
          : {
              ...report,
              trinkets: {
                ...report.trinkets,
                status: "empty",
                coverage: {
                  ...report.trinkets.coverage,
                  eligibleObservations: 0,
                  uncoveredObservations: 2,
                },
                entries: report.trinkets.entries.map((x) => ({
                  ...x,
                  frequencyPercent: 0,
                  results: {
                    games: 0,
                    wins: 0,
                    losses: 0,
                    winRate: 0,
                    wilsonLower95: 0,
                    wilsonUpper95: 0,
                  },
                })),
              },
            },
      ),
    );
  view();
  await screen.findByText("Annie");
  const entries = [
    ...document.querySelectorAll(".equipment-trinket-list > li"),
  ];
  assert.equal(entries.length, 3);
  for (const entry of entries) {
    assert.ok(
      entry.querySelector(".equipment-frequency")?.textContent?.startsWith("—"),
    );
    assert.ok(
      entry.querySelector(".tier-winrate")?.textContent?.startsWith("—"),
    );
    assert.equal(entry.querySelector(".tier-wilson, .equipment-sample"), null);
    assert.match(entry.textContent!, /Sin datos/);
  }
});

test("a section error does not hide valid equipment statistics elsewhere", async () => {
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(
        String(input).includes("item-catalog")
          ? {}
          : {
              ...report,
              boots: { ...report.boots, status: "partial_error", entries: [] },
            },
      ),
    );
  view();
  await screen.findByText(
    "No se pudo completar esta sección. Las demás conservan sus datos.",
  );
  assert.equal(
    document.querySelectorAll(".equipment-final-list > li").length,
    1,
  );
  assert.equal(
    document.querySelectorAll(".equipment-starting-list > li").length,
    1,
  );
  assert.equal(
    document.querySelectorAll(".equipment-trinket-list > li").length,
    3,
  );
});

test("invalid catalog version never silently substitutes another patch", async () => {
  const requests: string[] = [];
  globalThis.fetch = async (input) => {
    requests.push(String(input));
    return new Response("{}");
  };
  const invalid = {
    ...report,
    startingBuilds: {
      ...report.startingBuilds,
      entries: report.startingBuilds.entries.map((entry) => ({
        ...entry,
        items: entry.items.map((item) => ({ ...item, dataVersion: "bad" })),
      })),
    },
    boots: {
      ...report.boots,
      entries: report.boots.entries.map((item) => ({
        ...item,
        dataVersion: "bad",
      })),
    },
    trinkets: {
      ...report.trinkets,
      entries: report.trinkets.entries.map((item) => ({
        ...item,
        dataVersion: "bad",
      })),
    },
    finalItems: {
      ...report.finalItems,
      entries: report.finalItems.entries.map((item) => ({
        ...item,
        dataVersion: "bad",
      })),
    },
  };
  render(
    <NextIntlClientProvider locale="es" messages={messages.es}>
      <ChampionEquipment report={invalid} loading={false} />
    </NextIntlClientProvider>,
  );
  await screen.findByText("Objeto #3031");
  assert.equal(requests.length, 0);
  assert.equal(
    document.querySelectorAll('.champion-equipment [role="img"]').length,
    0,
  );
  assert.equal(
    document.querySelectorAll(".equipment-final-list > li").length,
    1,
  );
});

for (const locale of ["es", "en", "pt-BR"] as const) {
  test(`rune metrics belong only to all three headers (${locale})`, async () => {
    globalThis.fetch = async () =>
      new Response(
        JSON.stringify({
          ...report,
          runes: {
            ...report.runes,
            entries: Array.from({ length: 3 }, () => report.runes.entries[0]),
          },
        }),
      );
    view(locale);
    await screen.findByText("Annie");
    const cards = document.querySelectorAll(".rune-configurations > li");
    assert.equal(cards.length, 3);
    for (const card of cards) {
      assert.equal(
        card.querySelectorAll(".rune-heading .tier-winrate").length,
        1,
      );
      assert.equal(
        card.querySelectorAll(".rune-heading .tier-wilson").length,
        1,
      );
      assert.match(
        card.querySelector(".rune-heading .tier-winrate")!.textContent!,
        /50[.,]00%/,
      );
      assert.match(
        card.querySelector(".rune-heading .tier-wilson")!.textContent!,
        /9[.,]45%/,
      );
      assert.equal(
        card.querySelectorAll(".tier-winrate, .tier-wilson").length,
        2,
      );
      assert.equal(card.querySelector(".rune-record"), null);
      assert.equal(card.querySelector(".insights-result"), null);
    }
  });
}

for (const locale of ["es", "en", "pt-BR"] as const) {
  test(`equipment retains labels and statistics without secondary copy (${locale})`, () => {
    render(
      <NextIntlClientProvider locale={locale} messages={messages[locale]}>
        <ChampionEquipment report={report} loading={false} />
      </NextIntlClientProvider>,
    );
    const block = document.querySelector(".champion-equipment")!;
    assert.equal(block.querySelectorAll(".equipment-panel").length, 4);
    assert.equal(
      block.querySelectorAll(
        ".ui-section-header p, .equipment-panel .insights-coverage, .equipment-core-note, .equipment-stage",
      ).length,
      0,
    );
    for (const panel of block.querySelectorAll(".equipment-panel"))
      assert.equal(panel.querySelectorAll("p").length, 0);
    assert.equal(
      block.querySelectorAll(".equipment-metrics .tier-winrate").length,
      6,
    );
    assert.ok(
      block.textContent!.includes(messages[locale].insights.equipmentPurchase),
    );
    assert.ok(
      block.textContent!.includes(messages[locale].insights.equipmentUsage),
    );
    assert.ok(
      block.textContent!.includes(
        messages[locale].insights.equipmentAppearance,
      ),
    );
    assert.ok(block.textContent!.includes(messages[locale].tierList.winRate));
    assert.match(
      block.querySelector(".equipment-quantity")!.textContent!,
      /×2/,
    );
  });
}

test("verified core and purchase order keep the observed sequence and collapse components", async () => {
  const timing = { medianSeconds: 605, p25Seconds: 580, p75Seconds: 630 };
  const item = (itemId: number, name: string) => ({
    itemId,
    name,
    dataVersion: "16.24.1",
    acquisitionTiming: timing,
    purchaseComponents: [],
  });
  const core = [
    {
      ...item(3031, "Item A"),
      purchaseComponents: [item(1036, "Component A")],
    },
    item(3085, "Item B"),
    item(3036, "Item C"),
  ];
  const withBuild = {
    ...report,
    purchaseBuild: {
      coverage: { ...report.finalItems.coverage, eligibleObservations: 12 },
      coreBuild: { items: core, games: 4, pickRate: 100 / 3, winRate: 75 },
      purchaseOrder: [core[0], item(3006, "Boots"), ...core.slice(1)],
    },
  };
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(String(input).includes("item-catalog") ? {} : withBuild),
    );
  view();
  await screen.findByRole("heading", { name: "Orden de compra" });
  assert.ok(screen.getByRole("heading", { name: "Build principal" }));
  assert.equal(
    screen.queryByRole("heading", { name: "Objetos más utilizados" }),
    null,
  );
  const order = screen.getByRole("region", { name: "Orden de compra" });
  assert.deepEqual(
    [...order.querySelectorAll(".acquisition-item > span")].map(
      (node) => node.textContent,
    ),
    ["Item A", "Boots", "Item B", "Item C"],
  );
  assert.equal(
    order.querySelectorAll("small")[0].textContent?.trim(),
    "◷ 10:05",
  );
  assert.equal(
    document.querySelector(".acquisition-components")?.hasAttribute("open"),
    false,
  );
});

test("situational positions preserve independent placeholders and elixirs reuse equipment metrics", async () => {
  const entry = {
    ...report.finalItems.entries[0],
    itemId: 2139,
    name: "Elixir of Sorcery",
    acquisitionTiming: {
      medianSeconds: 1600,
      p25Seconds: 1500,
      p75Seconds: 1700,
    },
  };
  const coverage = { ...report.finalItems.coverage, eligibleObservations: 7 };
  const payload = {
    ...report,
    finalItems: { ...report.finalItems, entries: [] },
    situationalItemsBySlot: [4, 5, 6].map((position) => ({
      position,
      coverage,
      status: position === 4 ? "available" : "insufficient_sample",
      entries: position === 4 ? [{ ...entry, itemId: 3031 }] : [],
    })),
    elixirs: { ...report.finalItems, coverage, entries: [entry] },
  };
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(String(input).includes("item-catalog") ? {} : payload),
    );
  view();
  await screen.findByRole("heading", { name: "Cuarto objeto" });
  assert.equal(screen.getAllByText("Datos insuficientes").length, 2);
  assert.ok(screen.getByRole("heading", { name: "Elixires" }));
  assert.equal(
    document.querySelectorAll(".equipment-elixirs .tier-winrate").length,
    1,
  );
  assert.equal(
    document.querySelectorAll(".equipment-slot-grid .equipment-timed-icon")
      .length,
    1,
  );
});

test("historical relations use a separate request and preserve navigation filters", async () => {
  const relation = {
    championId: 64,
    championName: "Lee Sin",
    role: "JUNGLE",
    evidence: {
      games: 40,
      wins: 24,
      losses: 16,
      winRate: 60,
      baseWinRate: 50,
      referenceWinRate: 49.5,
      differencePoints: 10,
      regularizedDifferencePoints: 8,
      wilsonLower95: 45,
      wilsonUpper95: 73,
      additionalGamesToMinimum: 0,
      support: "favorable",
      allyBaseWinRate: null,
      expectedWinRate: null,
    },
  };
  const fetches: string[] = [];
  globalThis.fetch = async (input) => {
    const url = String(input);
    fetches.push(url);
    return new Response(
      JSON.stringify(
        url.includes("/relations?")
          ? {
              availability: "available",
              methodologyVersion: "historical-relations-v1",
              favorableMatchups: [relation],
              evenMatchups: [],
              unfavorableMatchups: [],
              teamSynergies: [
                { role: "TOP", observations: 12, pairs: 2, entries: [] },
                { role: "MIDDLE", observations: 12, pairs: 2, entries: [] },
                { role: "BOTTOM", observations: 12, pairs: 2, entries: [] },
                { role: "UTILITY", observations: 12, pairs: 2, entries: [] },
              ],
              coverage: {
                observations: 40,
                directObservations: 32,
                directCoveragePercent: 80,
                rivalPairs: 3,
                insufficientRivalPairs: 1,
              },
            }
          : url.includes("/assets/")
            ? {}
            : report,
      ),
    );
  };
  view();
  await screen.findByText("Annie");
  const link = await screen.findByRole("link", { name: "Lee Sin" });
  const url = new URL(link.getAttribute("href")!, "http://localhost");
  assert.equal(url.pathname, "/champions/64");
  assert.equal(url.searchParams.get("role"), "JUNGLE");
  assert.equal(url.searchParams.get("region"), "la1");
  assert.equal(url.searchParams.get("queueId"), "400");
  assert.equal(url.searchParams.get("from"), "1");
  assert.match(url.searchParams.get("back") ?? "", /search=Annie/);
  assert.ok(
    fetches.findIndex((path) => path.includes("/insights?")) <
      fetches.findIndex((path) => path.includes("/relations?")),
  );
  assert.ok(screen.getByRole("heading", { name: "Mejores sinergias" }));
  assert.ok(screen.getByRole("heading", { name: "Top" }));
  assert.ok(screen.getByRole("heading", { name: "Support" }));
  assert.equal(screen.queryByRole("heading", { name: "JUNGLE" }), null);
  assert.equal(screen.queryByText("Baneos sugeridos"), null);
  const detailButton = screen.getByRole("button", {
    name: /Detalles de Lee Sin/,
  });
  await userEvent.setup().click(detailButton);
  assert.match(
    (await screen.findByRole("tooltip")).textContent ?? "",
    /favorable/i,
  );
});

test("historical matchup and support labels are translated in all locales", () => {
  assert.equal(messages.es.insights.matchups, "Enfrentamientos");
  assert.equal(messages.en.insights.matchups, "Matchups");
  assert.equal(messages["pt-BR"].insights.matchups, "Confrontos");
  assert.equal(
    messages.es.insights.relationSupport.favorable,
    "Evidencia favorable",
  );
  assert.equal(
    messages.en.insights.relationSupport.even,
    "Evidence of similar performance",
  );
  assert.equal(
    messages["pt-BR"].insights.relationSupport.insufficient,
    "Amostra insuficiente",
  );
  assert.equal(messages.es.insights.teamSynergies, "Mejores sinergias");
  assert.equal(messages.en.insights.teamSynergies, "Team Synergies");
  assert.equal(messages["pt-BR"].insights.teamSynergies, "Melhores sinergias");
});
