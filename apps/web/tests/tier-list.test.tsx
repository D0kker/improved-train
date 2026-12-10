import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { NextIntlClientProvider } from "next-intl";
import { messages } from "../src/i18n/messages.ts";
import {
  TierListPage,
  type TierReport,
} from "../app/tier-list/tier-list-page.tsx";
const originalFetch = globalThis.fetch;
afterEach(() => {
  cleanup();
  globalThis.fetch = originalFetch;
});
const fixture: TierReport = {
  context: {
    role: "ALL",
    patch: "16.24",
    queueId: 420,
    region: null,
    generatedAt: "2026-12-10T00:00:00Z",
    availablePatches: ["16.24"],
    availableQueues: [420],
    availableRegions: ["la1"],
  },
  summary: {
    totalChampionRoleEntries: 1,
    visibleEntries: 1,
    hiddenZeroWinEntries: 0,
    distinctMatches: 7,
  },
  champions: [
    {
      championId: 1,
      championName: "Annie",
      role: "TOP",
      games: 7,
      wins: 5,
      losses: 2,
      winRate: 500 / 7,
      wilsonLower95: 35.8934,
      wilsonUpper95: 91.778,
      tier: "D",
    },
  ],
};
function view() {
  return render(
    <NextIntlClientProvider locale="es" messages={messages.es}>
      <TierListPage />
    </NextIntlClientProvider>,
  );
}
test("six tiers, observed rates, portrait, sample and functional filters", async () => {
  const urls: string[] = [];
  globalThis.fetch = async (input) => {
    urls.push(String(input));
    return new Response(JSON.stringify(fixture), { status: 200 });
  };
  const user = userEvent.setup();
  view();
  await screen.findByText("Annie");
  assert.equal(document.querySelectorAll(".tier-section").length, 6);
  assert.ok(screen.getByText("71,43%"));
  assert.ok(screen.getByText("5 victorias · 2 derrotas"));
  assert.equal(screen.queryByText("PROVISIONAL"), null);
  assert.equal(screen.queryByText("ELEGIBLE"), null);
  assert.equal(screen.queryByLabelText("Mínimo para elegibilidad"), null);
  assert.equal(screen.queryByLabelText("Ordenar por"), null);
  assert.ok(document.querySelector(".tier-section:last-child .tier-row"));
  assert.ok(screen.getByAltText("Ícono de Annie"));
  await user.click(screen.getByRole("button", { name: "Jungla" }));
  await waitFor(() => assert.ok(urls.at(-1)?.includes("role=JUNGLE")));
  await screen.findByText("Annie");
  await user.click(screen.getByRole("button", { name: "Jungla" }));
  assert.ok(screen.getByText("Annie"));
  assert.equal(document.querySelector(".ui-loading"), null);
  await user.click(screen.getByLabelText("Mostrar campeones sin victorias"));
  await waitFor(() => assert.ok(urls.at(-1)?.includes("includeZeroWins=true")));
  await screen.findByText("Annie");
  await user.type(screen.getByLabelText("Buscar campeón"), "Unknown");
  assert.ok(screen.getByText("Sin resultados"));
  const before = urls.length;
  await user.clear(screen.getByLabelText("Buscar campeón"));
  assert.ok(screen.getByText("Annie"));
  assert.equal(urls.length, before);
  await user.click(screen.getByText("¿Qué es Wilson?"));
  assert.ok(document.querySelector("details[open]"));
});
test("database errors expose retry and never fabricated statistics", async () => {
  globalThis.fetch = async () => new Response("", { status: 503 });
  view();
  await screen.findByRole("alert");
  assert.ok(screen.getByRole("button", { name: "Reintentar" }));
  assert.equal(document.querySelectorAll(".tier-row").length, 0);
});
test("successful empty database retains six sections", async () => {
  globalThis.fetch = async () =>
    new Response(
      JSON.stringify({
        ...fixture,
        champions: [],
        summary: { ...fixture.summary, totalChampionRoleEntries: 0 },
      }),
    );
  view();
  await screen.findByText("Sin observaciones");
  assert.equal(document.querySelectorAll(".tier-section").length, 6);
});

test("ALL displays separate champion roles and trusts backend tier", async () => {
  globalThis.fetch = async () =>
    new Response(
      JSON.stringify({
        ...fixture,
        champions: [
          fixture.champions[0],
          {
            ...fixture.champions[0],
            role: "JUNGLE",
            tier: "A",
            games: 4,
            wins: 4,
            losses: 0,
            winRate: 100,
            wilsonLower95: 51.01,
          },
        ],
      }),
    );
  view();
  await screen.findAllByText("Annie");
  assert.equal(document.querySelectorAll(".tier-row").length, 2);
  assert.ok(document.querySelector(".tier-section:nth-child(3) .tier-row"));
  assert.ok(document.querySelector(".tier-section:last-child .tier-row"));
  assert.ok(screen.getByText("Jungla", { selector: "small" }));
  assert.ok(screen.getByText("Top", { selector: "small" }));
});
