import "./dom-environment.ts";
import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { cleanup, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { renderWithIntl } from "./render-with-intl.tsx";
import { CompetitiveRelationships } from "../src/competitive-sections.tsx";
import type { DashboardWindow } from "../src/competitive-dashboard.ts";

afterEach(cleanup);
function fixtures(unknown = false): DashboardWindow[] {
  const items = [100, unknown ? null : 200].map((teamId, i) => ({
    riotMatchId: `LA1_SYNTHETIC_${i}`,
    queueId: 420,
    gameStartTimestamp: "2026-01-01T00:00:00Z",
    gameDurationSeconds: 1000,
    championId: 1,
    championName: "Annie",
    kills: 1,
    deaths: 1,
    assists: 1,
    win: true,
    evidence: {
      ownerPuuid: "owner",
      platformRegion: "la1",
      status: unknown ? "partial" : "complete",
      participants: [
        { puuid: "owner", gameName: "Ana", tagLine: "TEST", teamId: 100 },
        {
          puuid: "other",
          gameName: "Nombre suficientemente largo para ajustarse",
          tagLine: "TAG",
          teamId,
        },
      ],
    },
  }));
  return [
    {
      start: 0,
      result: {
        matches: { items },
        encounters: [],
        coverage: { status: "complete" },
      },
    } as unknown as DashboardWindow,
  ];
}

test("recurrent cards provide keyboard, pointer and tap tooltips and preserve match links", async () => {
  const user = userEvent.setup();
  renderWithIntl(
    <CompetitiveRelationships
      windows={fixtures()}
      owner="owner"
      region="la1"
    />,
  );
  assert.ok(
    screen.getByRole("heading", {
      name: "Jugadores con los que has coincidido",
    }),
  );
  const card = screen
    .getByRole("link", {
      name: "Nombre suficientemente largo para ajustarse#TAG",
    })
    .closest("li")!;
  assert.ok(within(card).getByText("2 partidas"));
  const ally = within(card).getByRole("button", { name: "1 vez en tu equipo" });
  const rival = within(card).getByRole("button", { name: "1 vez como rival" });
  await user.hover(ally);
  assert.equal(
    within(card).getByRole("tooltip").textContent,
    "1 vez en tu equipo",
  );
  await user.unhover(ally);
  assert.equal(within(card).queryByRole("tooltip"), null);
  await user.tab();
  await user.tab();
  assert.equal(document.activeElement, ally);
  assert.equal(
    within(card).getByRole("tooltip").textContent,
    "1 vez en tu equipo",
  );
  await user.keyboard("{Escape}");
  assert.equal(within(card).queryByRole("tooltip"), null);
  await user.click(rival);
  assert.equal(
    within(card).getByRole("tooltip").textContent,
    "1 vez como rival",
  );
  await user.click(within(card).getByText("Ver partidas (2)"));
  assert.equal(
    within(card).getAllByRole("link", { name: /Analizar partida compartida/ })
      .length,
    2,
  );
  assert.equal(within(card).queryByText(/No se conoce el equipo/), null);
});

test("partial side evidence is explicit and labels are translated", () => {
  for (const [locale, label, unknown] of [
    [
      "es",
      "1 vez en tu equipo",
      "No se conoce el equipo en algunas partidas compartidas.",
    ],
    [
      "en",
      "1 time on your team",
      "The team is unknown for some shared matches.",
    ],
    [
      "pt-BR",
      "1 vez na sua equipe",
      "A equipe é desconhecida em algumas partidas em comum.",
    ],
  ] as const) {
    const view = renderWithIntl(
      <CompetitiveRelationships
        windows={fixtures(true)}
        owner="owner"
        region="la1"
      />,
      locale,
    );
    assert.ok(screen.getByRole("button", { name: label }));
    assert.ok(screen.getByText(unknown));
    view.unmount();
  }
});
