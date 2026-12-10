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
afterEach(() => {
  cleanup();
  globalThis.fetch = originalFetch;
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
function view(locale: "es" | "en" | "pt-BR" = "es") {
  return render(
    <NextIntlClientProvider locale={locale} messages={messages[locale]}>
      <ChampionInsightsPage
        championId="1"
        filters={{
          role: "JUNGLE",
          patch: "16.24",
          queueId: "400",
          region: "la1",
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
    { role: "ALL", search: "Annie", includeZeroWins: "true" },
  );
  const url = new URL(href, "http://localhost");
  assert.equal(url.pathname, "/champions/1");
  assert.equal(url.searchParams.get("role"), "JUNGLE");
  assert.equal(url.searchParams.get("queueId"), "400");
  assert.equal(url.searchParams.get("patch"), "16.24");
  assert.equal(url.searchParams.get("region"), "la1");
  assert.equal(
    tierListReturnHref(url.searchParams.get("back")!),
    "/tier-list?role=ALL&includeZeroWins=true&search=Annie",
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
        },
        summary: {
          totalChampionRoleEntries: 1,
          visibleEntries: 1,
          hiddenZeroWinEntries: 0,
          distinctMatches: 2,
        },
        champions: [report.summary],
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
                "1001": {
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
    assert.ok(screen.getByText("Warwick"));
    assert.equal(
      screen.getByRole("link", { name: new RegExp(back) }).getAttribute("href"),
      "/tier-list?role=ALL&search=Annie&includeZeroWins=true",
    );
    assert.ok(
      requests.some((url) =>
        url.includes("role=JUNGLE&patch=16.24&queueId=400&region=la1"),
      ),
    );
    assert.equal(document.querySelectorAll(".insights-panel").length, 3);
    assert.ok(document.querySelector('.insights-item-icon[role="img"]'));
    assert.equal(screen.queryByText("PROVISIONAL"), null);
  });
}
test("missing runes and opponents leave items and champion summary available", async () => {
  globalThis.fetch = async (input) =>
    new Response(
      JSON.stringify(
        String(input).includes("item-catalog")
          ? {}
          : {
              ...report,
              runes: { ...report.runes, entries: [] },
              matchups: {
                status: "empty",
                coverage: {
                  observations: 0,
                  totalObservations: 2,
                  groups: 0,
                  complete: false,
                },
                entries: [],
              },
            },
      ),
    );
  view();
  await screen.findByText("Sin configuraciones de runas");
  assert.ok(screen.getByText("Sin rivales de línea verificables"));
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
