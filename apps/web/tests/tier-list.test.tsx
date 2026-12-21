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
    availableRoles: ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"],
  },
  summary: {
    totalChampionRoleEntries: 1,
    visibleEntries: 1,
    hiddenZeroWinEntries: 0,
    hiddenBelowWilsonCutEntries: 0,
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
function view(
  locale: "es" | "en" | "pt-BR" = "es",
  initialFilters: Record<string, string> = {},
) {
  return render(
    <NextIntlClientProvider locale={locale} messages={messages[locale]}>
      <TierListPage initialFilters={initialFilters} />
    </NextIntlClientProvider>,
  );
}
test("table is default, shows observed rates, supports tier grid and functional filters", async () => {
  const urls: string[] = [];
  globalThis.fetch = async (input) => {
    urls.push(String(input));
    return new Response(JSON.stringify(fixture), { status: 200 });
  };
  const user = userEvent.setup();
  view();
  await screen.findByText("Annie");
  assert.equal(document.querySelectorAll(".tier-table tbody tr").length, 1);
  assert.ok(screen.getByText("71,43%"));
  assert.ok(screen.getByRole("button", { name: "Partidas" }));
  assert.equal(screen.queryByText("PROVISIONAL"), null);
  assert.equal(screen.queryByText("ELEGIBLE"), null);
  assert.equal(screen.queryByLabelText("Mínimo para elegibilidad"), null);
  assert.ok(screen.getByRole("button", { name: "Win Rate" }));
  const rankHeader = document.querySelector(
    '.tier-table th[aria-sort="ascending"]',
  )!;
  assert.equal(rankHeader.textContent?.trim(), "Posición");
  await user.click(rankHeader.querySelector("button")!);
  assert.equal(rankHeader.getAttribute("aria-sort"), "descending");
  assert.ok(screen.getByAltText("Ícono de Annie"));
  assert.ok(document.querySelector(".tier-table .tier-wilson .sr-only"));
  await user.click(screen.getByRole("button", { name: "Jungla" }));
  await waitFor(() => assert.ok(urls.at(-1)?.includes("role=JUNGLE")));
  await screen.findByText("Annie");
  await user.click(screen.getByRole("button", { name: "Jungla" }));
  assert.ok(screen.getByText("Annie"));
  assert.equal(document.querySelector(".ui-loading"), null);
  await user.click(screen.getByRole("button", { name: "Por tier" }));
  await waitFor(() => assert.ok(window.location.search.includes("view=grid")));
  assert.equal(document.querySelectorAll(".tier-section").length, 6);
  assert.equal(document.querySelectorAll(".tier-row").length, 1);
  await user.selectOptions(screen.getByLabelText("Ordenar por"), "winRate");
  assert.ok(window.location.search.includes("sort=winRate"));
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
test("successful empty database shows a clear empty state", async () => {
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
  assert.equal(document.querySelectorAll(".tier-table tbody tr").length, 0);
});

test("modes without observed lane roles do not show invented role filters", async () => {
  globalThis.fetch = async () =>
    new Response(
      JSON.stringify({
        ...fixture,
        context: { ...fixture.context, queueId: 450, availableRoles: [] },
      }),
    );
  view();
  await screen.findByText("Annie");
  assert.equal(screen.queryByRole("group", { name: "Posición" }), null);
});

test("switching to a roleless queue resets a stale lane role to ALL", async () => {
  const requests: string[] = [];
  globalThis.fetch = async (input) => {
    const url = new URL(String(input), "http://localhost");
    requests.push(url.searchParams.get("role") ?? "ALL");
    return new Response(
      JSON.stringify({
        ...fixture,
        context: { ...fixture.context, queueId: 450, availableRoles: [] },
        champions:
          url.searchParams.get("role") === "TOP" ? [] : fixture.champions,
        summary: {
          ...fixture.summary,
          totalChampionRoleEntries:
            url.searchParams.get("role") === "TOP" ? 0 : 1,
        },
      }),
    );
  };
  view("es", { role: "TOP", queueId: "450" });
  await screen.findByText("Annie");
  assert.deepEqual(requests.slice(0, 2), ["TOP", "ALL"]);
  assert.equal(screen.queryByRole("group", { name: "Posición" }), null);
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
  await userEvent
    .setup()
    .click(screen.getByRole("button", { name: "Por tier" }));
  await screen.findByText("Jungla", { selector: "small" });
  assert.equal(document.querySelectorAll(".tier-row").length, 2);
  assert.ok(document.querySelector(".tier-section:nth-child(3) .tier-row"));
  assert.ok(document.querySelector(".tier-section:last-child .tier-row"));
  assert.ok(screen.getByText("Jungla", { selector: "small" }));
  assert.ok(screen.getByText("Top", { selector: "small" }));
});

for (const [locale, scoreLabel, draftLabel, fallbackLabel] of [
  ["es", "Puntaje de tier", "Draft normal", "Cola 9999"],
  ["en", "Tier score", "Normal Draft", "Queue 9999"],
  ["pt-BR", "Pontuação de tier", "Normal alternada", "Fila 9999"],
] as const) {
  test(`queue names preserve numeric filters and tier score is clear in ${locale}`, async () => {
    const requests: string[] = [];
    globalThis.fetch = async (input) => {
      const url = new URL(String(input), "http://localhost");
      requests.push(url.search);
      return new Response(
        JSON.stringify({
          ...fixture,
          context: {
            ...fixture.context,
            queueId: Number(url.searchParams.get("queueId") ?? 400),
            availableQueues: [400, 420, 440, 450, 480, 710, 9999],
          },
        }),
      );
    };
    const queueCaption =
      locale === "es" ? "Cola" : locale === "en" ? "Queue" : "Fila";
    const user = userEvent.setup();
    view(locale);
    await screen.findByText("Annie");
    const queueSelect = screen.getByLabelText(
      queueCaption,
    ) as HTMLSelectElement;
    assert.equal(queueSelect.options[0].textContent, draftLabel);
    assert.equal(queueSelect.value, "400");
    const expectedNames =
      locale === "es"
        ? [
            "Draft normal",
            "Clasificatoria Solo/Dúo",
            "Clasificatoria Flexible",
            "ARAM",
            "Swiftplay",
            "Cola 710",
            "Cola 9999",
          ]
        : locale === "en"
          ? [
              "Normal Draft",
              "Ranked Solo/Duo",
              "Ranked Flex",
              "ARAM",
              "Swiftplay",
              "Queue 710",
              "Queue 9999",
            ]
          : [
              "Normal alternada",
              "Ranqueada Solo/Duo",
              "Ranqueada Flexível",
              "ARAM",
              "Swiftplay",
              "Fila 710",
              "Fila 9999",
            ];
    assert.deepEqual(
      [...queueSelect.options].map((option) => option.textContent),
      expectedNames,
    );
    assert.equal(
      queueSelect.options[5].textContent,
      fallbackLabel.replace("9999", "710"),
    );
    assert.equal(queueSelect.options[6].textContent, fallbackLabel);
    assert.ok(
      document
        .querySelector(".tier-context")
        ?.textContent?.includes(draftLabel),
    );
    assert.equal(document.querySelector(".tier-wilson")?.tagName, "TD");
    assert.ok(screen.getByText(scoreLabel));
    assert.ok(
      document.querySelector(".tier-wilson .sr-only")?.textContent?.length,
    );
    assert.equal(screen.queryByText("Wilson 95%"), null);
    await user.selectOptions(queueSelect, "420");
    await waitFor(() => assert.ok(requests.at(-1)?.includes("queueId=420")));
    await screen.findByText("Annie");
    const label =
      locale === "es"
        ? "Clasificatoria Solo/Dúo"
        : locale === "en"
          ? "Ranked Solo/Duo"
          : "Ranqueada Solo/Duo";
    assert.ok(
      document.querySelector(".tier-context")?.textContent?.includes(label),
    );
    await user.selectOptions(screen.getByLabelText(queueCaption), "9999");
    await screen.findByText("Annie");
    assert.ok(
      document
        .querySelector(".tier-context")
        ?.textContent?.includes(fallbackLabel),
    );
  });
}
